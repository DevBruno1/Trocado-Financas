using Trocado.Core.Enums;
using Trocado.Core.Responses.Recurrences;

namespace Trocado.Web.Shared;

public enum BillStatus { Paid, Overdue, DueToday, Upcoming }

// As contas recorrentes de um mês, do jeito que a tela e o painel mostram.
// "Hoje" vem de fora (o relógio do usuário): a Api, em UTC, erraria o dia à noite.
public class MonthBills(IReadOnlyList<RecurrenceOccurrence> occurrences, DateOnly today)
{
    public IReadOnlyList<RecurrenceOccurrence> All => occurrences;

    private IEnumerable<RecurrenceOccurrence> Expenses => occurrences.Where(x => x.Type == ETransactionType.Expense);
    private IEnumerable<RecurrenceOccurrence> Incomes => occurrences.Where(x => x.Type == ETransactionType.Income);

    // O que falta pagar usa o valor PREVISTO; o que já foi pago, o valor LANÇADO
    public int PendingCount => Expenses.Count(x => !x.IsPaid);
    public decimal PendingAmount => Expenses.Where(x => !x.IsPaid).Sum(x => x.ExpectedAmount);
    public int OverdueCount => Expenses.Count(x => x.IsOverdue(today));
    public decimal PaidAmount => Expenses.Where(x => x.IsPaid).Sum(x => x.PaidAmount ?? 0);
    public decimal PendingIncomeAmount => Incomes.Where(x => !x.IsPaid).Sum(x => x.ExpectedAmount);

    public BillStatus StatusOf(RecurrenceOccurrence occurrence)
    {
        if (occurrence.IsPaid) return BillStatus.Paid;
        if (occurrence.DueDate < today) return BillStatus.Overdue;
        return occurrence.DueDate == today ? BillStatus.DueToday : BillStatus.Upcoming;
    }

    // O texto do selo: "Paga" / "Recebida", "Atrasada", "Vence hoje", "Vence dia 10"
    public string LabelOf(RecurrenceOccurrence occurrence) => StatusOf(occurrence) switch
    {
        BillStatus.Paid => occurrence.Type == ETransactionType.Income ? "Recebida" : "Paga",
        BillStatus.Overdue => occurrence.Type == ETransactionType.Income ? "Não recebida" : "Atrasada",
        BillStatus.DueToday => "Vence hoje",
        _ => $"Vence dia {occurrence.DueDate.Day}",
    };
}
