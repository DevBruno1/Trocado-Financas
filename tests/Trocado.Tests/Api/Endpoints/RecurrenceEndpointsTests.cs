using System.Net;
using System.Net.Http.Json;
using Trocado.Core.Enums;
using Trocado.Core.Models;
using Trocado.Core.Responses;
using Trocado.Core.Responses.Recurrences;
using Trocado.Core.Responses.Summary;

namespace Trocado.Tests.Api.Endpoints;

// Contas recorrentes de ponta a ponta: cadastro, checklist do mês, "Lançar" e o que acontece
// com os lançamentos quando a conta muda ou é excluída.
[Collection("Postgres")]
public class RecurrenceEndpointsTests(PostgresFixture db) : IAsyncLifetime
{
    private HttpClient _client = null!;

    public async Task InitializeAsync() => _client = await db.Api.CreateAuthenticatedClientAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    // ---------- Auxiliares ----------

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
        => (await response.Content.ReadFromJsonAsync<Response<T>>())!.Data!;

    private async Task<Category> CreateCategoryAsync(ETransactionType type = ETransactionType.Expense, HttpClient? client = null)
    {
        var response = await (client ?? _client).PostAsJsonAsync("/v1/categories",
            new { name = $"Cat-{Guid.NewGuid():N}"[..20], type });
        response.EnsureSuccessStatusCode();
        return await ReadAsync<Category>(response);
    }

    private Task<HttpResponseMessage> PostRecurrenceAsync(object body) => _client.PostAsJsonAsync("/v1/recurrences", body);

    private async Task<Recurrence> CreateRecurrenceAsync(long categoryId, string description = "Internet",
        decimal amount = 120m, int day = 10, string start = "2026-11-01", string? end = null)
    {
        var response = await PostRecurrenceAsync(new
        {
            description, amount, dayOfMonth = day, categoryId, startMonth = start, endMonth = end,
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await ReadAsync<Recurrence>(response);
    }

    private async Task<List<RecurrenceOccurrence>> MonthAsync(int year, int month)
    {
        var response = await _client.GetAsync($"/v1/recurrences/month?year={year}&month={month}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync<List<RecurrenceOccurrence>>(response);
    }

    private Task<HttpResponseMessage> PayAsync(long id, int year, int month, decimal amount = 120m, string date = "2026-11-10")
        => _client.PostAsJsonAsync($"/v1/recurrences/{id}/pay", new { year, month, amount, date });

    // ---------- Cadastro ----------

    [Fact]
    public async Task Create_SavesTheStartAsTheFirstDayOfTheMonth_AndReturnsTheCategory()
    {
        var category = await CreateCategoryAsync();

        var recurrence = await CreateRecurrenceAsync(category.Id, start: "2026-11-17");

        Assert.Equal(new DateOnly(2026, 11, 1), recurrence.StartMonth);
        Assert.Equal(category.Name, recurrence.Category.Name);
    }

    [Theory]
    [InlineData("Internet", 120, 0)]    // dia 0
    [InlineData("Internet", 120, 32)]   // dia 32
    [InlineData("Internet", 0, 10)]     // valor zero
    [InlineData("A", 120, 10)]          // descrição curta
    public async Task Create_Invalid_Returns400(string description, decimal amount, int day)
    {
        var category = await CreateCategoryAsync();

        var response = await PostRecurrenceAsync(new
        {
            description, amount, dayOfMonth = day, categoryId = category.Id, startMonth = "2026-11-01",
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_EndBeforeStart_Returns400()
    {
        var category = await CreateCategoryAsync();

        var response = await PostRecurrenceAsync(new
        {
            description = "Parcela", amount = 100m, dayOfMonth = 5, categoryId = category.Id,
            startMonth = "2026-11-01", endMonth = "2026-10-01",
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_WithAnotherUsersCategory_Returns404()
    {
        var otherClient = await db.Api.CreateAuthenticatedClientAsync();
        var theirs = await CreateCategoryAsync(client: otherClient);

        var response = await PostRecurrenceAsync(new
        {
            description = "Internet", amount = 120m, dayOfMonth = 10, categoryId = theirs.Id, startMonth = "2026-11-01",
        });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---------- Checklist do mês ----------

    [Fact]
    public async Task Month_ListsTheActiveOnes_ByDueDate_AllPending()
    {
        var category = await CreateCategoryAsync();
        await CreateRecurrenceAsync(category.Id, "Aluguel", 1500m, day: 20);
        await CreateRecurrenceAsync(category.Id, "Internet", 120m, day: 5);

        var month = await MonthAsync(2026, 11);

        Assert.Equal(["Internet", "Aluguel"], month.Select(x => x.Description));
        Assert.Equal(new DateOnly(2026, 11, 5), month[0].DueDate);
        Assert.All(month, x => Assert.False(x.IsPaid));
        Assert.Equal(ETransactionType.Expense, month[0].Type);
    }

    [Theory]
    [InlineData(2027, 2, 28)] // fevereiro comum
    [InlineData(2028, 2, 29)] // bissexto
    [InlineData(2026, 11, 30)]
    [InlineData(2026, 12, 31)]
    public async Task Month_Day31_InAShorterMonth_IsDueOnTheLastDay(int year, int monthNumber, int expectedDay)
    {
        var category = await CreateCategoryAsync();
        await CreateRecurrenceAsync(category.Id, day: 31);

        var month = await MonthAsync(year, monthNumber);

        Assert.Equal(new DateOnly(year, monthNumber, expectedDay), Assert.Single(month).DueDate);
    }

    [Theory]
    [InlineData(2026, 10, false)] // antes do início
    [InlineData(2026, 11, true)]  // início
    [InlineData(2027, 1, true)]   // último mês
    [InlineData(2027, 2, false)]  // depois do fim
    public async Task Month_RespectsTheStartAndTheEnd(int year, int monthNumber, bool appears)
    {
        var category = await CreateCategoryAsync();
        await CreateRecurrenceAsync(category.Id, "Parcela do sofá", start: "2026-11-01", end: "2027-01-15");

        var month = await MonthAsync(year, monthNumber);

        Assert.Equal(appears, month.Count == 1);
    }

    [Fact]
    public async Task Month_InvalidMonth_Returns400()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.GetAsync("/v1/recurrences/month?year=2026&month=13")).StatusCode);
    }

    // ---------- Lançar ----------

    [Fact]
    public async Task Pay_CreatesARealTransaction_WithTheAmountTyped_AndTheBillShowsAsPaid()
    {
        var category = await CreateCategoryAsync();
        var light = await CreateRecurrenceAsync(category.Id, "Conta de luz", 180m, day: 15);

        // A conta de luz veio diferente do previsto
        var response = await PayAsync(light.Id, 2026, 11, amount: 213.47m, date: "2026-11-14");
        var transaction = await ReadAsync<Transaction>(response);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("Conta de luz", transaction.Description);
        Assert.Equal(category.Id, transaction.CategoryId);

        var occurrence = Assert.Single(await MonthAsync(2026, 11));
        Assert.True(occurrence.IsPaid);
        Assert.Equal(213.47m, occurrence.PaidAmount);
        Assert.Equal(180m, occurrence.ExpectedAmount);

        // É um lançamento como qualquer outro: entra no resumo do mês
        var summary = await ReadAsync<MonthlySummary>(await _client.GetAsync("/v1/summary?year=2026&month=11"));
        Assert.Equal(213.47m, summary.TotalExpense);
    }

    [Fact]
    public async Task Pay_TwiceInTheSameMonth_Returns409_ButNextMonthIsFine()
    {
        var category = await CreateCategoryAsync();
        var internet = await CreateRecurrenceAsync(category.Id);

        await PayAsync(internet.Id, 2026, 11);

        Assert.Equal(HttpStatusCode.Conflict, (await PayAsync(internet.Id, 2026, 11)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await PayAsync(internet.Id, 2026, 12, date: "2026-12-10")).StatusCode);
    }

    [Fact]
    public async Task Pay_TwoClicksAtOnce_OnlyOneTransaction()
    {
        // O índice único do banco segura: conferir antes com um SELECT deixaria os dois passarem
        var category = await CreateCategoryAsync();
        var internet = await CreateRecurrenceAsync(category.Id);

        var responses = await Task.WhenAll(PayAsync(internet.Id, 2026, 11), PayAsync(internet.Id, 2026, 11));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Pay_OutsideTheActiveMonths_Returns400()
    {
        var category = await CreateCategoryAsync();
        var recurrence = await CreateRecurrenceAsync(category.Id, start: "2026-11-01");

        Assert.Equal(HttpStatusCode.BadRequest, (await PayAsync(recurrence.Id, 2026, 10, date: "2026-10-10")).StatusCode);
    }

    [Fact]
    public async Task DeletingTheTransaction_BringsTheBillBackToPending()
    {
        var category = await CreateCategoryAsync();
        var internet = await CreateRecurrenceAsync(category.Id);
        var transaction = await ReadAsync<Transaction>(await PayAsync(internet.Id, 2026, 11));

        await _client.DeleteAsync($"/v1/transactions/{transaction.Id}");

        Assert.False(Assert.Single(await MonthAsync(2026, 11)).IsPaid);
        Assert.Equal(HttpStatusCode.Created, (await PayAsync(internet.Id, 2026, 11)).StatusCode); // pode lançar de novo
    }

    // ---------- Editar e excluir ----------

    [Fact]
    public async Task Update_ChangesWhatIsExpected_ButNotWhatWasAlreadyPaid()
    {
        var category = await CreateCategoryAsync();
        var gym = await CreateRecurrenceAsync(category.Id, "Academia", 100m);
        await PayAsync(gym.Id, 2026, 11, amount: 100m);

        var update = await _client.PutAsJsonAsync($"/v1/recurrences/{gym.Id}", new
        {
            description = "Academia", amount = 130m, dayOfMonth = 10, categoryId = category.Id, startMonth = "2026-11-01",
        });

        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        Assert.Equal(100m, Assert.Single(await MonthAsync(2026, 11)).PaidAmount);     // o que foi pago fica
        Assert.Equal(130m, Assert.Single(await MonthAsync(2026, 12)).ExpectedAmount); // daqui para frente, 130
    }

    [Fact]
    public async Task Delete_RemovesTheBill_ButKeepsTheTransactionsItCreated()
    {
        var category = await CreateCategoryAsync();
        var streaming = await CreateRecurrenceAsync(category.Id, "Streaming", 55.90m);
        var transaction = await ReadAsync<Transaction>(await PayAsync(streaming.Id, 2026, 11, amount: 55.90m));

        var delete = await _client.DeleteAsync($"/v1/recurrences/{streaming.Id}");

        Assert.Equal(HttpStatusCode.OK, delete.StatusCode);
        Assert.Empty(await MonthAsync(2026, 11));
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"/v1/transactions/{transaction.Id}")).StatusCode);
    }

    [Fact]
    public async Task DeletingACategoryUsedByABill_Returns409()
    {
        var category = await CreateCategoryAsync();
        await CreateRecurrenceAsync(category.Id);

        Assert.Equal(HttpStatusCode.Conflict, (await _client.DeleteAsync($"/v1/categories/{category.Id}")).StatusCode);
    }

    // ---------- Isolamento entre usuários ----------

    [Fact]
    public async Task AnotherUser_CannotSee_Change_Delete_OrPayMyBills()
    {
        var category = await CreateCategoryAsync();
        var mine = await CreateRecurrenceAsync(category.Id);
        var other = await db.Api.CreateAuthenticatedClientAsync();

        var list = await ReadAsync<List<Recurrence>>(await other.GetAsync("/v1/recurrences"));
        var month = await ReadAsync<List<RecurrenceOccurrence>>(await other.GetAsync("/v1/recurrences/month?year=2026&month=11"));
        var update = await other.PutAsJsonAsync($"/v1/recurrences/{mine.Id}", new
        {
            description = "Hackeado", amount = 1m, dayOfMonth = 1, categoryId = category.Id, startMonth = "2026-11-01",
        });
        var pay = await other.PostAsJsonAsync($"/v1/recurrences/{mine.Id}/pay",
            new { year = 2026, month = 11, amount = 1m, date = "2026-11-10" });
        var delete = await other.DeleteAsync($"/v1/recurrences/{mine.Id}");

        Assert.Empty(list);
        Assert.Empty(month);
        Assert.Equal(HttpStatusCode.NotFound, update.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, pay.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        Assert.Equal("Internet", Assert.Single(await MonthAsync(2026, 11)).Description); // nada mudou
    }

    [Fact]
    public async Task WithoutToken_Returns401()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await db.Api.CreateClient().GetAsync("/v1/recurrences")).StatusCode);
    }
}
