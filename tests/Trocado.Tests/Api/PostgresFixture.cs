using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using Trocado.Api.Data;
using Trocado.Api.Email;
using Trocado.Core.Responses;
using Trocado.Core.Responses.Account;

namespace Trocado.Tests.Api;

// Sobe UM Postgres de verdade no Docker para todos os testes que usam banco,
// aplica as migrations (as mesmas da produção) e derruba o container no final.
public class PostgresFixture : IAsyncLifetime
{
    // Mesma imagem do compose.yaml
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17").Build();

    // A Api inteira rodando em memória, apontando para este Postgres (testes de endpoint)
    public ApiFactory Api { get; private set; } = null!;

    public string ConnectionString => _container.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        Api = new ApiFactory(_container.GetConnectionString());
    }

    public async Task DisposeAsync()
    {
        await Api.DisposeAsync();
        await _container.DisposeAsync();
    }

    // Configurado igual ao Program.cs
    public AppDbContext CreateContext() => new(
        new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(_container.GetConnectionString())
            .UseSnakeCaseNamingConvention()
            .Options);
}

// Roda o Program.cs de verdade, só trocando a configuração que muda nos testes
public class ApiFactory(string connectionString) : WebApplicationFactory<Program>
{
    // Chave SÓ de teste (a de verdade nunca fica no repositório). Pública: os testes de
    // autorização usam para montar tokens expirados ou assinados com outra chave.
    public const string TestJwtKey = "chave-de-teste-com-pelo-menos-32-caracteres!";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:DefaultConnection", connectionString);
        builder.UseSetting("Jwt:Key", TestJwtKey);
        // Os testes fazem centenas de cadastros/logins do "mesmo IP": sem isto, o rate limiting
        // derrubaria a suíte. O teste do próprio rate limiting abaixa o limite de novo.
        builder.UseSetting("RateLimiting:AuthPermitLimit", "100000");

        // E-mail: a configuração precisa existir (a Api valida ao subir), mas nada é enviado:
        // o FakeEmailSender guarda as mensagens para o teste ler o link de confirmação.
        builder.UseSetting("Email:FromAddress", "nao-responda@trocado.test");
        builder.UseSetting("Email:FrontendBaseUrl", "http://localhost:5116");
        builder.UseSetting("Email:Smtp:Host", "smtp.invalido.test");
        builder.UseSetting("Email:FeedbackTo", "dono@trocado.test");
        builder.ConfigureTestServices(services => services.AddSingleton<IEmailSender, FakeEmailSender>());
    }
}

// Caixa de entrada em memória: o que a Api "enviou" fica aqui para o teste conferir
public class FakeEmailSender : IEmailSender
{
    private readonly ConcurrentQueue<EmailMessage> _sent = new();

    public IReadOnlyList<EmailMessage> Sent => [.. _sent];

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        _sent.Enqueue(message);
        return Task.CompletedTask;
    }

    public IReadOnlyList<EmailMessage> To(string email)
        => Sent.Where(m => m.To.Equals(email, StringComparison.OrdinalIgnoreCase)).ToList();

    // O link vem no texto puro do e-mail; dele saem o userId e o token, como o Blazor faria
    // page: a página do Blazor no link ("confirmar-email" ou "redefinir-senha")
    public static (string UserId, string Token) ReadLink(EmailMessage message, string page = "confirmar-email")
    {
        var link = Regex.Match(message.TextBody, $@"https?://\S+/{page}\?\S+").Value;
        var query = QueryHelpers.ParseQuery(new Uri(link).Query);
        return (query["userId"]!, query["token"]!);
    }
}

public static class ApiFactoryExtensions
{
    public const string DefaultPassword = "senha-forte-1";

    // Cadastra um usuário NOVO, confirma o e-mail pelo link (o fluxo real) e devolve um
    // HttpClient já logado. Cada teste com o seu usuário = testes isolados.
    public static async Task<HttpClient> CreateAuthenticatedClientAsync(this WebApplicationFactory<Program> factory)
    {
        var client = factory.CreateClient();
        var (token, _) = await factory.RegisterAndConfirmAsync(client);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    public static async Task<(string Token, string Email)> RegisterAndConfirmAsync(
        this WebApplicationFactory<Program> factory, HttpClient client,
        string? email = null, string password = DefaultPassword)
    {
        email ??= $"user-{Guid.NewGuid():N}@teste.com";
        var response = await client.PostAsJsonAsync("/v1/account/register",
            new { email, password, confirmPassword = password });
        response.EnsureSuccessStatusCode();

        var inbox = (FakeEmailSender)factory.Services.GetRequiredService<IEmailSender>();
        var (userId, token) = FakeEmailSender.ReadLink(inbox.To(email).Last());

        var confirm = await client.PostAsJsonAsync("/v1/account/confirm-email", new { userId, token });
        confirm.EnsureSuccessStatusCode();

        var body = await confirm.Content.ReadFromJsonAsync<Response<TokenResponse?>>();
        return (body!.Data!.AccessToken, email);
    }
}

// Todas as classes marcadas com [Collection("Postgres")] dividem o mesmo container
[CollectionDefinition("Postgres")]
public class PostgresCollection : ICollectionFixture<PostgresFixture>;
