using Trocado.Api.Common;
using Trocado.Core.Handlers;
using Trocado.Core.Models;
using Trocado.Core.Requests.Goals;
using Trocado.Core.Responses;

namespace Trocado.Api.Endpoints;

public static class GoalEndpoints
{
    public static void MapGoalEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("v1/goals")
            .WithTags("Goals");

        // ---------- Meta ----------

        group.MapPost("/", CreateAsync)
            .WithName("Goals: Create")
            .WithSummary("Cria uma nova meta.")
            .Produces<Response<Goal?>>(StatusCodes.Status201Created)
            .Produces<Response<Goal?>>(StatusCodes.Status400BadRequest);

        group.MapGet("/{id:long}", GetByIdAsync)
            .WithName("Goals: GetById")
            .WithSummary("Retorna uma meta com o saldo e o extrato de aportes (mais recente primeiro).")
            .WithDescription("Retorna 404 se a meta não existir ou for de outro usuário.")
            .Produces<Response<Goal?>>(StatusCodes.Status200OK)
            .Produces<Response<Goal?>>(StatusCodes.Status404NotFound);

        group.MapGet("/", GetAllAsync)
            .WithName("Goals: GetAll")
            .WithSummary("Retorna todas as metas do usuário, com o saldo de cada uma.")
            .WithDescription("Ordem: prazo mais próximo primeiro, metas sem prazo no fim, nome como desempate.")
            .Produces<Response<List<Goal>>>(StatusCodes.Status200OK);

        group.MapPut("/{id:long}", UpdateAsync)
            .WithName("Goals: Update")
            .WithSummary("Atualiza nome, valor-alvo e prazo de uma meta.")
            .WithDescription("Retorna 404 se a meta não existir ou for de outro usuário.")
            .Produces<Response<Goal?>>(StatusCodes.Status200OK)
            .Produces<Response<Goal?>>(StatusCodes.Status400BadRequest)
            .Produces<Response<Goal?>>(StatusCodes.Status404NotFound);

        group.MapDelete("/{id:long}", DeleteAsync)
            .WithName("Goals: Delete")
            .WithSummary("Remove uma meta e todos os seus aportes.")
            .WithDescription("Os aportes são apagados junto (cascade). Retorna 404 se a meta não existir ou for de outro usuário.")
            .Produces<Response<Goal?>>(StatusCodes.Status200OK)
            .Produces<Response<Goal?>>(StatusCodes.Status404NotFound);

        // ---------- Aportes: rota aninhada, porque o aporte pertence a uma meta ----------

        group.MapPost("/{goalId:long}/contributions", CreateContributionAsync)
            .WithName("Goals: CreateContribution")
            .WithSummary("Registra um depósito ou uma retirada na meta.")
            .WithDescription("Retorna 404 se a meta não existir ou for de outro usuário e 409 se a retirada for maior que o saldo.")
            .Produces<Response<GoalContribution?>>(StatusCodes.Status201Created)
            .Produces<Response<GoalContribution?>>(StatusCodes.Status400BadRequest)
            .Produces<Response<GoalContribution?>>(StatusCodes.Status404NotFound)
            .Produces<Response<GoalContribution?>>(StatusCodes.Status409Conflict);

        group.MapDelete("/{goalId:long}/contributions/{id:long}", DeleteContributionAsync)
            .WithName("Goals: DeleteContribution")
            .WithSummary("Remove um aporte da meta.")
            .WithDescription("Retorna 404 se a meta ou o aporte não existirem e 409 se excluir o depósito deixaria o saldo negativo.")
            .Produces<Response<GoalContribution?>>(StatusCodes.Status200OK)
            .Produces<Response<GoalContribution?>>(StatusCodes.Status404NotFound)
            .Produces<Response<GoalContribution?>>(StatusCodes.Status409Conflict);
    }

    // Mesmas regras dos outros endpoints: o dono vem do servidor e o status é o que o handler decidiu.

    private static async Task<IResult> CreateAsync(IGoalHandler handler, CreateGoalRequest request)
    {
        request.UserId = TemporaryUser.Id;

        var result = await handler.CreateAsync(request);

        return result.StatusCode == StatusCodes.Status201Created
            ? TypedResults.Created($"/v1/goals/{result.Data!.Id}", result)
            : TypedResults.Json(result, statusCode: result.StatusCode);
    }

    private static async Task<IResult> GetByIdAsync(IGoalHandler handler, long id)
    {
        var result = await handler.GetByIdAsync(new GetGoalByIdRequest { Id = id, UserId = TemporaryUser.Id });

        return TypedResults.Json(result, statusCode: result.StatusCode);
    }

    private static async Task<IResult> GetAllAsync(IGoalHandler handler)
    {
        var result = await handler.GetAllAsync(new GetAllGoalsRequest { UserId = TemporaryUser.Id });

        return TypedResults.Json(result, statusCode: result.StatusCode);
    }

    private static async Task<IResult> UpdateAsync(IGoalHandler handler, long id, UpdateGoalRequest request)
    {
        request.Id = id; // a rota manda
        request.UserId = TemporaryUser.Id;

        var result = await handler.UpdateAsync(request);

        return TypedResults.Json(result, statusCode: result.StatusCode);
    }

    private static async Task<IResult> DeleteAsync(IGoalHandler handler, long id)
    {
        var result = await handler.DeleteAsync(new DeleteGoalRequest { Id = id, UserId = TemporaryUser.Id });

        return TypedResults.Json(result, statusCode: result.StatusCode);
    }

    private static async Task<IResult> CreateContributionAsync(IGoalHandler handler, long goalId,
        CreateGoalContributionRequest request)
    {
        request.GoalId = goalId; // a meta vem da rota, nunca do corpo
        request.UserId = TemporaryUser.Id;

        var result = await handler.CreateContributionAsync(request);

        // Aporte não tem GET próprio: o Location aponta para a meta, onde o extrato aparece
        return result.StatusCode == StatusCodes.Status201Created
            ? TypedResults.Created($"/v1/goals/{goalId}", result)
            : TypedResults.Json(result, statusCode: result.StatusCode);
    }

    private static async Task<IResult> DeleteContributionAsync(IGoalHandler handler, long goalId, long id)
    {
        var result = await handler.DeleteContributionAsync(new DeleteGoalContributionRequest
        {
            GoalId = goalId, Id = id, UserId = TemporaryUser.Id,
        });

        return TypedResults.Json(result, statusCode: result.StatusCode);
    }
}
