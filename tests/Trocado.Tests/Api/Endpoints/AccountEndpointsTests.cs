using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Trocado.Core.Responses;
using Trocado.Core.Responses.Account;

namespace Trocado.Tests.Api.Endpoints;

// Cadastro e login de ponta a ponta (HTTP → Identity → Postgres)
[Collection("Postgres")]
public class AccountEndpointsTests(PostgresFixture db)
{
    private const string Password = "senha-forte-1";
    private readonly HttpClient _client = db.Api.CreateClient(); // anônimo: ainda não tem conta

    private static string NewEmail() => $"user-{Guid.NewGuid():N}@teste.com";

    private Task<HttpResponseMessage> RegisterAsync(string email, string password = Password, string? confirm = null)
        => _client.PostAsJsonAsync("/v1/account/register",
            new { email, password, confirmPassword = confirm ?? password });

    private Task<HttpResponseMessage> LoginAsync(string email, string password = Password)
        => _client.PostAsJsonAsync("/v1/account/login", new { email, password });

    private static async Task<Response<TokenResponse?>> ReadAsync(HttpResponseMessage response)
        => (await response.Content.ReadFromJsonAsync<Response<TokenResponse?>>())!;

    // ---------- Cadastro ----------

    [Fact]
    public async Task Register_Valid_Returns201WithToken_ThatOpensTheApi()
    {
        var response = await RegisterAsync(NewEmail());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadAsync(response);
        Assert.False(string.IsNullOrWhiteSpace(body.Data!.AccessToken));
        Assert.True(body.Data.ExpiresAt > DateTimeOffset.UtcNow);

        // O token do cadastro já funciona: sai logado
        _client.DefaultRequestHeaders.Authorization = new("Bearer", body.Data.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/v1/categories")).StatusCode);
    }

    [Fact]
    public async Task Register_TokenCarriesTheUserId_AndNoPassword()
    {
        var email = NewEmail();
        var token = (await ReadAsync(await RegisterAsync(email))).Data!.AccessToken;

        // O JWT é só assinado, não criptografado: dá para ler o conteúdo (como o jwt.io faz)
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);

        await using var context = db.CreateContext();
        var user = await context.Users.SingleAsync(u => u.Email == email);
        Assert.Equal(user.Id.ToString(), jwt.Subject);           // "sub" = o UserId do banco
        Assert.Equal("trocado-api", jwt.Issuer);
        Assert.DoesNotContain(Password, jwt.RawPayload);          // nada de senha no token
    }

    [Fact]
    public async Task Register_StoresPasswordHashed_NeverAsText()
    {
        var email = NewEmail();
        await RegisterAsync(email);

        await using var context = db.CreateContext();
        var user = await context.Users.SingleAsync(u => u.Email == email);
        Assert.NotNull(user.PasswordHash);
        Assert.DoesNotContain(Password, user.PasswordHash);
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
        var response = await RegisterAsync(email, password, confirm);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- Login ----------

    [Fact]
    public async Task Login_Valid_Returns200WithToken_EmailIsCaseInsensitive()
    {
        var email = NewEmail();
        await RegisterAsync(email);

        var response = await LoginAsync($"  {email.ToUpperInvariant()}  ");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace((await ReadAsync(response)).Data!.AccessToken));
    }

    [Fact]
    public async Task Login_WrongPassword_And_UnknownEmail_GiveTheSameAnswer()
    {
        // Mensagens diferentes contariam quais e-mails têm conta (enumeração de usuários)
        var email = NewEmail();
        await RegisterAsync(email);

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
        var email = NewEmail();
        await RegisterAsync(email);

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
        var email = NewEmail();
        await RegisterAsync(email);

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

    // ---------- Rate limiting ----------

    [Fact]
    public async Task TooManyAttempts_Returns429()
    {
        // Factory própria com limite baixo (a padrão dos testes desliga o limite na prática)
        await using var factory = db.Api.WithWebHostBuilder(b => b.UseSetting("RateLimiting:AuthPermitLimit", "3"));
        var client = factory.CreateClient();

        for (var i = 0; i < 3; i++)
            await client.PostAsJsonAsync("/v1/account/login", new { email = NewEmail(), password = "x" });

        var response = await client.PostAsJsonAsync("/v1/account/login", new { email = NewEmail(), password = "x" });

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
}
