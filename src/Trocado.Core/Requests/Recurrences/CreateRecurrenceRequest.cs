using System.ComponentModel.DataAnnotations;

namespace Trocado.Core.Requests.Recurrences;

public class CreateRecurrenceRequest : Request
{
    [Required(ErrorMessage = "Informe a descrição.")]
    [MinLength(Configuration.RecurrenceDescriptionMinLength, ErrorMessage = "A descrição precisa ter pelo menos {1} caracteres.")]
    [MaxLength(Configuration.RecurrenceDescriptionMaxLength, ErrorMessage = "A descrição pode ter no máximo {1} caracteres.")]
    public string Description { get; set; } = string.Empty;

    [Range(0.01, Configuration.MaxAmount, ErrorMessage = "O valor deve ser maior que zero.")]
    public decimal Amount { get; set; }

    [Range(1, 31, ErrorMessage = "O dia do vencimento vai de {1} a {2}.")]
    public int DayOfMonth { get; set; } = 10;

    [Range(1, long.MaxValue, ErrorMessage = "Selecione uma categoria.")]
    public long CategoryId { get; set; }

    // Qualquer dia do mês serve: a Api guarda o dia 1. O Blazor manda o mês da tela.
    [Required(ErrorMessage = "Informe o mês de início.")]
    public DateOnly? StartMonth { get; set; }

    // Opcional (parcelamento). Precisa ser igual ou depois do início: o handler confere.
    public DateOnly? EndMonth { get; set; }
}
