using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Trocado.Core.Enums;
using Trocado.Core.Models;
using Trocado.Core.Responses;
using Trocado.Core.Responses.Account;

namespace Trocado.Tests.Api.Endpoints;

// Excluir a conta, de ponta a ponta (HTTP → AccountHandler → Postgres de verdade).
// O ponto principal: TUDO do usuário some, e NADA de outro usuário é tocado.
[Collection("Postgres")]
public class DeleteAccountTests(PostgresFixture db)
{
    private const string Password = ApiFactoryExtensions.DefaultPassword;
    private const string Url = "/v1/account/delete";

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
        => (await response.Content.ReadFromJsonAsync<Response<T>>())!.Data!;

    private async Task<(HttpClient Client, string Email, Guid UserId)> NewUserAsync()
    {
        var client = db.Api.CreateClient();
        var (token, email) = await db.Api.RegisterAndConfirmAsync(client);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        await using var context = db.CreateContext();
        var userId = await context.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
        return (client, email, userId);
    }

    // Um pouco de cada coisa: categoria, lançamento, conta do mês paga (gera lançamento ligado
    // a ela), meta com aporte. São exatamente as dependências que decidem a ordem dos DELETEs.
    private static async Task FillWithDataAsync(HttpClient client)
    {
        var category = await ReadAsync<Category>(await client.PostAsJsonAsync("/v1/categories",
            new { name = "Moradia", type = ETransactionType.Expense }));

        (await client.PostAsJsonAsync("/v1/transactions",
            new { amount = 50m, date = "2026-11-05", description = "Mercado", categoryId = category.Id }))
            .EnsureSuccessStatusCode();

        var recurrence = await ReadAsync<Recurrence>(await client.PostAsJsonAsync("/v1/recurrences",
            new { description = "Aluguel", amount = 1500m, dayOfMonth = 5, categoryId = category.Id, startMonth = "2026-11-01" }));
        (await client.PostAsJsonAsync($"/v1/recurrences/{recurrence.Id}/pay",
            new { year = 2026, month = 11, amount = 1500m, date = "2026-11-05" })).EnsureSuccessStatusCode();

        var goal = await ReadAsync<Goal>(await client.PostAsJsonAsync("/v1/goals", new { name = "Viagem", targetAmount = 3000m }));
        (await client.PostAsJsonAsync($"/v1/goals/{goal.Id}/contributions",
            new { type = EContributionType.Deposit, amount = 100m, date = "2026-11-28" })).EnsureSuccessStatusCode();
    }

    private async Task<int> CountEverythingOfAsync(Guid userId)
    {
        await using var context = db.CreateContext();
        var goalIds = context.Goals.Where(g => g.UserId == userId).Select(g => g.Id);

        return await context.Users.CountAsync(u => u.Id == userId)
               + await context.RefreshTokens.CountAsync(t => t.UserId == userId)
               + await context.Categories.CountAsync(c => c.UserId == userId)
               + await context.Transactions.CountAsync(t => t.UserId == userId)
               + await context.Recurrences.CountAsync(r => r.UserId == userId)
               + await goalIds.CountAsync()
               + await context.GoalContributions.CountAsync(c => goalIds.Contains(c.GoalId));
    }

    [Fact]
    public async Task Delete_RemovesTheAccountAndEverythingInIt()
    {
        var (client, _, userId) = await NewUserAsync();
        await FillWithDataAsync(client);
        Assert.True(await CountEverythingOfAsync(userId) > 0); // controle: os dados existiam mesmo

        var response = await client.PostAsJsonAsync(Url, new { password = Password });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, await CountEverythingOfAsync(userId));
    }

    [Fact]
    public async Task Delete_DoesNotTouchOtherUsersData()
    {
        var (ana, _, _) = await NewUserAsync();
        var (bia, _, biaId) = await NewUserAsync();
        await FillWithDataAsync(ana);
        await FillWithDataAsync(bia);
        var biasBefore = await CountEverythingOfAsync(biaId);

        (await ana.PostAsJsonAsync(Url, new { password = Password })).EnsureSuccessStatusCode();

        Assert.Equal(biasBefore, await CountEverythingOfAsync(biaId));
        Assert.Equal(HttpStatusCode.OK, (await bia.GetAsync("/v1/categories")).StatusCode);
    }

    [Fact]
    public async Task AfterDelete_TheEmailCanNoLongerLogIn_AndTheSessionsAreDead()
    {
        var (client, email, _) = await NewUserAsync();
        var login = await client.PostAsJsonAsync("/v1/account/login", new { email, password = Password });
        var tokens = await ReadAsync<TokenResponse>(login);

        (await client.PostAsJsonAsync(Url, new { password = Password })).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.PostAsJsonAsync("/v1/account/login", new { email, password = Password })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.PostAsJsonAsync("/v1/account/refresh", new { refreshToken = tokens.RefreshToken })).StatusCode);
    }

    [Fact]
    public async Task AfterDelete_TheSameEmailCanSignUpAgain_FromScratch()
    {
        var (client, email, _) = await NewUserAsync();
        await FillWithDataAsync(client);
        (await client.PostAsJsonAsync(Url, new { password = Password })).EnsureSuccessStatusCode();

        var fresh = db.Api.CreateClient();
        var (token, _) = await db.Api.RegisterAndConfirmAsync(fresh, email);
        fresh.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var categories = await fresh.GetFromJsonAsync<Response<List<Category>>>("/v1/categories");
        Assert.DoesNotContain(categories!.Data!, c => c.Name == "Moradia"); // nada da conta antiga volta
    }

    [Fact]
    public async Task Delete_WithTheWrongPassword_Returns400_AndKeepsEverything()
    {
        var (client, _, userId) = await NewUserAsync();
        await FillWithDataAsync(client);
        var before = await CountEverythingOfAsync(userId);

        var response = await client.PostAsJsonAsync(Url, new { password = "senha-errada-1" });

        // 400, e não 401: um 401 faria o Blazor achar que a sessão caiu e deslogar a pessoa
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Senha incorreta.", (await response.Content.ReadFromJsonAsync<Response<object?>>())!.Message);
        Assert.Equal(before, await CountEverythingOfAsync(userId));
    }

    [Fact]
    public async Task Delete_FiveWrongPasswords_LockTheAccount_LikeTheLogin()
    {
        var (client, _, userId) = await NewUserAsync();
        for (var i = 0; i < 5; i++)
            await client.PostAsJsonAsync(Url, new { password = "senha-errada-1" });

        // Agora nem a senha certa passa: senão o bloqueio não protegeria nada
        var response = await client.PostAsJsonAsync(Url, new { password = Password });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("15 minutos", (await response.Content.ReadFromJsonAsync<Response<object?>>())!.Message);
        Assert.True(await CountEverythingOfAsync(userId) > 0);
    }

    [Fact]
    public async Task Delete_WithoutPassword_Returns400()
    {
        var (client, _, _) = await NewUserAsync();

        var response = await client.PostAsJsonAsync(Url, new { password = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Delete_WithoutToken_Returns401()
    {
        var response = await db.Api.CreateClient().PostAsJsonAsync(Url, new { password = Password });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Delete_TwiceWithTheSameToken_Returns404()
    {
        // O access token ainda vale por até 15 min depois da exclusão (é um JWT: a Api não
        // guarda estado dele). Excluir de novo com ele não pode dar 500.
        var (client, _, _) = await NewUserAsync();
        (await client.PostAsJsonAsync(Url, new { password = Password })).EnsureSuccessStatusCode();

        var response = await client.PostAsJsonAsync(Url, new { password = Password });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
