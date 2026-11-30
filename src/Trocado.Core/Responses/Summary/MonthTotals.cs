namespace Trocado.Core.Responses.Summary;

// Um ponto do gráfico de histórico: quanto entrou e saiu num mês
public class MonthTotals
{
    public int Year { get; set; }
    public int Month { get; set; }
    public decimal TotalIncome { get; set; }
    public decimal TotalExpense { get; set; }

    // A parte das despesas que NÃO veio das contas do mês (mercado, delivery, transporte...).
    // É o "gasto do dia a dia" que a previsão do fim do mês projeta pelos dias que faltam;
    // as contas fixas entram na previsão pelo valor previsto, então não podem contar duas vezes.
    public decimal VariableExpense { get; set; }

    // Calculado, como no MonthlySummary: nunca desatualiza em relação aos dois totais
    public decimal Balance => TotalIncome - TotalExpense;
}
