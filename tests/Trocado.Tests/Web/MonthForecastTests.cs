using Trocado.Core.Enums;
using Trocado.Core.Responses.Recurrences;
using Trocado.Core.Responses.Summary;
using Trocado.Web.Shared;

namespace Trocado.Tests.Web;

// A previsão do fim do mês: conta pura, sem banco nem HTTP
public class MonthForecastTests
{
    // 20 de novembro: faltam 10 dias (novembro tem 30)
    private static readonly DateOnly Today = new(2026, 11, 20);

    private static MonthlySummary Summary(decimal income, decimal expense, int year = 2026, int month = 11)
        => new() { Year = year, Month = month, TotalIncome = income, TotalExpense = expense };

    private static MonthTotals Totals(int year, int month, decimal income, decimal expense, decimal variable)
        => new() { Year = year, Month = month, TotalIncome = income, TotalExpense = expense, VariableExpense = variable };

    private static RecurrenceOccurrence Bill(decimal expected, bool paid = false,
        ETransactionType type = ETransactionType.Expense)
        => new()
        {
            Description = "Conta", Type = type, ExpectedAmount = expected, DueDate = new DateOnly(2026, 11, 25),
            TransactionId = paid ? 1 : null, PaidAmount = paid ? expected : null,
        };

    private static MonthBills Bills(params RecurrenceOccurrence[] bills) => new(bills, Today);

    // Outubro (31 dias) e setembro (30 dias): 61 dias, R$ 1.830 de gasto variável = R$ 30/dia
    private static readonly List<MonthTotals> TwoMonthsOfHistory =
    [
        Totals(2026, 9, 5000m, 2400m, 900m),
        Totals(2026, 10, 5000m, 2430m, 930m),
        Totals(2026, 11, 0m, 600m, 600m),
    ];

    [Fact]
    public void Projects_Balance_PendingBills_AndDailySpending()
    {
        var forecast = MonthForecast.Build(
            Summary(income: 0m, expense: 600m),
            Bills(Bill(5000m, type: ETransactionType.Income), Bill(1500m), Bill(120m, paid: true)),
            TwoMonthsOfHistory, Today)!;

        Assert.Equal(-600m, forecast.CurrentBalance);
        Assert.Equal(5000m, forecast.PendingIncome);       // salário ainda não caiu
        Assert.Equal(1500m, forecast.PendingExpenses);     // a conta paga já está no saldo
        Assert.Equal(30m, forecast.DailyVariableAverage);
        Assert.Equal(10, forecast.RemainingDays);
        Assert.Equal(300m, forecast.ProjectedVariableExpenses);
        Assert.Equal(2600m, forecast.ProjectedBalance);    // -600 + 5000 - 1500 - 300
        Assert.Equal((ForecastBasis.History, 2), (forecast.Basis, forecast.BasisMonths));
        Assert.False(forecast.IsRough);
    }

    [Fact]
    public void History_UsesAtMostThreeMonths_AndSkipsEmptyMonthsBeforeSignUp()
    {
        List<MonthTotals> history =
        [
            Totals(2026, 6, 0m, 0m, 0m),            // antes do cadastro: não pode derrubar a média
            Totals(2026, 7, 100m, 9999m, 9999m),    // o 4º mês para trás: fica de fora
            Totals(2026, 8, 100m, 310m, 310m),
            Totals(2026, 9, 100m, 300m, 300m),
            Totals(2026, 10, 100m, 310m, 310m),
            Totals(2026, 11, 0m, 0m, 0m),
        ];

        var forecast = MonthForecast.Build(Summary(0m, 0m), Bills(), history, Today)!;

        Assert.Equal(3, forecast.BasisMonths);
        Assert.Equal(10m, forecast.DailyVariableAverage); // 920 / 92 dias
    }

    [Fact]
    public void NewUser_UsesThisMonthsPace_AndWarnsWhenItIsTooEarly()
    {
        List<MonthTotals> onlyThisMonth = [Totals(2026, 11, 0m, 200m, 200m)];

        var steady = MonthForecast.Build(Summary(0m, 200m), Bills(), onlyThisMonth, Today)!;
        Assert.Equal(ForecastBasis.CurrentMonth, steady.Basis);
        Assert.Equal(10m, steady.DailyVariableAverage); // 200 em 20 dias
        Assert.False(steady.IsRough);

        var early = MonthForecast.Build(Summary(0m, 200m), Bills(), onlyThisMonth, new DateOnly(2026, 11, 4))!;
        Assert.Equal(50m, early.DailyVariableAverage);  // 200 em 4 dias: um mercado grande distorce
        Assert.True(early.IsRough);
    }

    [Fact]
    public void Rounds_OnlyAtTheEnd()
    {
        // R$ 100 em 3 dias = 33,333.../dia; × 27 dias = 900,00 (arredondar antes daria 899,91)
        List<MonthTotals> history = [Totals(2026, 11, 0m, 100m, 100m)];

        var forecast = MonthForecast.Build(Summary(0m, 100m), Bills(), history, new DateOnly(2026, 11, 3))!;

        Assert.Equal(33.33m, forecast.DailyVariableAverage);
        Assert.Equal(900m, forecast.ProjectedVariableExpenses);
    }

    [Fact]
    public void LastDayOfTheMonth_ProjectsNoMoreSpending()
    {
        var forecast = MonthForecast.Build(Summary(1000m, 400m), Bills(), TwoMonthsOfHistory, new DateOnly(2026, 11, 30))!;

        Assert.Equal(0, forecast.RemainingDays);
        Assert.Equal(600m, forecast.ProjectedBalance);
    }

    [Theory]
    [InlineData(2026, 10)] // mês passado: o saldo real já está na tela
    [InlineData(2026, 12)] // mês futuro
    public void OnlyForTheCurrentMonth(int year, int month)
    {
        Assert.Null(MonthForecast.Build(Summary(100m, 50m, year, month), Bills(), TwoMonthsOfHistory, Today));
    }

    [Fact]
    public void NoHistory_OrNothingAtAll_ShowsNoForecast()
    {
        // O histórico falhou ao carregar: sem base para a média, melhor não mostrar
        Assert.Null(MonthForecast.Build(Summary(100m, 50m), Bills(), history: null, Today));
        // Conta nova sem nenhum movimento: "R$ 0,00" não diria nada
        Assert.Null(MonthForecast.Build(Summary(0m, 0m), Bills(), [Totals(2026, 11, 0m, 0m, 0m)], Today));
    }
}
