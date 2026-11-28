using System.Net;
using System.Net.Http.Json;
using Trocado.Core.Enums;
using Trocado.Core.Models;
using Trocado.Core.Responses;

namespace Trocado.Tests.Api.Endpoints;

// Integração de ponta a ponta: HTTP → endpoint → handler → Postgres.
// As regras de negócio já estão testadas no TransactionHandlerTests; aqui o foco é o que
// é do endpoint: rota, status, Location, UserId, Id da rota, query string e validação.
//
// Cada teste tem o seu usuário (InitializeAsync). O ano aleatório por teste ficou como reforço:
// deixa óbvio, ao ler o teste, que as datas não colidem com as de nenhum outro.
[Collection("Postgres")]
public class TransactionEndpointsTests(PostgresFixture db) : IAsyncLifetime
{
    private const string Url = "/v1/transactions";
    private HttpClient _client = null!;

    // Cada teste se cadastra como um usuário novo e usa o token dele
    public async Task InitializeAsync() => _client = await db.Api.CreateAuthenticatedClientAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    // Ano aleatório e distante: os lançamentos deste teste ficam isolados dos outros
    private readonly int _year = Random.Shared.Next(2100, 9000);
    private DateOnly Day(int month, int day) => new(_year, month, day);
    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd");

    private async Task<Category> CreateCategoryAsync()
    {
        var response = await _client.PostAsJsonAsync("/v1/categories", new
        {
            name = $"Cat-{Guid.NewGuid():N}"[..20], type = ETransactionType.Expense,
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<Response<Category?>>())!.Data!;
    }

    private async Task<Transaction> CreateTransactionAsync(long categoryId, DateOnly date, decimal amount = 10m)
    {
        var response = await _client.PostAsJsonAsync(Url, new
        {
            amount, date = Iso(date), description = "Teste", categoryId,
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<Response<Transaction?>>())!.Data!;
    }

    // Cria direto no banco um lançamento de OUTRO usuário (pela Api, o dono é sempre quem está logado)
    private async Task<Transaction> SeedForAnotherUserAsync(DateOnly date)
    {
        var otherUser = Guid.NewGuid();
        await using var context = db.CreateContext();
        var category = new Category { Name = "Do outro", Type = ETransactionType.Expense, UserId = otherUser };
        var transaction = new Transaction { Amount = 10m, Date = date, Category = category, UserId = otherUser };
        context.Transactions.Add(transaction);
        await context.SaveChangesAsync();
        return transaction;
    }

    private static async Task<Response<Transaction?>> ReadAsync(HttpResponseMessage response)
        => (await response.Content.ReadFromJsonAsync<Response<Transaction?>>())!;

    private async Task<PagedResponse<List<Transaction>>> GetPeriodAsync(string query)
        => (await _client.GetFromJsonAsync<PagedResponse<List<Transaction>>>($"{Url}?{query}"))!;

    // ---------- POST ----------

    [Fact]
    public async Task Post_Valid_Returns201WithLocation()
    {
        var category = await CreateCategoryAsync();

        var response = await _client.PostAsJsonAsync(Url, new
        {
            amount = 42.90m, date = "2026-11-28", description = "Feira", categoryId = category.Id,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadAsync(response);
        Assert.Equal(42.90m, body.Data!.Amount);
        Assert.Equal(new DateOnly(2026, 11, 28), body.Data.Date);
        Assert.Equal($"{Url}/{body.Data.Id}", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Post_CategoryOfAnotherUser_Returns404()
    {
        var others = await SeedForAnotherUserAsync(Day(1, 1));

        var response = await _client.PostAsJsonAsync(Url, new
        {
            amount = 10m, date = "2026-11-28", categoryId = others.CategoryId,
        });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Categoria não encontrada.", (await ReadAsync(response)).Message);
    }

    public static TheoryData<object> InvalidBodies => new()
    {
        new { amount = 0m, date = "2026-11-28", categoryId = 1 },                         // valor zero
        new { amount = 10m, categoryId = 1 },                                             // sem data
        new { amount = 10m, date = "2026-11-28" },                                        // sem categoria
        new { amount = 10m, date = "2026-11-28", categoryId = 1, description = new string('a', 151) },
    };

    [Theory]
    [MemberData(nameof(InvalidBodies))]
    public async Task Post_InvalidBody_Returns400(object body)
    {
        var response = await _client.PostAsJsonAsync(Url, body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Post_MissingDate_ReturnsTheMessageFromTheRequest()
    {
        var response = await _client.PostAsJsonAsync(Url, new { amount = 10m, categoryId = 1 });

        Assert.Contains("Informe a data do lançamento.", await response.Content.ReadAsStringAsync());
    }

    // ---------- GET por Id ----------

    [Fact]
    public async Task GetById_Existing_Returns200WithCategory()
    {
        var category = await CreateCategoryAsync();
        var created = await CreateTransactionAsync(category.Id, Day(5, 10));

        var response = await _client.GetAsync($"{Url}/{created.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadAsync(response);
        Assert.Equal(category.Name, body.Data!.Category.Name);
    }

    [Fact]
    public async Task GetById_OfAnotherUser_Returns404()
    {
        var others = await SeedForAnotherUserAsync(Day(1, 1));

        var response = await _client.GetAsync($"{Url}/{others.Id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetById_NonNumericId_Returns404()
    {
        // A restrição {id:long} faz a rota nem casar
        var response = await _client.GetAsync($"{Url}/abc");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---------- GET por período (query string + [AsParameters]) ----------

    [Fact]
    public async Task GetByPeriod_ReadsDatesFromQueryString()
    {
        var category = await CreateCategoryAsync();
        var inside = await CreateTransactionAsync(category.Id, Day(3, 15));
        await CreateTransactionAsync(category.Id, Day(4, 1)); // fora do período

        var body = await GetPeriodAsync($"startDate={Iso(Day(3, 1))}&endDate={Iso(Day(3, 31))}");

        Assert.Equal(200, body.StatusCode);
        Assert.Equal([inside.Id], body.Data!.Select(x => x.Id));
        Assert.Equal(1, body.TotalCount);
    }

    [Fact]
    public async Task GetByPeriod_ReadsPagingFromQueryString()
    {
        var category = await CreateCategoryAsync();
        for (var day = 1; day <= 5; day++)
            await CreateTransactionAsync(category.Id, Day(6, day));

        var body = await GetPeriodAsync(
            $"startDate={Iso(Day(6, 1))}&endDate={Iso(Day(6, 30))}&pageNumber=2&pageSize=2");

        Assert.Equal(5, body.TotalCount);
        Assert.Equal(2, body.CurrentPage);
        Assert.Equal(2, body.PageSize);
        Assert.Equal(3, body.TotalPages);
        Assert.Equal([Day(6, 3), Day(6, 2)], body.Data!.Select(x => x.Date)); // página 2: dias 3 e 2
    }

    [Fact]
    public async Task GetByPeriod_WithoutPaging_UsesDefaults()
    {
        var body = await GetPeriodAsync($"startDate={Iso(Day(7, 1))}&endDate={Iso(Day(7, 31))}");

        Assert.Equal(1, body.CurrentPage);
        Assert.Equal(25, body.PageSize);
    }

    [Fact]
    public async Task GetByPeriod_UserIdInQueryString_IsIgnored()
    {
        // O ataque: o [JsonIgnore] não protege a query string. Quem protege é o endpoint
        // sobrescrever o UserId com o do servidor.
        var others = await SeedForAnotherUserAsync(Day(8, 10));

        var body = await GetPeriodAsync(
            $"userId={others.UserId}&startDate={Iso(Day(8, 1))}&endDate={Iso(Day(8, 31))}");

        Assert.Empty(body.Data!);
    }

    [Fact]
    public async Task GetByPeriod_EndBeforeStart_Returns400WithMessage()
    {
        // Confirma que o AddValidation roda o IValidatableObject também com [AsParameters]
        var response = await _client.GetAsync($"{Url}?startDate={Iso(Day(9, 30))}&endDate={Iso(Day(9, 1))}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("A data final não pode ser anterior à data inicial.", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("pageNumber=0")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    public async Task GetByPeriod_InvalidPaging_Returns400(string query)
    {
        var response = await _client.GetAsync($"{Url}?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetByPeriod_InvalidDateFormat_Returns400()
    {
        var response = await _client.GetAsync($"{Url}?startDate=28-11-2026");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- PUT ----------

    [Fact]
    public async Task Put_Valid_Returns200AndChanges()
    {
        var category = await CreateCategoryAsync();
        var created = await CreateTransactionAsync(category.Id, Day(10, 1));

        var response = await _client.PutAsJsonAsync($"{Url}/{created.Id}", new
        {
            amount = 77.70m, date = Iso(Day(10, 2)), description = "Corrigido", categoryId = category.Id,
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = await ReadAsync(await _client.GetAsync($"{Url}/{created.Id}"));
        Assert.Equal(77.70m, saved.Data!.Amount);
        Assert.Equal(Day(10, 2), saved.Data.Date);
    }

    [Fact]
    public async Task Put_IdInRouteWins_OverIdInBody()
    {
        var category = await CreateCategoryAsync();
        var target = await CreateTransactionAsync(category.Id, Day(11, 1), amount: 1m);
        var other = await CreateTransactionAsync(category.Id, Day(11, 2), amount: 2m);

        await _client.PutAsJsonAsync($"{Url}/{target.Id}", new
        {
            id = other.Id, amount = 99m, date = Iso(Day(11, 1)), categoryId = category.Id,
        });

        Assert.Equal(99m, (await ReadAsync(await _client.GetAsync($"{Url}/{target.Id}"))).Data!.Amount);
        Assert.Equal(2m, (await ReadAsync(await _client.GetAsync($"{Url}/{other.Id}"))).Data!.Amount);
    }

    [Fact]
    public async Task Put_OfAnotherUser_Returns404()
    {
        var others = await SeedForAnotherUserAsync(Day(1, 1));
        var category = await CreateCategoryAsync();

        var response = await _client.PutAsJsonAsync($"{Url}/{others.Id}", new
        {
            amount = 99m, date = "2026-11-28", categoryId = category.Id,
        });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Put_InvalidBody_Returns400()
    {
        var response = await _client.PutAsJsonAsync($"{Url}/1", new { amount = 0m, date = "2026-11-28", categoryId = 1 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- DELETE ----------

    [Fact]
    public async Task Delete_Existing_Returns200AndThenGetReturns404()
    {
        var category = await CreateCategoryAsync();
        var created = await CreateTransactionAsync(category.Id, Day(12, 1));

        var response = await _client.DeleteAsync($"{Url}/{created.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{Url}/{created.Id}")).StatusCode);
    }

    [Fact]
    public async Task DeleteCategory_WithTransactions_Returns409OverHttp()
    {
        // De ponta a ponta: a exceção do Restrict nunca chega a virar 500
        var category = await CreateCategoryAsync();
        var created = await CreateTransactionAsync(category.Id, Day(12, 15));

        var response = await _client.DeleteAsync($"/v1/categories/{category.Id}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("Esta categoria tem lançamentos e não pode ser excluída.", await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"{Url}/{created.Id}")).StatusCode);
    }

    [Fact]
    public async Task Delete_OfAnotherUser_Returns404()
    {
        var others = await SeedForAnotherUserAsync(Day(1, 1));

        var response = await _client.DeleteAsync($"{Url}/{others.Id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
