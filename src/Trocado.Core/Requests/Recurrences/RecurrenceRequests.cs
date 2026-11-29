using System.ComponentModel.DataAnnotations;

namespace Trocado.Core.Requests.Recurrences;

// Mesmos campos da criação; o Id vem da rota. Mudar o valor ou o dia vale para os meses
// AINDA NÃO lançados: o que já virou lançamento fica como foi.
public class UpdateRecurrenceRequest : CreateRecurrenceRequest
{
    public long Id { get; set; }
}

public class DeleteRecurrenceRequest : Request
{
    public long Id { get; set; }
}

public class GetAllRecurrencesRequest : Request;

// O checklist de um mês. Ano e mês vêm do Blazor (data local), como no resumo.
public class GetRecurrencesByMonthRequest : Request
{
    [Range(2000, 2100, ErrorMessage = "Informe um ano entre {1} e {2}.")]
    public int Year { get; set; }

    [Range(1, 12, ErrorMessage = "Informe um mês entre {1} e {2}.")]
    public int Month { get; set; }
}

// "Lançar": vira um lançamento de verdade. Valor e data vêm da tela (já preenchidos com o
// previsto e o vencimento, mas a pessoa pode mudar: a conta de luz nunca é igual).
public class PayRecurrenceRequest : Request
{
    public long RecurrenceId { get; set; } // da rota

    [Range(2000, 2100, ErrorMessage = "Informe um ano entre {1} e {2}.")]
    public int Year { get; set; }

    [Range(1, 12, ErrorMessage = "Informe um mês entre {1} e {2}.")]
    public int Month { get; set; }

    [Range(0.01, Configuration.MaxAmount, ErrorMessage = "O valor deve ser maior que zero.")]
    public decimal Amount { get; set; }

    [Required(ErrorMessage = "Informe a data.")]
    public DateOnly? Date { get; set; }
}
