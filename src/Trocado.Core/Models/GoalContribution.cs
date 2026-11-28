using Trocado.Core.Enums;

namespace Trocado.Core.Models;

public class GoalContribution
{
    public long Id { get; set; }
    public EContributionType Type { get; set; }

    // Sempre positivo: quem diz se entra ou sai é o Type (mesma ideia do Amount do lançamento)
    public decimal Amount { get; set; }
    public DateOnly Date { get; set; }

    // Sem a navegação "Goal Goal" de propósito: Goal → Contributions → Goal → ... seria um
    // ciclo no JSON (500). O dono do aporte é o dono da meta: sempre carregar a meta antes.
    public long GoalId { get; set; }
}
