using System.Globalization;

namespace Trocado.Web.Shared;

// Um mês do calendário, como a tela de lançamentos e o painel usam.
// Vai na URL como "2026-11" (?mes=2026-11): dá F5 ou compartilha o link e o mês continua o mesmo.
public readonly record struct MonthPeriod(int Year, int Month)
{
    private static readonly CultureInfo PtBr = new("pt-BR");

    public DateOnly FirstDay => new(Year, Month, 1);
    public DateOnly LastDay => FirstDay.AddMonths(1).AddDays(-1);

    public MonthPeriod Previous() => From(FirstDay.AddMonths(-1));
    public MonthPeriod Next() => From(FirstDay.AddMonths(1));

    // "novembro de 2026", para usar no meio de uma frase ("Nada em novembro de 2026")
    public string Label => FirstDay.ToString("MMMM 'de' yyyy", PtBr);

    // "Novembro de 2026", para título. Só a 1ª letra: o text-transform: capitalize do CSS
    // deixaria "Novembro De 2026", com o "De" maiúsculo.
    public string Title => char.ToUpper(Label[0], PtBr) + Label[1..];

    public string QueryValue => $"{Year:D4}-{Month:D2}";

    public static MonthPeriod From(DateOnly date) => new(date.Year, date.Month);

    // Valor inválido ou ausente na URL → o mês de hoje (do relógio do USUÁRIO, que é o certo)
    public static MonthPeriod Parse(string? value, DateOnly today)
    {
        if (value is not null
            && DateOnly.TryParseExact($"{value}-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            return From(date);

        return From(today);
    }
}
