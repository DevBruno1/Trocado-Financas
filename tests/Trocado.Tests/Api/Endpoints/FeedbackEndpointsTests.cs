using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Trocado.Api.Email;
using Trocado.Core.Enums;

namespace Trocado.Tests.Api.Endpoints;

// Feedback de ponta a ponta: salva no banco E avisa por e-mail quem mantém o Trocado
[Collection("Postgres")]
public class FeedbackEndpointsTests(PostgresFixture db)
{
    private const string Url = "/v1/feedback";
    private const string Owner = "dono@trocado.test"; // Email:FeedbackTo do ApiFactory

    private FakeEmailSender Inbox => (FakeEmailSender)db.Api.Services.GetRequiredService<IEmailSender>();

    private async Task<(HttpClient Client, string Email, Guid UserId)> NewUserAsync()
    {
        var client = db.Api.CreateClient();
        var (token, email) = await db.Api.RegisterAndConfirmAsync(client);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        await using var context = db.CreateContext();
        var userId = await context.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
        return (client, email, userId);
    }

    [Fact]
    public async Task Create_SavesTheFeedback_WithTheAuthorFromTheToken()
    {
        var (client, _, userId) = await NewUserAsync();

        var response = await client.PostAsJsonAsync(Url, new
        {
            type = EFeedbackType.Problem, message = "  O gráfico não aparece no celular.  ", page = "/lancamentos",
            userId = Guid.NewGuid(), // tentativa de falar em nome de outro: ignorada
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        await using var context = db.CreateContext();
        var saved = await context.Feedbacks.SingleAsync(f => f.UserId == userId);
        Assert.Equal(EFeedbackType.Problem, saved.Type);
        Assert.Equal("O gráfico não aparece no celular.", saved.Message); // sem os espaços das pontas
        Assert.Equal("/lancamentos", saved.Page);
    }

    [Fact]
    public async Task Create_EmailsTheOwner_AndReplyGoesToTheAuthor()
    {
        var (client, email, _) = await NewUserAsync();
        var message = $"Ideia {Guid.NewGuid():N}: exportar para o Google Sheets";

        await client.PostAsJsonAsync(Url, new { type = EFeedbackType.Idea, message, page = "/" });

        var sent = Inbox.To(Owner).Single(m => m.TextBody.Contains(message));
        Assert.Equal(email, sent.ReplyTo);                 // "Responder" no Gmail fala direto com a pessoa
        Assert.StartsWith("[Trocado] Ideia:", sent.Subject);
        Assert.Contains(email, sent.TextBody);
    }

    [Fact]
    public async Task Create_EncodesHtml_FromTheMessage()
    {
        // A mensagem é texto livre: um HTML digitado não pode virar HTML no e-mail de quem lê
        var (client, _, _) = await NewUserAsync();
        var marker = Guid.NewGuid().ToString("N");

        await client.PostAsJsonAsync(Url, new { type = EFeedbackType.Idea, message = $"<img src=x onerror=alert(1)> {marker}" });

        var sent = Inbox.To(Owner).Single(m => m.TextBody.Contains(marker));
        Assert.DoesNotContain("<img", sent.HtmlBody);
        Assert.Contains("&lt;img", sent.HtmlBody);
    }

    [Fact]
    public async Task Create_AMultiLineMessage_KeepsTheSubjectOnOneLine()
    {
        var (client, _, _) = await NewUserAsync();
        var marker = Guid.NewGuid().ToString("N");

        await client.PostAsJsonAsync(Url, new { type = EFeedbackType.Praise, message = $"Muito bom!\nAdorei {marker}" });

        var sent = Inbox.To(Owner).Single(m => m.TextBody.Contains(marker));
        Assert.DoesNotContain("\n", sent.Subject);
    }

    [Theory]
    [InlineData("")]
    [InlineData("oi")] // menos de 5 caracteres
    public async Task Create_WithoutARealMessage_Returns400(string message)
    {
        var (client, _, _) = await NewUserAsync();

        var response = await client.PostAsJsonAsync(Url, new { type = EFeedbackType.Idea, message });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_TooLong_Returns400()
    {
        var (client, _, _) = await NewUserAsync();

        var response = await client.PostAsJsonAsync(Url, new { type = EFeedbackType.Idea, message = new string('a', 2001) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_WithAnUnknownType_Returns400()
    {
        var (client, _, _) = await NewUserAsync();

        var response = await client.PostAsJsonAsync(Url, new { type = 99, message = "Uma mensagem qualquer" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_WithoutToken_Returns401()
    {
        var response = await db.Api.CreateClient().PostAsJsonAsync(Url, new { type = EFeedbackType.Idea, message = "Sem login" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task DeletingTheAccount_AlsoDeletesItsFeedback()
    {
        var (client, _, userId) = await NewUserAsync();
        await client.PostAsJsonAsync(Url, new { type = EFeedbackType.Idea, message = "Vou sair, mas fica a ideia" });

        (await client.PostAsJsonAsync("/v1/account/delete", new { password = ApiFactoryExtensions.DefaultPassword }))
            .EnsureSuccessStatusCode();

        await using var context = db.CreateContext();
        Assert.False(await context.Feedbacks.AnyAsync(f => f.UserId == userId));
    }
}
