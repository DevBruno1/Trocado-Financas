namespace Trocado.Core.Requests.Goals;

public class DeleteGoalContributionRequest : Request
{
    public long GoalId { get; set; }
    public long Id { get; set; }
}
