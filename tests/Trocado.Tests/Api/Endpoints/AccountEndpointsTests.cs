using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Trocado.Api.Email;
using Trocado.Core.Responses;
using Trocado.Core.Responses.Account;

namespace Trocado.Tests.Api.Endpoints;

// Cadastro, confirmação de e-mail e login de ponta a ponta (HTTP → Identity → Postgres).
// O e-mail não sai de verdade: o FakeEmailSender guarda a mensagem e o teste lê o link dela.
[Collection("Postgres")]
public class AccountEndpointsTests(PostgresFixture db)
{
    private const string Password = ApiFactoryExtensions.DefaultPassword;
    private readonly HttpClient _client = db.Api.CreateClient(); // anônimo: ainda não tem conta

    private FakeEmailSender Inbox => (FakeEmailSender)db.Api.Services.GetRequiredService<IEmailSender>();

    private static string NewEmail() => $"user-{Guid.NewGuid():N}@teste.com";

    private Task<HttpResponseMessage> RegisterAsync(string email, string password = Password, string? confirm = null)
        => _client.PostAsJsonAsync("/v1/account/register",
            new { email, password, confirmPassword = confirm ?? password });

    private Task<HttpResponseMessage> LoginAsync(string email, string password = Password)
        => _client.PostAsJsonAsync("/v1/account/login", new { email, password });

    private Task<HttpResponseMessage> ConfirmAsync(string userId, string token)
        => _client.PostAsJsonAsync("/v1/account/confirm-email", new { userId, token });

    private Task<HttpResponseMessage> ResendAsync(string email)
        => _client.PostAsJsonAsync("/v1/account/resend-confirmation", new { email });

    private static async Task<Response<TokenResponse?>> ReadAsync(HttpResponseMessage response)
        => (await response.Content.ReadFromJsonAsync<Response<TokenResponse?>>())!;

    private async Task<string> RegisterConfirmedAsync()
    {
        var email = NewEmail();
        await db.Api.RegisterAndConfirmAsync(_client, email);
        return email;
    }

    // ---------- Cadastro ----------

    [Fact]
    public async Task Register_Returns201_WithoutToken_AndSendsTheConfirmationEmail()
    {
        var email = NewEmail();

        var response = await RegisterAsync(email);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadAsync(response);
        Assert.Null(body.Data);                                  // só entra quem confirmar
        Assert.Contains(email, body.Message);                    // "Enviamos um link para ..."

        var sent = Assert.Single(Inbox.To(email));
        Assert.Equal("Confirme seu e-mail no Trocado", sent.Subject);
        Assert.Contains("http://localhost:5116/confirmar-email?userId=", sent.TextBody); // link aponta para o SITE
    }

    [Fact]
    public async Task Register_StoresPasswordHashed_AndEmailUnconfirmed()
    {
        var email = NewEmail();
        await RegisterAsync(email);

        await using var context = db.CreateContext();
        var user = await context.Users.SingleAsync(u => u.Email == email);
        Assert.NotNull(user.PasswordHash);
        Assert.DoesNotContain(Password, user.PasswordHash);
        Assert.False(user.EmailConfirmed);
    }

    [Fact]
    public async Task Register_DuplicateEmail_Returns409_EvenWithDifferentCase()
    {
        var email = NewEmail();
        await RegisterAsync(email);

        var response = await RegisterAsync(email.ToUpperInvariant());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Este e-mail já está cadastrado.", (await ReadAsync(response)).Message);
    }

    public static TheoryData<string, string, string> InvalidRegistrations => new()
    {
        { "nao-e-email", Password, Password },          // e-mail inválido
        { "ok@teste.com", "curta1", "curta1" },          // senha curta
        { "ok@teste.com", "semnumeros", "semnumeros" },  // sem número
        { "ok@teste.com", Password, "outra-senha-2" },   // confirmação diferente
    };

    [Theory]
    [MemberData(nameof(InvalidRegistrations))]
    public async Task Register_Invalid_Returns400(string email, string password, string confirm)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await RegisterAsync(email, password, confirm)).StatusCode);
    }

    [Fact]
    public async Task Register_WhenEmailFails_KeepsTheAccount_AndSaysToResend()
    {
        // Provedor de e-mail fora do ar: a conta fica criada e a pessoa usa o "reenviar"
        await using var factory = db.Api.WithWebHostBuilder(b => b.ConfigureServices(services =>
            services.AddSingleton<IEmailSender, BrokenEmailSender>()));
        var email = NewEmail();

        var response = await factory.CreateClient().PostAsJsonAsync("/v1/account/register",
            new { email, password = Password, confirmPassword = Password });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Contains("reenviar", (await ReadAsync(response)).Message);
    }

    private class BrokenEmailSender : IEmailSender
    {
        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("SMTP fora do ar");
    }

    // ---------- Confirmação ----------

    [Fact]
    public async Task Confirm_WithTheLinkFromTheEmail_Returns200WithToken_ThatOpensTheApi()
    {
        var email = NewEmail();
        await RegisterAsync(email);
        var (userId, token) = FakeEmailSender.ReadLink(Inbox.To(email).Single());

        var response = await ConfirmAsync(userId, token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var accessToken = (await ReadAsync(response)).Data!.AccessToken;
        Assert.Equal(userId, new JwtSecurityTokenHandler().ReadJwtToken(accessToken).Subject); // "sub" = o Id do link

        _client.DefaultRequestHeaders.Authorization = new("Bearer", accessToken);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/v1/categories")).StatusCode);
    }

    [Fact]
    public async Task Confirm_LinkStillWorks_AfterTheApiRestarts()
    {
        // O Render grátis reinicia o container sempre que "acorda". As chaves que assinam o link
        // ficam no BANCO: uma Api nova (outra instância, outro container) ainda aceita o link antigo.
        var email = NewEmail();
        await RegisterAsync(email);
        var (userId, token) = FakeEmailSender.ReadLink(Inbox.To(email).Single());

        // A garantia de verdade: as chaves estão NA TABELA do banco. (Na sua máquina, o .NET também
        // guardaria as chaves numa pasta do perfil do Windows, e uma segunda instância local as
        // acharia de qualquer jeito; num container do Render essa pasta não sobrevive ao reinício.)
        await using (var context = db.CreateContext())
            Assert.True(await context.DataProtectionKeys.AnyAsync());

        await using var restartedApi = new ApiFactory(db.ConnectionString); // outra instância, do zero
        var response = await restartedApi.CreateClient()
            .PostAsJsonAsync("/v1/account/confirm-email", new { userId, token });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Confirm_ClickingTheLinkTwice_StillLogsIn()
    {
        var email = NewEmail();
        await RegisterAsync(email);
        var (userId, token) = FakeEmailSender.ReadLink(Inbox.To(email).Single());
        await ConfirmAsync(userId, token);

        var second = await ConfirmAsync(userId, token);

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal("Seu e-mail já estava confirmado.", (await ReadAsync(second)).Message);
    }

    [Fact]
    public async Task Confirm_TamperedToken_Returns400()
    {
        var email = NewEmail();
        await RegisterAsync(email);
        var (userId, token) = FakeEmailSender.ReadLink(Inbox.To(email).Single());

        var response = await ConfirmAsync(userId, token[..^4] + "AAAA");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.StartsWith("Este link de confirmação é inválido", (await ReadAsync(response)).Message);
    }

    [Fact]
    public async Task Confirm_TokenOfOneUser_DoesNotConfirmAnother()
    {
        // O token é amarrado ao usuário: trocar o userId do link não confirma a conta de outra pessoa
        var ana = NewEmail();
        var bia = NewEmail();
        await RegisterAsync(ana);
        await RegisterAsync(bia);
        var (_, anasToken) = FakeEmailSender.ReadLink(Inbox.To(ana).Single());
        var (biasId, _) = FakeEmailSender.ReadLink(Inbox.To(bia).Single());

        var response = await ConfirmAsync(biasId, anasToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await using var context = db.CreateContext();
        Assert.False(await context.Users.Where(u => u.Email == bia).Select(u => u.EmailConfirmed).SingleAsync());
    }

    [Theory]
    [InlineData("nao-e-guid", "abc")]
    [InlineData("00000000-0000-0000-0000-000000000001", "abc")]   // usuário que não existe
    [InlineData("", "")]                                           // link sem parâmetros
    public async Task Confirm_GarbageLink_Returns400(string userId, string token)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await ConfirmAsync(userId, token)).StatusCode);
    }

    // ---------- Login ----------

    [Fact]
    public async Task Login_BeforeConfirming_WithRightPassword_Returns403()
    {
        var email = NewEmail();
        await RegisterAsync(email);

        var response = await LoginAsync(email);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.StartsWith("Confirme seu e-mail para entrar.", (await ReadAsync(response)).Message);
    }

    [Fact]
    public async Task Login_BeforeConfirming_WithWrongPassword_Returns401_NotA403()
    {
        // A checagem de "confirmado" vem DEPOIS da senha: sem a senha, ninguém descobre que a conta existe
        var email = NewEmail();
        await RegisterAsync(email);

        var response = await LoginAsync(email, "senha-errada-9");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_Confirmed_Returns200WithToken_EmailIsCaseInsensitive()
    {
        var email = await RegisterConfirmedAsync();

        var response = await LoginAsync($"  {email.ToUpperInvariant()}  ");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace((await ReadAsync(response)).Data!.AccessToken));
    }

    [Fact]
    public async Task Login_WrongPassword_And_UnknownEmail_GiveTheSameAnswer()
    {
        // Mensagens diferentes contariam quais e-mails têm conta (enumeração de usuários)
        var email = await RegisterConfirmedAsync();

        var wrongPassword = await LoginAsync(email, "senha-errada-9");
        var unknownEmail = await LoginAsync(NewEmail());

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);

        var wrongPasswordBody = await wrongPassword.Content.ReadAsStringAsync(); // o corpo só pode ser lido uma vez
        Assert.Equal(wrongPasswordBody, await unknownEmail.Content.ReadAsStringAsync()); // idênticas, byte a byte
        Assert.Contains("E-mail ou senha inválidos.", wrongPasswordBody);
        Assert.Contains("\"data\":null", wrongPasswordBody);
    }

    [Fact]
    public async Task Login_FiveWrongPasswords_LocksTheAccount_EvenForTheRightPassword()
    {
        var email = await RegisterConfirmedAsync();

        for (var i = 0; i < 5; i++)
            await LoginAsync(email, "senha-errada-9");

        // Bloqueada: nem a senha certa entra (por 15 minutos), e a resposta é a mesma de sempre
        var response = await LoginAsync(email);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("E-mail ou senha inválidos.", (await ReadAsync(response)).Message);
    }

    [Fact]
    public async Task Login_RightPassword_ResetsTheFailureCount()
    {
        // 4 erros, 1 acerto, mais 4 erros: não bloqueia (a contagem é de erros SEGUIDOS)
        var email = await RegisterConfirmedAsync();

        for (var i = 0; i < 4; i++) await LoginAsync(email, "senha-errada-9");
        await LoginAsync(email);
        for (var i = 0; i < 4; i++) await LoginAsync(email, "senha-errada-9");

        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(email)).StatusCode);
    }

    [Fact]
    public async Task Login_MissingFields_Returns400()
    {
        var response = await _client.PostAsJsonAsync("/v1/account/login", new { email = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- Reenviar ----------

    [Fact]
    public async Task Resend_ForUnconfirmedAccount_SendsANewWorkingLink()
    {
        var email = NewEmail();
        await RegisterAsync(email);

        var response = await ResendAsync(email);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var emails = Inbox.To(email);
        Assert.Equal(2, emails.Count);
        var (userId, token) = FakeEmailSender.ReadLink(emails[^1]);
        Assert.Equal(HttpStatusCode.OK, (await ConfirmAsync(userId, token)).StatusCode); // o link novo funciona
    }

    [Fact]
    public async Task Resend_GivesTheSameAnswer_ForUnknownOrAlreadyConfirmed_AndSendsNothing()
    {
        // Mesma resposta em todos os casos: o "reenviar" não pode virar um jeito de descobrir e-mails
        var confirmed = await RegisterConfirmedAsync();
        var unknown = NewEmail();
        var unconfirmed = NewEmail();
        await RegisterAsync(unconfirmed);

        var forUnconfirmed = await (await ResendAsync(unconfirmed)).Content.ReadAsStringAsync();
        var forConfirmed = await (await ResendAsync(confirmed)).Content.ReadAsStringAsync();
        var forUnknown = await (await ResendAsync(unknown)).Content.ReadAsStringAsync();

        Assert.Equal(forUnconfirmed, forConfirmed);
        Assert.Equal(forUnconfirmed, forUnknown);
        Assert.Single(Inbox.To(confirmed));   // só o e-mail do cadastro, nenhum novo
        Assert.Empty(Inbox.To(unknown));
    }

    // ---------- Rate limiting ----------

    [Fact]
    public async Task TooManyAttempts_Returns429()
    {
        // Factory própria com limite baixo (a padrão dos testes desliga o limite na prática)
        await using var factory = db.Api.WithWebHostBuilder(b => b.UseSetting("RateLimiting:AuthPermitLimit", "3"));
        var client = factory.CreateClient();

        for (var i = 0; i < 3; i++)
            await client.PostAsJsonAsync("/v1/account/resend-confirmation", new { email = NewEmail() });

        // Vale também para o "reenviar": ninguém usa o Trocado para disparar e-mails em massa
        var response = await client.PostAsJsonAsync("/v1/account/resend-confirmation", new { email = NewEmail() });

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.Contains("Muitas tentativas.", await response.Content.ReadAsStringAsync());
    }

    // ---------- Configuração ----------

    [Theory]
    [InlineData("")]                   // sem chave
    [InlineData("chave-curta-demais")] // menos de 32 caracteres
    public void Api_DoesNotStart_WithoutAStrongJwtKey(string key)
    {
        // Melhor a Api nem subir do que subir aceitando tokens fáceis de forjar
        using var factory = db.Api.WithWebHostBuilder(b => b.UseSetting("Jwt:Key", key));

        var error = Assert.ThrowsAny<Exception>(() => factory.CreateClient());
        Assert.IsType<OptionsValidationException>(error.GetBaseException());
    }

    [Theory]
    [InlineData("Email:FromAddress")]
    [InlineData("Email:FrontendBaseUrl")]
    [InlineData("Email:Smtp:Host")]
    public void Api_DoesNotStart_WithoutEmailSettings(string setting)
    {
        // Sem isso, os links de confirmação sairiam quebrados (ou nem sairiam)
        using var factory = db.Api.WithWebHostBuilder(b => b.UseSetting(setting, ""));

        var error = Assert.ThrowsAny<Exception>(() => factory.CreateClient());
        Assert.IsType<OptionsValidationException>(error.GetBaseException());
    }
}
