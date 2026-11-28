using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Trocado.Api.Data;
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
    }
}

public static class ApiFactoryExtensions
{
    // Cadastra um usuário NOVO e devolve um HttpClient já logado como ele
    // (header Authorization: Bearer <token>). Cada teste com o seu usuário = testes isolados.
    public static async Task<HttpClient> CreateAuthenticatedClientAsync(this WebApplicationFactory<Program> factory)
    {
        var client = factory.CreateClient();
        var (token, _) = await client.RegisterAsync();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    public static async Task<(string Token, string Email)> RegisterAsync(this HttpClient client,
        string? email = null, string password = "senha-forte-1")
    {
        email ??= $"user-{Guid.NewGuid():N}@teste.com";
        var response = await client.PostAsJsonAsync("/v1/account/register",
            new { email, password, confirmPassword = password });
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadFromJsonAsync<Response<TokenResponse?>>();
        return (body!.Data!.AccessToken, email);
    }
}

// Todas as classes marcadas com [Collection("Postgres")] dividem o mesmo container
[CollectionDefinition("Postgres")]
public class PostgresCollection : ICollectionFixture<PostgresFixture>;
