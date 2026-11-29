using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Trocado.Api.Auth;
using Trocado.Api.Email;
using Trocado.Core.Responses;

namespace Trocado.Tests.Api.Endpoints;

// "Esqueci minha senha" de ponta a ponta: pedido → e-mail (FakeEmailSender) → link → senha nova → login.
[Collection("Postgres")]
public class PasswordResetTests(PostgresFixture db)
{
    private const string OldPassword = ApiFactoryExtensions.DefaultPassword;
    private const string NewPassword = "nova-senha-2";
    private readonly HttpClient _client = db.Api.CreateClient();

    private FakeEmailSender Inbox => (FakeEmailSender)db.Api.Services.GetRequiredService<IEmailSender>();

    private static string NewEmail() => $"user-{Guid.NewGuid():N}@teste.com";

    private async Task<string> RegisterConfirmedAsync()
    {
        var email = NewEmail();
        await db.Api.RegisterAndConfirmAsync(_client, email);
        return email;
    }

    private Task<HttpResponseMessage> ForgotAsync(string email)
        => _client.PostAsJsonAsync("/v1/account/forgot-password", new { email });

    private Task<HttpResponseMessage> ResetAsync(string userId, string token, string password = NewPassword, string? confirm = null)
        => _client.PostAsJsonAsync("/v1/account/reset-password",
            new { userId, token, password, confirmPassword = confirm ?? password });

    private Task<HttpResponseMessage> LoginAsync(string email, string password)
        => _client.PostAsJsonAsync("/v1/account/login", new { email, password });

    // Pede a nova senha e devolve o link que chegou no e-mail
    private async Task<(string UserId, string Token)> RequestResetLinkAsync(string email)
    {
        (await ForgotAsync(email)).EnsureSuccessStatusCode();
        return FakeEmailSender.ReadLink(Inbox.To(email).Last(), "redefinir-senha");
    }

    private static async Task<string?> MessageAsync(HttpResponseMessage response)
        => (await response.Content.ReadFromJsonAsync<Response<object?>>())!.Message;

    [Fact]
    public async Task Reset_WithTheLinkFromTheEmail_ChangesThePassword()
    {
        var email = await RegisterConfirmedAsync();

        var (userId, token) = await RequestResetLinkAsync(email);
        var reset = await ResetAsync(userId, token);

        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
        Assert.Equal("Redefina sua senha no Trocado", Inbox.To(email).Last().Subject);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(email, OldPassword)).StatusCode); // a antiga parou
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(email, NewPassword)).StatusCode);
    }

    [Fact]
    public async Task Forgot_GivesTheSameAnswer_ForUnknownEmail_AndSendsNothing()
    {
        var known = await RegisterConfirmedAsync();
        var unknown = NewEmail();

        var knownResponse = await ForgotAsync(known);
        var unknownResponse = await ForgotAsync(unknown);

        // Mesmo status e mesma mensagem: a tela não conta a ninguém quais e-mails têm conta
        Assert.Equal(HttpStatusCode.OK, unknownResponse.StatusCode);
        Assert.Equal(await MessageAsync(knownResponse), await MessageAsync(unknownResponse));
        Assert.Empty(Inbox.To(unknown));
    }

    [Fact]
    public async Task Reset_TheLinkWorksOnlyOnce()
    {
        var email = await RegisterConfirmedAsync();
        var (userId, token) = await RequestResetLinkAsync(email);

        await ResetAsync(userId, token);
        var second = await ResetAsync(userId, token, "outra-senha-3");

        // Trocar a senha troca o security stamp, e o token estava amarrado ao stamp antigo
        Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(email, NewPassword)).StatusCode);
    }

    [Fact]
    public async Task Reset_OlderLink_StopsWorking_AfterTheNewerOneIsUsed()
    {
        var email = await RegisterConfirmedAsync();
        var older = await RequestResetLinkAsync(email);
        var newer = await RequestResetLinkAsync(email);

        await ResetAsync(newer.UserId, newer.Token);

        Assert.Equal(HttpStatusCode.BadRequest, (await ResetAsync(older.UserId, older.Token, "outra-senha-3")).StatusCode);
    }

    [Fact]
    public async Task Reset_TamperedToken_Returns400_AndKeepsTheOldPassword()
    {
        var email = await RegisterConfirmedAsync();
        var (userId, token) = await RequestResetLinkAsync(email);

        var response = await ResetAsync(userId, token[..^4] + "AAAA");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(email, OldPassword)).StatusCode);
    }

    [Fact]
    public async Task Reset_TokenOfOneUser_DoesNotChangeAnotherUsersPassword()
    {
        var ana = await RegisterConfirmedAsync();
        var bia = await RegisterConfirmedAsync();
        var (_, anasToken) = await RequestResetLinkAsync(ana);
        var (biasId, _) = await RequestResetLinkAsync(bia);

        var response = await ResetAsync(biasId, anasToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(bia, OldPassword)).StatusCode);
    }

    [Fact]
    public async Task Reset_EmailConfirmationToken_DoesNotWorkAsAResetToken()
    {
        // Os dois tokens vêm de geradores diferentes: o link de confirmação não troca a senha
        var email = NewEmail();
        await _client.PostAsJsonAsync("/v1/account/register",
            new { email, password = OldPassword, confirmPassword = OldPassword });
        var (userId, confirmationToken) = FakeEmailSender.ReadLink(Inbox.To(email).Single());

        Assert.Equal(HttpStatusCode.BadRequest, (await ResetAsync(userId, confirmationToken)).StatusCode);
    }

    [Theory]
    [InlineData("nao-e-um-guid", "token")]
    [InlineData("01a2252e-b6c4-71c3-bfea-5a7a1c6e2289", "token-qualquer")] // usuário que não existe
    [InlineData("", "")]
    public async Task Reset_GarbageLink_Returns400(string userId, string token)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await ResetAsync(userId, token)).StatusCode);
    }

    [Theory]
    [InlineData("curta1", "curta1")]                 // menos de 8 caracteres
    [InlineData("semnumeroaqui", "semnumeroaqui")]   // sem número
    [InlineData("nova-senha-2", "outra-senha-2")]    // confirmação diferente
    public async Task Reset_InvalidNewPassword_Returns400_AndKeepsTheLinkValid(string password, string confirm)
    {
        var email = await RegisterConfirmedAsync();
        var (userId, token) = await RequestResetLinkAsync(email);

        Assert.Equal(HttpStatusCode.BadRequest, (await ResetAsync(userId, token, password, confirm)).StatusCode);

        // A validação recusou ANTES de usar o token: o mesmo link ainda serve para uma senha válida
        Assert.Equal(HttpStatusCode.OK, (await ResetAsync(userId, token)).StatusCode);
    }

    [Fact]
    public async Task Reset_UnlocksAnAccountBlockedByWrongPasswords()
    {
        var email = await RegisterConfirmedAsync();
        for (var i = 0; i < 5; i++)
            await LoginAsync(email, "senha-errada-9");

        var (userId, token) = await RequestResetLinkAsync(email);
        await ResetAsync(userId, token);

        // Sem esperar os 15 minutos do bloqueio
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(email, NewPassword)).StatusCode);
    }

    [Fact]
    public async Task Reset_AlsoConfirmsAnUnconfirmedEmail()
    {
        // Nunca abriu o link de confirmação, mas abriu o de nova senha: o e-mail é dela
        var email = NewEmail();
        await _client.PostAsJsonAsync("/v1/account/register",
            new { email, password = OldPassword, confirmPassword = OldPassword });

        var (userId, token) = await RequestResetLinkAsync(email);
        await ResetAsync(userId, token);

        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(email, NewPassword)).StatusCode); // e não 403
    }

    [Fact]
    public void ResetLink_LastsOneHour_WhileTheConfirmationLinkKeeps24Hours()
    {
        var reset = db.Api.Services.GetRequiredService<IOptions<PasswordResetTokenProviderOptions>>().Value;
        var confirmation = db.Api.Services.GetRequiredService<IOptions<DataProtectionTokenProviderOptions>>().Value;

        Assert.Equal(TimeSpan.FromHours(1), reset.TokenLifespan);
        Assert.Equal(TimeSpan.FromHours(24), confirmation.TokenLifespan);
    }
}
