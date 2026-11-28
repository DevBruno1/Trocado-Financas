using Trocado.Core.Models;
using Trocado.Core.Requests.Goals;
using Trocado.Core.Responses;

namespace Trocado.Core.Handlers;

public interface IGoalHandler
{
    Task<Response<Goal?>> CreateAsync(CreateGoalRequest request);
    Task<Response<Goal?>> GetByIdAsync(GetGoalByIdRequest request);
    Task<Response<List<Goal>>> GetAllAsync(GetAllGoalsRequest request);
    Task<Response<Goal?>> UpdateAsync(UpdateGoalRequest request);
    Task<Response<Goal?>> DeleteAsync(DeleteGoalRequest request);

    // Aportes sempre passam pela meta: é a meta que diz quem é o dono
    Task<Response<GoalContribution?>> CreateContributionAsync(CreateGoalContributionRequest request);
    Task<Response<GoalContribution?>> DeleteContributionAsync(DeleteGoalContributionRequest request);
}
