namespace Trocado.Core.Models;

// Uma conta (ou receita) que se repete todo mês: aluguel, internet, assinatura, salário.
// Não é um lançamento: é o MOLDE. Todo mês ela aparece no checklist como "a pagar" e, ao ser
// lançada, vira um Transaction normal ligado a ela (Transaction.RecurrenceId + RecurrenceMonth).
public class Recurrence
{
    public long Id { get; set; }
    public string Description { get; set; } = string.Empty;

    // O valor PREVISTO. O lançado pode ser outro (a conta de luz muda todo mês).
    public decimal Amount { get; set; }

    // 1 a 31. Em mês mais curto, vence no último dia (31 em fevereiro → 28 ou 29).
    public int DayOfMonth { get; set; }

    // A categoria diz se é despesa ou receita, como nos lançamentos
    public long CategoryId { get; set; }
    public Category Category { get; set; } = null!;

    // Sempre o dia 1 do mês. Fim opcional: um parcelamento de 10x termina; o aluguel, não.
    public DateOnly StartMonth { get; set; }
    public DateOnly? EndMonth { get; set; }

    public Guid UserId { get; set; }
}
