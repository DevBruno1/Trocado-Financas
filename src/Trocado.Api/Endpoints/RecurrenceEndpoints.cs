using System.Security.Claims;
using Trocado.Api.Auth;
using Trocado.Core.Handlers;
using Trocado.Core.Models;
using Trocado.Core.Requests.Recurrences;
using Trocado.Core.Responses;
using Trocado.Core.Responses.Recurrences;

namespace Trocado.Api.Endpoints;

public static class RecurrenceEndpoints
{
    public static void MapRecurrenceEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("v1/recurrences")
            .WithTags("Recurrences")
            .RequireAuthorization(); // sem token válido → 401

        group.MapPost("/", CreateAsync)
            .WithName("Recurrences: Create")
            .WithSummary("Cria uma conta (ou receita) recorrente.")
            .WithDescription("Retorna 404 se a categoria não for do usuário e 400 se o mês final vier antes do início.")
            .Produces<Response<Recurrence?>>(StatusCodes.Status201Created)
            .Produces<Response<Recurrence?>>(StatusCodes.Status400BadRequest)
            .Produces<Response<Recurrence?>>(StatusCodes.Status404NotFound);

        group.MapGet("/", GetAllAsync)
            .WithName("Recurrences: GetAll")
            .WithSummary("Retorna todas as contas recorrentes do usuário, pelo dia de vencimento.")
            .Produces<Response<List<Recurrence>>>(StatusCodes.Status200OK);

        group.MapPut("/{id:long}", UpdateAsync)
            .WithName("Recurrences: Update")
            .WithSummary("Atualiza uma conta recorrente.")
            .WithDescription("Vale para os meses ainda não lançados; os lançamentos já feitos não mudam.")
            .Produces<Response<Recurrence?>>(StatusCodes.Status200OK)
            .Produces<Response<Recurrence?>>(StatusCodes.Status400BadRequest)
            .Produces<Response<Recurrence?>>(StatusCodes.Status404NotFound);

        group.MapDelete("/{id:long}", DeleteAsync)
            .WithName("Recurrences: Delete")
            .WithSummary("Exclui uma conta recorrente.")
            .WithDescription("Os lançamentos que ela já gerou continuam existindo.")
            .Produces<Response<Recurrence?>>(StatusCodes.Status200OK)
            .Produces<Response<Recurrence?>>(StatusCodes.Status404NotFound);

        group.MapGet("/month", GetByMonthAsync)
            .WithName("Recurrences: GetByMonth")
            .WithSummary("O checklist do mês: cada conta ativa com o vencimento e se já foi lançada.")
            .WithDescription("Ano e mês obrigatórios (?year=2026&month=11). Dia 31 em mês curto vence no último dia.")
            .Produces<Response<List<RecurrenceOccurrence>>>(StatusCodes.Status200OK)
            .ProducesValidationProblem();

        group.MapPost("/{id:long}/pay", PayAsync)
            .WithName("Recurrences: Pay")
            .WithSummary("Lança a conta no mês: cria um lançamento ligado a ela.")
            .WithDescription("Retorna 404 se a conta não for do usuário, 400 se ela não valer para o mês e 409 se já foi lançada nele.")
            .Produces<Response<Transaction?>>(StatusCodes.Status201Created)
            .Produces<Response<Transaction?>>(StatusCodes.Status400BadRequest)
            .Produces<Response<Transaction?>>(StatusCodes.Status404NotFound)
            .Produces<Response<Transaction?>>(StatusCodes.Status409Conflict);
    }

    // Mesmas regras dos outros endpoints: o dono vem do token e o status é o que o handler decidiu

    private static async Task<IResult> CreateAsync(IRecurrenceHandler handler, ClaimsPrincipal user, CreateRecurrenceRequest request)
    {
        request.UserId = user.GetUserId();
        var result = await handler.CreateAsync(request);

        return result.StatusCode == StatusCodes.Status201Created
            ? TypedResults.Created($"/v1/recurrences/{result.Data!.Id}", result)
            : TypedResults.Json(result, statusCode: result.StatusCode);
    }

    private static async Task<IResult> GetAllAsync(IRecurrenceHandler handler, ClaimsPrincipal user)
    {
        var result = await handler.GetAllAsync(new GetAllRecurrencesRequest { UserId = user.GetUserId() });
        return TypedResults.Json(result, statusCode: result.StatusCode);
    }

    private static async Task<IResult> UpdateAsync(IRecurrenceHandler handler, ClaimsPrincipal user, long id,
        UpdateRecurrenceRequest request)
    {
        request.Id = id; // a rota manda
        request.UserId = user.GetUserId();
        var result = await handler.UpdateAsync(request);
        return TypedResults.Json(result, statusCode: result.StatusCode);
    }

    private static async Task<IResult> DeleteAsync(IRecurrenceHandler handler, ClaimsPrincipal user, long id)
    {
        var result = await handler.DeleteAsync(new DeleteRecurrenceRequest { Id = id, UserId = user.GetUserId() });
        return TypedResults.Json(result, statusCode: result.StatusCode);
    }

    // Montado aqui (ano e mês vêm da URL): o AddValidation não o enxerga, então valida na mão
    private static async Task<IResult> GetByMonthAsync(IRecurrenceHandler handler, ClaimsPrincipal user, int year, int month)
    {
        var request = new GetRecurrencesByMonthRequest { Year = year, Month = month, UserId = user.GetUserId() };

        if (!Common.RequestValidation.TryValidate(request, out var errors))
            return TypedResults.ValidationProblem(errors);

        var result = await handler.GetByMonthAsync(request);
        return TypedResults.Json(result, statusCode: result.StatusCode);
    }

    private static async Task<IResult> PayAsync(IRecurrenceHandler handler, ClaimsPrincipal user, long id,
        PayRecurrenceRequest request)
    {
        request.RecurrenceId = id; // a conta vem da rota, nunca do corpo
        request.UserId = user.GetUserId();
        var result = await handler.PayAsync(request);

        // O Location aponta para o lançamento criado, que tem GET próprio
        return result.StatusCode == StatusCodes.Status201Created
            ? TypedResults.Created($"/v1/transactions/{result.Data!.Id}", result)
            : TypedResults.Json(result, statusCode: result.StatusCode);
    }
}
