using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Trocado.Api.Email;
using Trocado.Core.Responses;
using Trocado.Core.Responses.Account;

namespace Trocado.Tests.Api.Endpoints;

// O nome da conta (para a saudação): no cadastro, em GET /me e em PUT /me
[Collection("Postgres")]
public class ProfileEndpointsTests(PostgresFixture db)
{
    private const string Url = "/v1/account/me";
    private const string Password = ApiFactoryExtensions.DefaultPassword;

    private static async Task<ProfileResponse> ReadAsync(HttpResponseMessage response)
        => (await response.Content.ReadFromJsonAsync<Response<ProfileResponse?>>())!.Data!;

    // Cadastro com nome: o mesmo fluxo do RegisterAndConfirmAsync, com o campo a mais
    private async Task<HttpClient> RegisterWithNameAsync(string? firstName)
    {
        var client = db.Api.CreateClient();
        var email = $"user-{Guid.NewGuid():N}@teste.com";
        (await client.PostAsJsonAsync("/v1/account/register",
            new { email, password = Password, confirmPassword = Password, firstName })).EnsureSuccessStatusCode();

        var inbox = (FakeEmailSender)db.Api.Services.GetRequiredService<IEmailSender>();
        var (userId, token) = FakeEmailSender.ReadLink(inbox.To(email).Last());
        var confirm = await client.PostAsJsonAsync("/v1/account/confirm-email", new { userId, token });
        var tokens = (await confirm.Content.ReadFromJsonAsync<Response<TokenResponse?>>())!.Data!;

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        return client;
    }

    [Fact]
    public async Task Register_WithAName_KeepsIt_Trimmed()
    {
        var client = await RegisterWithNameAsync("  Bruno ");

        var profile = await ReadAsync(await client.GetAsync(Url));

        Assert.Equal("Bruno", profile.FirstName);
        Assert.EndsWith("@teste.com", profile.Email);
    }

    [Fact]
    public async Task Register_WithoutAName_StillWorks()
    {
        var client = await RegisterWithNameAsync(null);

        Assert.Null((await ReadAsync(await client.GetAsync(Url))).FirstName);
    }

    [Fact]
    public async Task Register_WithANameTooLong_Returns400()
    {
        var response = await db.Api.CreateClient().PostAsJsonAsync("/v1/account/register", new
        {
            email = $"user-{Guid.NewGuid():N}@teste.com", password = Password, confirmPassword = Password,
            firstName = new string('a', 41),
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Update_ChangesTheName_AndGetReturnsTheNewOne()
    {
        var client = await RegisterWithNameAsync("Bruno");

        var put = await client.PutAsJsonAsync(Url, new { firstName = " Bru " });

        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        Assert.Equal("Bru", (await ReadAsync(put)).FirstName);
        Assert.Equal("Bru", (await ReadAsync(await client.GetAsync(Url))).FirstName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task Update_WithAnEmptyName_RemovesIt(string? firstName)
    {
        // "Sem nome" vira null, e não um nome em branco: a saudação não fica "Bom dia, "
        var client = await RegisterWithNameAsync("Bruno");

        await client.PutAsJsonAsync(Url, new { firstName });

        Assert.Null((await ReadAsync(await client.GetAsync(Url))).FirstName);
    }

    [Fact]
    public async Task Update_WithANameTooLong_Returns400_AndKeepsTheOldOne()
    {
        var client = await RegisterWithNameAsync("Bruno");

        var put = await client.PutAsJsonAsync(Url, new { firstName = new string('a', 41) });

        Assert.Equal(HttpStatusCode.BadRequest, put.StatusCode);
        Assert.Equal("Bruno", (await ReadAsync(await client.GetAsync(Url))).FirstName);
    }

    [Fact]
    public async Task Update_OnlyChangesTheOwnAccount()
    {
        // O UserId vem do token: mandar outro no corpo não muda a conta de ninguém
        var ana = await RegisterWithNameAsync("Ana");
        var bia = await RegisterWithNameAsync("Bia");

        await ana.PutAsJsonAsync(Url, new { firstName = "Hacker", userId = Guid.NewGuid() });

        Assert.Equal("Hacker", (await ReadAsync(await ana.GetAsync(Url))).FirstName);
        Assert.Equal("Bia", (await ReadAsync(await bia.GetAsync(Url))).FirstName);
    }

    [Fact]
    public async Task WithoutToken_Returns401()
    {
        var client = db.Api.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PutAsJsonAsync(Url, new { firstName = "X" })).StatusCode);
    }
}
