using Trocado.Core.Enums;

namespace Trocado.Core.Models;

public class GoalContribution
{
    public long Id { get; set; }
    public EContributionType Type { get; set; }
    public decimal Amount { get; set; }
    public DateOnly Date { get; set; }
    public long GoalId { get; set; }
    public Goal Goal { get; set; } = null!;
}