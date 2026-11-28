using System.ComponentModel.DataAnnotations;
using Trocado.Core.Enums;

namespace Trocado.Core.Requests.Goals;

// Aporte não tem Update na v1: errou, exclui e lança de novo.
public class CreateGoalContributionRequest : Request
{
    // Vem da rota (v1/goals/{goalId}/contributions), não do corpo
    public long GoalId { get; set; }

    [EnumDataType(typeof(EContributionType), ErrorMessage = "Selecione o tipo do aporte (depósito ou retirada).")]
    public EContributionType Type { get; set; }

    [Range(0.01, Configuration.MaxAmount, ErrorMessage = "O valor deve ser maior que zero.")]
    public decimal Amount { get; set; }

    // DateOnly? pela mesma armadilha do lançamento: sem o "?", data ausente vira 01/01/0001 e passa
    [Required(ErrorMessage = "Informe a data do aporte.")]
    public DateOnly? Date { get; set; }
}
