using System.ComponentModel.DataAnnotations;

namespace Trocado.Core.Requests.Transactions;

public class GetTransactionsByPeriodRequest : PagedRequest, IValidatableObject
{
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        // Só compara se as duas vieram; se faltar uma, o handler completa com o mês atual
        if (StartDate.HasValue && EndDate.HasValue && EndDate < StartDate)
            yield return new ValidationResult(
                "A data final não pode ser anterior à data inicial.",
                [nameof(EndDate)]);
    }
}
