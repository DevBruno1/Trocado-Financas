using System.Net;
using System.Net.Http.Json;
using Trocado.Core.Enums;
using Trocado.Core.Models;
using Trocado.Core.Responses;
using Trocado.Core.Responses.Summary;

namespace Trocado.Tests.Api.Endpoints;

// HTTP de ponta a ponta. As contas estão no SummaryHandlerTests; aqui: query string, validação,
// login e o JSON com os campos calculados.
[Collection("Postgres")]
public class SummaryEndpointsTests(PostgresFixture db) : IAsyncLifetime
{
    private HttpClient _client = null!;

    public async Task InitializeAsync() => _client = await db.Api.CreateAuthenticatedClientAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<Category> CreateCategoryAsync(HttpClient client, ETransactionType type, decimal? limit = null)
    {
        var response = await client.PostAsJsonAsync("/v1/categories", new
        {
            name = $"Cat-{Guid.NewGuid():N}"[..20], type, monthlyLimit = limit,
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<Response<Category?>>())!.Data!;
    }

    private static async Task CreateTransactionAsync(HttpClient client, long categoryId, string date, decimal amount)
        => (await client.PostAsJsonAsync("/v1/transactions", new { amount, date, categoryId })).EnsureSuccessStatusCode();

    [Fact]
    public async Task Get_ReturnsTheMonth_WithComputedFieldsInJson()
    {
        var salary = await CreateCategoryAsync(_client, ETransactionType.Income);
        var market = await CreateCategoryAsync(_client, ETransactionType.Expense, limit: 800m);
        await CreateTransactionAsync(_client, salary.Id, "2026-11-05", 5000m);
        await CreateTransactionAsync(_client, market.Id, "2026-11-10", 850m);
        await CreateTransactionAsync(_client, market.Id, "2026-12-01", 999m); // outro mês

        var response = await _client.GetAsync("/v1/summary?year=2026&month=11");
        var json = await response.Content.ReadAsStringAsync();
        var body = (await response.Content.ReadFromJsonAsync<Response<MonthlySummary>>())!;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(4150m, body.Data!.Balance);
        // As propriedades calculadas (só get) também vão no JSON, prontas para o Blazor
        Assert.Contains("\"balance\":4150", json);
        Assert.Contains("\"isOverLimit\":true", json);
        Assert.Contains("\"remainingLimit\":-50", json);
    }

    [Theory]
    [InlineData("/v1/summary")]                    // sem ano e mês
    [InlineData("/v1/summary?year=2026")]          // sem mês
    [InlineData("/v1/summary?year=2026&month=13")] // mês inválido
    [InlineData("/v1/summary?year=1999&month=1")]  // ano fora da faixa
    [InlineData("/v1/summary?year=abc&month=1")]   // não é número
    public async Task Get_MissingOrInvalidParameters_Returns400(string url)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Get_WithoutToken_Returns401()
    {
        var response = await db.Api.CreateClient().GetAsync("/v1/summary?year=2026&month=11");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Get_UserIdInQueryString_IsIgnored()
    {
        // Outro usuário com gastos; tentar ler o resumo dele pela URL não funciona
        var other = await db.Api.CreateAuthenticatedClientAsync();
        var category = await CreateCategoryAsync(other, ETransactionType.Expense);
        await CreateTransactionAsync(other, category.Id, "2026-11-05", 777m);
        var otherUserId = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler()
            .ReadJwtToken(other.DefaultRequestHeaders.Authorization!.Parameter).Subject;

        var body = await _client.GetFromJsonAsync<Response<MonthlySummary>>(
            $"/v1/summary?year=2026&month=11&userId={otherUserId}");

        Assert.Equal(0m, body!.Data!.TotalExpense);
        Assert.Empty(body.Data.Categories);
    }

    // ---------- GET /v1/summary/history ----------

    [Fact]
    public async Task History_ReturnsSixMonthsByDefault_WithBalanceInJson()
    {
        var salary = await CreateCategoryAsync(_client, ETransactionType.Income);
        var market = await CreateCategoryAsync(_client, ETransactionType.Expense);
        await CreateTransactionAsync(_client, salary.Id, "2026-11-05", 5000m);
        await CreateTransactionAsync(_client, market.Id, "2026-11-10", 850m);

        var response = await _client.GetAsync("/v1/summary/history?year=2026&month=11");
        var json = await response.Content.ReadAsStringAsync();
        var body = (await response.Content.ReadFromJsonAsync<Response<List<MonthTotals>>>())!;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(6, body.Data!.Count);
        Assert.Equal((2026, 6), (body.Data[0].Year, body.Data[0].Month));
        Assert.Equal(4150m, body.Data[^1].Balance);
        Assert.Contains("\"balance\":4150", json);
    }

    [Theory]
    [InlineData("/v1/summary/history")]                              // sem ano e mês
    [InlineData("/v1/summary/history?year=2026&month=0")]            // mês inválido
    [InlineData("/v1/summary/history?year=2026&month=11&months=0")]  // nenhum mês
    [InlineData("/v1/summary/history?year=2026&month=11&months=13")] // acima do teto
    public async Task History_MissingOrInvalidParameters_Returns400(string url)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task History_WithoutToken_Returns401()
    {
        var response = await db.Api.CreateClient().GetAsync("/v1/summary/history?year=2026&month=11");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
