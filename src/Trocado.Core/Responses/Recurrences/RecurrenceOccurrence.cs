using Trocado.Core.Enums;

namespace Trocado.Core.Responses.Recurrences;

// Uma linha do checklist do mês: a recorrência naquele mês, já com o vencimento calculado
// e, se lançada, o lançamento que ela virou.
public class RecurrenceOccurrence
{
    public long RecurrenceId { get; set; }
    public string Description { get; set; } = string.Empty;
    public long CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public ETransactionType Type { get; set; }

    public decimal ExpectedAmount { get; set; }
    public DateOnly DueDate { get; set; }

    // Preenchidos quando já foi lançada neste mês
    public long? TransactionId { get; set; }
    public decimal? PaidAmount { get; set; }
    public DateOnly? PaidDate { get; set; }

    public bool IsPaid => TransactionId is not null;

    // "Atrasada" NÃO vem daqui: depende do dia de hoje do USUÁRIO, que só o Blazor sabe
    public bool IsOverdue(DateOnly today) => !IsPaid && DueDate < today;
}
