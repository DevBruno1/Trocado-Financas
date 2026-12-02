using Trocado.Core.Responses.Summary;

namespace Trocado.Web.Shared;

// Os nomes descrevem o MÊS, e não a pessoa: quem gasta mais do que ganha muitas vezes está com a
// renda apertada, e não esbanjando. Um rótulo como "gastão" faria justamente essa pessoa fechar o app.
public enum SpendingLevel
{
    InTheRed, // gasta mais do que ganha
    Tight,    // sobra até 10% da renda
    Balanced, // sobra de 10% a 20%
    Saver,    // sobra mais de 20% (acima do "20" da regra 50/30/20)
}

// "Nos últimos 3 meses, sobraram 15% da sua renda: Equilibrado."
//
// taxa de sobra = (receitas − despesas) ÷ receitas, somando os meses FECHADOS (o mês atual ainda
// está pela metade: o salário caiu e o mercado não, ou o contrário).
// Calculado no navegador, como a previsão: usa o histórico que o painel já recebe e o "hoje" do usuário.
public class SpendingProfile
{
    // Um mês atípico (IPVA, Natal) não rotula ninguém: a média de 3 suaviza
    public const int WindowMonths = 3;

    public const decimal TightLimit = 0.10m;
    public const decimal BalancedLimit = 0.20m;

    public SpendingLevel Level { get; private init; }

    // Fração da renda que sobrou (0,15 = 15%). Negativa = gastou mais do que ganhou.
    public decimal SavingsRate { get; private init; }

    // Quantos meses entraram na conta (1 a 3: usuário recente tem menos)
    public int Months { get; private init; }

    // O perfil um mês antes, para mostrar a evolução ("antes você estava No limite").
    // null = sem dados suficientes naquela época, ou é o mesmo nível de agora.
    public SpendingLevel? PreviousLevel { get; private init; }

    // null = ainda não dá para dizer nada: o mês não é o atual, ou nenhum mês fechado tem receita
    // lançada. Sem receita, todo mundo apareceria "No vermelho", e isso seria falso: a pessoa só
    // não lançou o salário ainda.
    public static SpendingProfile? Build(IReadOnlyList<MonthTotals>? history, int year, int month, DateOnly today)
    {
        if (history is null || year != today.Year || month != today.Month)
            return null;

        // Meses fechados com algum movimento, do mais recente para o mais antigo. Os vazios ficam de
        // fora: são de antes do cadastro, e não "meses em que a pessoa não gastou nada".
        var closed = history
            .Where(x => (x.Year, x.Month).CompareTo((today.Year, today.Month)) < 0)
            .Where(x => x.TotalIncome > 0 || x.TotalExpense > 0)
            .OrderByDescending(x => (x.Year, x.Month))
            .ToList();

        var current = Rate(closed.Take(WindowMonths).ToList());
        if (current is null)
            return null;

        // A mesma conta, uma janela antes (sem o mês fechado mais recente)
        var before = Rate(closed.Skip(1).Take(WindowMonths).ToList());
        var level = LevelOf(current.Value.Rate);
        SpendingLevel? previous = before is null ? null : LevelOf(before.Value.Rate);

        return new SpendingProfile
        {
            Level = level,
            SavingsRate = current.Value.Rate,
            Months = current.Value.Months,
            PreviousLevel = previous == level ? null : previous,
        };
    }

    // As faixas da tabela: "até 10%" inclui os 10%, "mais de 20%" não inclui os 20%
    public static SpendingLevel LevelOf(decimal rate) => rate switch
    {
        < 0 => SpendingLevel.InTheRed,
        <= TightLimit => SpendingLevel.Tight,
        <= BalancedLimit => SpendingLevel.Balanced,
        _ => SpendingLevel.Saver,
    };

    public static string NameOf(SpendingLevel level) => level switch
    {
        SpendingLevel.InTheRed => "No vermelho",
        SpendingLevel.Tight => "No limite",
        SpendingLevel.Balanced => "Equilibrado",
        _ => "Poupador",
    };

    private static (decimal Rate, int Months)? Rate(IReadOnlyList<MonthTotals> months)
    {
        // Pelo menos um mês com receita na janela: sem renda não existe "quanto sobrou da renda"
        var income = months.Sum(x => x.TotalIncome);
        if (months.Count == 0 || income <= 0)
            return null;

        var expense = months.Sum(x => x.TotalExpense);
        return ((income - expense) / income, months.Count);
    }
}
