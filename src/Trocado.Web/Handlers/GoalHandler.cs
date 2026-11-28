using Trocado.Core.Handlers;
using Trocado.Core.Models;
using Trocado.Core.Requests.Goals;
using Trocado.Core.Responses;

namespace Trocado.Web.Handlers;

public class GoalHandler(ApiClient api) : IGoalHandler
{
    private const string Url = "v1/goals";

    public Task<Response<Goal?>> CreateAsync(CreateGoalRequest request)
        => api.PostAsync<Goal?>(Url, request);

    public Task<Response<Goal?>> GetByIdAsync(GetGoalByIdRequest request)
        => api.GetAsync<Goal?>($"{Url}/{request.Id}");

    public Task<Response<List<Goal>>> GetAllAsync(GetAllGoalsRequest request)
        => api.GetAsync<List<Goal>>(Url);

    public Task<Response<Goal?>> UpdateAsync(UpdateGoalRequest request)
        => api.PutAsync<Goal?>($"{Url}/{request.Id}", request);

    public Task<Response<Goal?>> DeleteAsync(DeleteGoalRequest request)
        => api.DeleteAsync<Goal?>($"{Url}/{request.Id}");

    // Rota aninhada: o aporte pertence à meta, e é o goalId DA ROTA que a Api respeita
    public Task<Response<GoalContribution?>> CreateContributionAsync(CreateGoalContributionRequest request)
        => api.PostAsync<GoalContribution?>($"{Url}/{request.GoalId}/contributions", request);

    public Task<Response<GoalContribution?>> DeleteContributionAsync(DeleteGoalContributionRequest request)
        => api.DeleteAsync<GoalContribution?>($"{Url}/{request.GoalId}/contributions/{request.Id}");
}
