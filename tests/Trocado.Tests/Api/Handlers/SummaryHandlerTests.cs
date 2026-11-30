using Trocado.Api.Handlers;
using Trocado.Core.Enums;
using Trocado.Core.Models;
using Trocado.Core.Requests.Summary;

namespace Trocado.Tests.Api.Handlers;

// Postgres de verdade: o GROUP BY/SUM precisa funcionar no banco, não só na memória
[Collection("Postgres")]
public class SummaryHandlerTests(PostgresFixture db)
{
    private readonly Guid _userId = Guid.NewGuid();

    private async Task<Category> SeedCategoryAsync(string name, ETransactionType type,
        decimal? limit = null, Guid? userId = null)
    {
        await using var context = db.CreateContext();
        var category = new Category { Name = name, Type = type, MonthlyLimit = limit, UserId = userId ?? _userId };
        context.Categories.Add(category);
        await context.SaveChangesAsync();
        return category;
    }

    private async Task SeedTransactionsAsync(Category category, params (int Year, int Month, int Day, decimal Amount)[] items)
    {
        await using var context = db.CreateContext();
        context.Transactions.AddRange(items.Select(i => new Transaction
        {
            Amount = i.Amount, Date = new DateOnly(i.Year, i.Month, i.Day),
            CategoryId = category.Id, UserId = category.UserId,
        }));
        await context.SaveChangesAsync();
    }

    private Task<Trocado.Core.Responses.Response<Trocado.Core.Responses.Summary.MonthlySummary>> GetAsync(int year, int month)
        => new SummaryHandler(db.CreateContext()).GetMonthlyAsync(
            new GetMonthlySummaryRequest { Year = year, Month = month, UserId = _userId });

    [Fact]
    public async Task SumsIncomeAndExpense_ByTheCategoryType()
    {
        var salary = await SeedCategoryAsync("Salário", ETransactionType.Income);
        var market = await SeedCategoryAsync("Mercado", ETransactionType.Expense, limit: 800m);
        var rent = await SeedCategoryAsync("Aluguel", ETransactionType.Expense);
        await SeedTransactionsAsync(salary, (2026, 11, 5, 5000m));
        await SeedTransactionsAsync(market, (2026, 11, 3, 300m), (2026, 11, 20, 450.50m));
        await SeedTransactionsAsync(rent, (2026, 11, 10, 1500m));

        var summary = (await GetAsync(2026, 11)).Data!;

        Assert.Equal(5000m, summary.TotalIncome);
        Assert.Equal(2250.50m, summary.TotalExpense);
        Assert.Equal(2749.50m, summary.Balance);
        Assert.Equal(750.50m, summary.Categories.Single(c => c.CategoryId == market.Id).Total);
    }

    [Fact]
    public async Task OnlyCountsTheMonth_IncludingFirstAndLastDay()
    {
        var market = await SeedCategoryAsync("Mercado", ETransactionType.Expense);
        await SeedTransactionsAsync(market,
            (2026, 10, 31, 1000m), // mês anterior: fora
            (2026, 11, 1, 10m),    // primeiro dia: dentro
            (2026, 11, 30, 20m),   // último dia: dentro
            (2026, 12, 1, 1000m)); // mês seguinte: fora

        var summary = (await GetAsync(2026, 11)).Data!;

        Assert.Equal(30m, summary.TotalExpense);
    }

    [Fact]
    public async Task February_InLeapYear_IncludesThe29th()
    {
        var market = await SeedCategoryAsync("Mercado", ETransactionType.Expense);
        await SeedTransactionsAsync(market, (2028, 2, 29, 99m), (2028, 3, 1, 1m));

        Assert.Equal(99m, (await GetAsync(2028, 2)).Data!.TotalExpense);
    }

    [Fact]
    public async Task IgnoresOtherUsersData()
    {
        var mine = await SeedCategoryAsync("Mercado", ETransactionType.Expense);
        var others = await SeedCategoryAsync("Do outro", ETransactionType.Expense, userId: Guid.NewGuid());
        await SeedTransactionsAsync(mine, (2026, 11, 5, 100m));
        await SeedTransactionsAsync(others, (2026, 11, 5, 9999m));

        var summary = (await GetAsync(2026, 11)).Data!;

        Assert.Equal(100m, summary.TotalExpense);
        Assert.DoesNotContain(summary.Categories, c => c.CategoryId == others.Id);
    }

    [Fact]
    public async Task IgnoresTransactionsOfAnotherUser_EvenPointingToMyCategory()
    {
        // Dado "impossível" pela Api (a 4c barra lançamento em categoria alheia), gravado direto
        // no banco. Garante a 2ª camada: o filtro por UserId nos lançamentos não pode sumir.
        // (Sem este teste, remover esse filtro passava despercebido: a 1ª camada já protegia.)
        var mine = await SeedCategoryAsync("Mercado", ETransactionType.Expense);
        await using (var context = db.CreateContext())
        {
            context.Transactions.Add(new Transaction
            {
                Amount = 9999m, Date = new DateOnly(2026, 11, 5), CategoryId = mine.Id, UserId = Guid.NewGuid(),
            });
            await context.SaveChangesAsync();
        }

        Assert.Equal(0m, (await GetAsync(2026, 11)).Data!.TotalExpense);
    }

    [Fact]
    public async Task CategoriesWithoutTransactions_AppearWithZero()
    {
        // A tela de orçamento precisa mostrar "Lazer: R$ 0 de R$ 300", e não esconder a categoria
        var leisure = await SeedCategoryAsync("Lazer", ETransactionType.Expense, limit: 300m);

        var line = (await GetAsync(2026, 11)).Data!.Categories.Single(c => c.CategoryId == leisure.Id);

        Assert.Equal(0m, line.Total);
        Assert.Equal(300m, line.RemainingLimit);
        Assert.False(line.IsOverLimit);
    }

    [Fact]
    public async Task FlagsCategoriesOverTheLimit()
    {
        var market = await SeedCategoryAsync("Mercado", ETransactionType.Expense, limit: 800m);
        var fuel = await SeedCategoryAsync("Combustível", ETransactionType.Expense, limit: 400m);
        await SeedTransactionsAsync(market, (2026, 11, 5, 600m), (2026, 11, 25, 250m)); // 850
        await SeedTransactionsAsync(fuel, (2026, 11, 5, 100m));

        var categories = (await GetAsync(2026, 11)).Data!.Categories;

        Assert.True(categories.Single(c => c.CategoryId == market.Id).IsOverLimit);
        Assert.Equal(-50m, categories.Single(c => c.CategoryId == market.Id).RemainingLimit);
        Assert.False(categories.Single(c => c.CategoryId == fuel.Id).IsOverLimit);
    }

    [Fact]
    public async Task Orders_ExpensesFirst_BiggestSpendingFirst_ThenName()
    {
        var salary = await SeedCategoryAsync("Salário", ETransactionType.Income);
        var small = await SeedCategoryAsync("Padaria", ETransactionType.Expense);
        var big = await SeedCategoryAsync("Aluguel", ETransactionType.Expense);
        var zeroB = await SeedCategoryAsync("Bbb", ETransactionType.Expense);
        var zeroA = await SeedCategoryAsync("Aaa", ETransactionType.Expense);
        await SeedTransactionsAsync(salary, (2026, 11, 1, 9000m));
        await SeedTransactionsAsync(small, (2026, 11, 1, 50m));
        await SeedTransactionsAsync(big, (2026, 11, 1, 1500m));

        var ids = (await GetAsync(2026, 11)).Data!.Categories.Select(c => c.CategoryId);

        Assert.Equal([big.Id, small.Id, zeroA.Id, zeroB.Id, salary.Id], ids);
    }

    [Fact]
    public async Task EmptyMonth_ReturnsZeros_NotAnError()
    {
        var summary = (await GetAsync(2026, 11));

        Assert.Equal(200, summary.StatusCode);
        Assert.Equal(0m, summary.Data!.TotalIncome);
        Assert.Equal(0m, summary.Data.TotalExpense);
        Assert.Empty(summary.Data.Categories);
        Assert.Equal((2026, 11), (summary.Data.Year, summary.Data.Month));
    }

    // ---------- Histórico mês a mês (gráfico do painel) ----------

    private Task<Trocado.Core.Responses.Response<List<Trocado.Core.Responses.Summary.MonthTotals>>> GetHistoryAsync(
        int year, int month, int months = 6)
        => new SummaryHandler(db.CreateContext()).GetHistoryAsync(
            new GetMonthlyHistoryRequest { Year = year, Month = month, Months = months, UserId = _userId });

    [Fact]
    public async Task History_ReturnsEveryMonth_OldestFirst_AcrossTheYearTurn()
    {
        var history = (await GetHistoryAsync(2027, 2)).Data!;

        Assert.Equal(
            [(2026, 9), (2026, 10), (2026, 11), (2026, 12), (2027, 1), (2027, 2)],
            history.Select(x => (x.Year, x.Month)));
        Assert.All(history, x => Assert.Equal(0m, x.TotalIncome + x.TotalExpense)); // sem dados: zeros
    }

    [Fact]
    public async Task History_SumsPerMonth_ByTheCategoryType_OnlyInsideTheWindow()
    {
        var salary = await SeedCategoryAsync("Salário", ETransactionType.Income);
        var market = await SeedCategoryAsync("Mercado", ETransactionType.Expense);
        var rent = await SeedCategoryAsync("Aluguel", ETransactionType.Expense);
        await SeedTransactionsAsync(salary, (2026, 10, 5, 5000m), (2026, 11, 5, 5200m));
        await SeedTransactionsAsync(market, (2026, 10, 1, 300m), (2026, 10, 31, 200m), (2026, 11, 30, 100m));
        await SeedTransactionsAsync(rent, (2026, 11, 10, 1500m));
        await SeedTransactionsAsync(market,
            (2026, 9, 30, 999m),   // um dia antes da janela de 3 meses (out–dez): fora
            (2027, 1, 1, 999m));   // um dia depois: fora

        var history = (await GetHistoryAsync(2026, 12, months: 3)).Data!;

        var october = history[0];
        Assert.Equal((5000m, 500m, 4500m), (october.TotalIncome, october.TotalExpense, october.Balance));
        var november = history[1];
        Assert.Equal((5200m, 1600m), (november.TotalIncome, november.TotalExpense));
        Assert.Equal((0m, 0m), (history[2].TotalIncome, history[2].TotalExpense)); // dezembro vazio
    }

    [Fact]
    public async Task History_VariableExpense_LeavesOutWhatCameFromMonthlyBills()
    {
        var market = await SeedCategoryAsync("Mercado", ETransactionType.Expense);
        var rent = await SeedCategoryAsync("Aluguel", ETransactionType.Expense);
        var salary = await SeedCategoryAsync("Salário", ETransactionType.Income);
        await SeedTransactionsAsync(market, (2026, 11, 3, 300m), (2026, 11, 20, 150m));
        await SeedTransactionsAsync(rent, (2026, 11, 2, 400m)); // aluguel lançado na mão: é variável
        await using (var context = db.CreateContext())
        {
            var month = new DateOnly(2026, 11, 1);
            var rentBill = new Recurrence { Description = "Aluguel", Amount = 1500m, DayOfMonth = 10, CategoryId = rent.Id, StartMonth = month, UserId = _userId };
            var salaryBill = new Recurrence { Description = "Salário", Amount = 5000m, DayOfMonth = 5, CategoryId = salary.Id, StartMonth = month, UserId = _userId };
            context.Recurrences.AddRange(rentBill, salaryBill);
            await context.SaveChangesAsync();
            context.Transactions.AddRange(
                new Transaction { Amount = 1500m, Date = new DateOnly(2026, 11, 10), CategoryId = rent.Id, UserId = _userId, RecurrenceId = rentBill.Id, RecurrenceMonth = month },
                new Transaction { Amount = 5000m, Date = new DateOnly(2026, 11, 5), CategoryId = salary.Id, UserId = _userId, RecurrenceId = salaryBill.Id, RecurrenceMonth = month });
            await context.SaveChangesAsync();
        }

        var november = Assert.Single((await GetHistoryAsync(2026, 11, months: 1)).Data!);

        Assert.Equal(2350m, november.TotalExpense);   // tudo: 300 + 150 + 400 + 1500
        Assert.Equal(850m, november.VariableExpense); // sem a conta do mês (1500)
        Assert.Equal(5000m, november.TotalIncome);    // receita recorrente continua sendo receita
    }

    [Fact]
    public async Task History_IgnoresOtherUsersData()
    {
        var mine = await SeedCategoryAsync("Mercado", ETransactionType.Expense);
        var theirs = await SeedCategoryAsync("Mercado", ETransactionType.Expense, userId: Guid.NewGuid());
        await SeedTransactionsAsync(mine, (2026, 11, 3, 10m));
        await SeedTransactionsAsync(theirs, (2026, 11, 3, 5000m));

        var history = (await GetHistoryAsync(2026, 11, months: 1)).Data!;

        Assert.Equal(10m, Assert.Single(history).TotalExpense);
    }
}
