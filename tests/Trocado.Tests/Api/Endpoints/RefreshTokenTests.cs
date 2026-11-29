using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Trocado.Api.Auth;
using Trocado.Api.Email;
using Trocado.Core.Responses;
using Trocado.Core.Responses.Account;

namespace Trocado.Tests.Api.Endpoints;

// Relógio que o teste adianta: para passar da janela de 30 s do reuso e dos 14 dias de validade
internal class MutableClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
    public override DateTimeOffset GetUtcNow() => Now;
}

// Sessões com refresh token, de ponta a ponta (HTTP → AccountHandler → RefreshTokenService → Postgres)
[Collection("Postgres")]
public class RefreshTokenTests(PostgresFixture db)
{
    private const string Password = ApiFactoryExtensions.DefaultPassword;

    private static async Task<TokenResponse> LoginAsync(HttpClient client, string email)
    {
        var response = await client.PostAsJsonAsync("/v1/account/login", new { email, password = Password });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<Response<TokenResponse?>>())!.Data!;
    }

    private static Task<HttpResponseMessage> RefreshAsync(HttpClient client, string refreshToken)
        => client.PostAsJsonAsync("/v1/account/refresh", new { refreshToken });

    private static async Task<TokenResponse> RefreshOkAsync(HttpClient client, string refreshToken)
    {
        var response = await RefreshAsync(client, refreshToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<Response<TokenResponse?>>())!.Data!;
    }

    private async Task<(HttpClient Client, string Email)> NewConfirmedUserAsync(WebApplicationFactory<Program>? factory = null)
    {
        factory ??= db.Api;
        var client = factory.CreateClient();
        var (_, email) = await factory.RegisterAndConfirmAsync(client);
        return (client, email);
    }

    // Uma Api com o relógio controlado pelo teste (o resto igual: mesmo banco, mesmo e-mail falso)
    private (WebApplicationFactory<Program> Factory, MutableClock Clock) ApiWithClock()
    {
        var clock = new MutableClock();
        var factory = db.Api.WithWebHostBuilder(b =>
            b.ConfigureTestServices(s => s.AddSingleton<TimeProvider>(clock)));
        return (factory, clock);
    }

    [Fact]
    public async Task Login_ReturnsAShortAccessToken_AndARefreshTokenFor14Days()
    {
        var (client, email) = await NewConfirmedUserAsync();
        var before = DateTimeOffset.UtcNow;

        var tokens = await LoginAsync(client, email);

        Assert.False(string.IsNullOrWhiteSpace(tokens.RefreshToken));
        Assert.InRange(tokens.ExpiresAt, before.AddMinutes(14), before.AddMinutes(16));
        Assert.InRange(tokens.RefreshTokenExpiresAt, before.AddDays(14).AddMinutes(-1), before.AddDays(14).AddMinutes(1));
    }

    [Fact]
    public async Task ConfirmingTheEmail_AlsoStartsASession_WithARefreshToken()
    {
        var client = db.Api.CreateClient();
        var email = $"user-{Guid.NewGuid():N}@teste.com";
        await client.PostAsJsonAsync("/v1/account/register", new { email, password = Password, confirmPassword = Password });
        var inbox = (FakeEmailSender)db.Api.Services.GetRequiredService<IEmailSender>();
        var (userId, token) = FakeEmailSender.ReadLink(inbox.To(email).Single());

        var confirm = await client.PostAsJsonAsync("/v1/account/confirm-email", new { userId, token });
        var tokens = (await confirm.Content.ReadFromJsonAsync<Response<TokenResponse?>>())!.Data!;

        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(client, tokens.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task Refresh_ReturnsANewPair_AndTheNewAccessTokenOpensTheApi()
    {
        var (client, email) = await NewConfirmedUserAsync();
        var first = await LoginAsync(client, email);

        var renewed = await RefreshOkAsync(client, first.RefreshToken);

        Assert.NotEqual(first.RefreshToken, renewed.RefreshToken);
        Assert.NotEqual(first.AccessToken, renewed.AccessToken);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", renewed.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/v1/categories")).StatusCode);
    }

    [Fact]
    public async Task Refresh_TheUsedTokenStopsWorking_ButWithinTheGracePeriod_TheSessionSurvives()
    {
        // Duas abas renovando juntas: a segunda chega com o token que a primeira acabou de trocar
        var (client, email) = await NewConfirmedUserAsync();
        var first = await LoginAsync(client, email);
        var renewed = await RefreshOkAsync(client, first.RefreshToken);

        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(client, first.RefreshToken)).StatusCode);
        await RefreshOkAsync(client, renewed.RefreshToken); // a sessão continua com o token novo
    }

    [Fact]
    public async Task Refresh_ReuseAfterTheGracePeriod_RevokesTheWholeSession_ButNotOtherDevices()
    {
        var (factory, clock) = ApiWithClock();
        var (client, email) = await NewConfirmedUserAsync(factory);
        var stolen = await LoginAsync(client, email);
        var otherDevice = await LoginAsync(client, email);

        var renewed = await RefreshOkAsync(client, stolen.RefreshToken); // o dono renovou
        clock.Now += RefreshTokenService.ReuseGracePeriod + TimeSpan.FromSeconds(1);

        // Alguém aparece com o token antigo, copiado antes: é recusado e a sessão inteira cai
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(client, stolen.RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(client, renewed.RefreshToken)).StatusCode);

        // O outro aparelho é outro login (outra família): continua
        await RefreshOkAsync(client, otherDevice.RefreshToken);
    }

    [Fact]
    public async Task Refresh_After14Days_Returns401()
    {
        var (factory, clock) = ApiWithClock();
        var (client, email) = await NewConfirmedUserAsync(factory);
        var tokens = await LoginAsync(client, email);

        clock.Now += TimeSpan.FromDays(14) + TimeSpan.FromMinutes(1);

        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(client, tokens.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task Refresh_TwoRequestsWithTheSameTokenAtOnce_OnlyOneWins_AndTheSessionSurvives()
    {
        var (client, email) = await NewConfirmedUserAsync();
        var tokens = await LoginAsync(client, email);

        var responses = await Task.WhenAll(
            RefreshAsync(client, tokens.RefreshToken), RefreshAsync(client, tokens.RefreshToken));

        // Nunca dois tokens válidos saindo do mesmo: o controle de concorrência (xmin) barra o segundo
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        var winner = (await responses.Single(r => r.IsSuccessStatusCode)
            .Content.ReadFromJsonAsync<Response<TokenResponse?>>())!.Data!;
        await RefreshOkAsync(client, winner.RefreshToken);
    }

    [Theory]
    [InlineData("token-que-nunca-existiu")]
    [InlineData("eyJhbGciOiJIUzI1NiJ9.e30.abc")] // um access token no lugar do refresh
    public async Task Refresh_UnknownToken_Returns401(string refreshToken)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(db.Api.CreateClient(), refreshToken)).StatusCode);
    }

    [Fact]
    public async Task Refresh_EmptyToken_Returns400()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await RefreshAsync(db.Api.CreateClient(), "")).StatusCode);
    }

    [Fact]
    public async Task Logout_EndsThisSession_ButNotTheOtherDevices()
    {
        var (client, email) = await NewConfirmedUserAsync();
        var phone = await LoginAsync(client, email);
        var laptop = await LoginAsync(client, email);

        var logout = await client.PostAsJsonAsync("/v1/account/logout", new { refreshToken = phone.RefreshToken });

        Assert.Equal(HttpStatusCode.OK, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(client, phone.RefreshToken)).StatusCode);
        await RefreshOkAsync(client, laptop.RefreshToken);
    }

    [Fact]
    public async Task Logout_UnknownToken_StillReturns200()
    {
        var response = await db.Api.CreateClient().PostAsJsonAsync("/v1/account/logout", new { refreshToken = "qualquer" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ResettingThePassword_EndsEverySession()
    {
        var (client, email) = await NewConfirmedUserAsync();
        var phone = await LoginAsync(client, email);
        var laptop = await LoginAsync(client, email);

        await client.PostAsJsonAsync("/v1/account/forgot-password", new { email });
        var inbox = (FakeEmailSender)db.Api.Services.GetRequiredService<IEmailSender>();
        var (userId, token) = FakeEmailSender.ReadLink(inbox.To(email).Last(), "redefinir-senha");
        await client.PostAsJsonAsync("/v1/account/reset-password",
            new { userId, token, password = "nova-senha-2", confirmPassword = "nova-senha-2" });

        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(client, phone.RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(client, laptop.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task TheDatabaseKeepsOnlyTheHash_NeverTheToken()
    {
        var (client, email) = await NewConfirmedUserAsync();
        var tokens = await LoginAsync(client, email);
        var expectedHash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(tokens.RefreshToken)));

        await using var context = db.CreateContext();

        Assert.True(await context.RefreshTokens.AnyAsync(x => x.TokenHash == expectedHash));
        Assert.False(await context.RefreshTokens.AnyAsync(x => x.TokenHash == tokens.RefreshToken));
    }
}
