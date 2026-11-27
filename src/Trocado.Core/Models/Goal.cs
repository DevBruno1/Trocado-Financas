namespace Trocado.Core.Models;

public class Goal
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal TargetAmount { get; set; }
    public DateOnly? Deadline { get; set; }
    public Guid UserId { get; set; }
    public List<GoalContribution> Contributions { get; set; } = [];
}