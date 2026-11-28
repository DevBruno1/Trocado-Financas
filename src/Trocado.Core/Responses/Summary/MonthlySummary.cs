namespace Trocado.Core.Responses.Summary;

public class MonthlySummary
{
    public int Year { get; set; }
    public int Month { get; set; }

    public decimal TotalIncome { get; set; }
    public decimal TotalExpense { get; set; }

    // Calculado: nunca desatualiza em relação aos dois totais. Negativo = gastou mais do que entrou.
    public decimal Balance => TotalIncome - TotalExpense;

    // TODAS as categorias do usuário, mesmo sem lançamento no mês (total 0): a tela de orçamento
    // precisa mostrar "Mercado: R$ 0 de R$ 800", e não esconder a categoria.
    public List<CategorySummary> Categories { get; set; } = [];
}
