namespace Trocado.Core.Responses.Summary;

// Um ponto do gráfico de histórico: quanto entrou e saiu num mês
public class MonthTotals
{
    public int Year { get; set; }
    public int Month { get; set; }
    public decimal TotalIncome { get; set; }
    public decimal TotalExpense { get; set; }

    // Calculado, como no MonthlySummary: nunca desatualiza em relação aos dois totais
    public decimal Balance => TotalIncome - TotalExpense;
}
