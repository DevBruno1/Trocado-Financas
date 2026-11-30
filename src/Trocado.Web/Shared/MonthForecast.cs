using Trocado.Core.Responses.Summary;

namespace Trocado.Web.Shared;

// De onde veio a média de gasto do dia a dia
public enum ForecastBasis
{
    History,      // meses anteriores com movimento (até 3): o mais confiável
    CurrentMonth, // usuário novo: só o ritmo deste mês até hoje
}

// "Se continuar assim, você termina o mês com R$ X."
//
// previsão = saldo do mês até agora
//          + receitas recorrentes ainda não recebidas (salário que cai dia 5)
//          - contas do mês ainda não pagas (pelo valor PREVISTO)
//          - gasto do dia a dia × dias que faltam
//
// As contas fixas entram pelo checklist, e só o gasto VARIÁVEL é projetado pela média: se a média
// incluísse o aluguel, ele seria contado duas vezes. Por isso a Api separa o VariableExpense.
// Calculado no navegador porque depende do "hoje" do usuário (a Api, em UTC, erraria à noite).
public class MonthForecast
{
    // Quantos meses anteriores entram na média: o suficiente para suavizar um mês atípico,
    // pouco o bastante para refletir a vida atual (mudou de cidade, o gasto mudou)
    public const int HistoryMonths = 3;

    // Com menos dias que isso e sem histórico, a média do mês ainda oscila muito
    public const int MinDaysForSteadyPace = 7;

    public decimal CurrentBalance { get; private init; }
    public decimal PendingIncome { get; private init; }
    public decimal PendingExpenses { get; private init; }
    public decimal DailyVariableAverage { get; private init; }
    public int RemainingDays { get; private init; }
    public decimal ProjectedVariableExpenses { get; private init; }
    public ForecastBasis Basis { get; private init; }
    public int BasisMonths { get; private init; }

    // Usuário novo, começo do mês: a previsão aparece, mas avisando que ainda é um chute
    public bool IsRough => Basis == ForecastBasis.CurrentMonth && RemainingDays > 0 && DaysElapsed < MinDaysForSteadyPace;

    public decimal ProjectedBalance => CurrentBalance + PendingIncome - PendingExpenses - ProjectedVariableExpenses;

    private int DaysElapsed { get; init; }

    // null = não há previsão para mostrar: mês passado (já tem o saldo real), mês futuro,
    // histórico indisponível ou nenhum movimento para basear a conta
    public static MonthForecast? Build(MonthlySummary summary, MonthBills bills,
        IReadOnlyList<MonthTotals>? history, DateOnly today)
    {
        if (summary.Year != today.Year || summary.Month != today.Month || history is null)
            return null;

        var thisMonth = history.FirstOrDefault(x => x.Year == today.Year && x.Month == today.Month);

        // Os meses anteriores que tiveram movimento: um mês zerado de antes do cadastro
        // derrubaria a média sem motivo
        var previous = history
            .Where(x => (x.Year, x.Month).CompareTo((today.Year, today.Month)) < 0)
            .Where(x => x.TotalIncome > 0 || x.TotalExpense > 0)
            .OrderByDescending(x => (x.Year, x.Month))
            .Take(HistoryMonths)
            .ToList();

        decimal dailyAverage;
        ForecastBasis basis;
        if (previous.Count > 0)
        {
            var days = previous.Sum(x => DateTime.DaysInMonth(x.Year, x.Month));
            dailyAverage = previous.Sum(x => x.VariableExpense) / days;
            basis = ForecastBasis.History;
        }
        else
        {
            dailyAverage = (thisMonth?.VariableExpense ?? 0) / today.Day;
            basis = ForecastBasis.CurrentMonth;
        }

        var hasAnything = summary.TotalIncome > 0 || summary.TotalExpense > 0 || bills.All.Count > 0 || dailyAverage > 0;
        if (!hasAnything)
            return null;

        var remainingDays = DateTime.DaysInMonth(today.Year, today.Month) - today.Day;

        return new MonthForecast
        {
            CurrentBalance = summary.Balance,
            PendingIncome = bills.PendingIncomeAmount,
            PendingExpenses = bills.PendingAmount,
            // Arredonda só no fim: arredondar a média diária primeiro erraria centavos × dias
            DailyVariableAverage = Round(dailyAverage),
            RemainingDays = remainingDays,
            ProjectedVariableExpenses = Round(dailyAverage * remainingDays),
            Basis = basis,
            BasisMonths = previous.Count,
            DaysElapsed = today.Day,
        };
    }

    // Centavos como as pessoas esperam (o padrão do .NET é o arredondamento bancário)
    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
