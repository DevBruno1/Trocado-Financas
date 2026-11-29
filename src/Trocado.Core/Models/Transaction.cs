namespace Trocado.Core.Models;

public class Transaction
{
    public long Id { get; set; }
    public decimal Amount { get; set; }
    public DateOnly Date { get; set; }
    public string? Description { get; set; }
    public long CategoryId { get; set; }
    public Category Category { get; set; } = null!;
    public Guid UserId { get; set; }

    // Preenchidos quando o lançamento veio de uma conta recorrente ("Lançar" no checklist):
    // qual recorrência e de qual mês (dia 1). Juntos são únicos: a mesma conta não é paga duas vezes
    // no mês. Excluir o lançamento devolve a conta para "a pagar".
    public long? RecurrenceId { get; set; }
    public DateOnly? RecurrenceMonth { get; set; }
}
