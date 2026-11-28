using System.Security.Claims;
using Trocado.Api.Auth;
using Trocado.Api.Common;
using Trocado.Core;
using Trocado.Core.Handlers;
using Trocado.Core.Models;
using Trocado.Core.Requests.Transactions;
using Trocado.Core.Responses;

namespace Trocado.Api.Endpoints;

public static class TransactionEndpoints
{
    public static void MapTransactionEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("v1/transactions")
            .WithTags("Transactions")
            .RequireAuthorization(); // sem token válido → 401

        group.MapPost("/", CreateAsync)
            .WithName("Transactions: Create")
            .WithSummary("Cria um novo lançamento.")
            .WithDescription("Retorna 404 se a categoria não existir ou for de outro usuário.")
            .Produces<Response<Transaction?>>(StatusCodes.Status201Created)
            .Produces<Response<Transaction?>>(StatusCodes.Status400BadRequest)
            .Produces<Response<Transaction?>>(StatusCodes.Status404NotFound);

        group.MapGet("/{id:long}", GetByIdAsync)
            .WithName("Transactions: GetById")
            .WithSummary("Retorna um lançamento pelo Id, com a categoria.")
            .WithDescription("Retorna 404 se o lançamento não existir ou for de outro usuário.")
            .Produces<Response<Transaction?>>(StatusCodes.Status200OK)
            .Produces<Response<Transaction?>>(StatusCodes.Status404NotFound);

        group.MapGet("/", GetByPeriodAsync)
            .WithName("Transactions: GetByPeriod")
            .WithSummary("Lista os lançamentos de um período, paginados, do mais recente para o mais antigo.")
            .WithDescription(
                "Datas no formato yyyy-MM-dd (startDate, endDate). Sem datas, usa o mês atual; " +
                "com só uma, completa com o mês dela. Retorna 400 se o fim for antes do início ou a página for inválida.")
            .Produces<PagedResponse<List<Transaction>>>(StatusCodes.Status200OK)
            .Produces<PagedResponse<List<Transaction>>>(StatusCodes.Status400BadRequest);

        group.MapPut("/{id:long}", UpdateAsync)
            .WithName("Transactions: Update")
            .WithSummary("Atualiza valor, data, descrição e categoria de um lançamento.")
            .WithDescription("Retorna 404 se o lançamento não existir, ou se a nova categoria não existir ou for de outro usuário.")
            .Produces<Response<Transaction?>>(StatusCodes.Status200OK)
            .Produces<Response<Transaction?>>(StatusCodes.Status400BadRequest)
            .Produces<Response<Transaction?>>(StatusCodes.Status404NotFound);

        group.MapDelete("/{id:long}", DeleteAsync)
            .WithName("Transactions: Delete")
            .WithSummary("Remove um lançamento.")
            .WithDescription("Retorna 404 se o lançamento não existir ou for de outro usuário.")
            .Produces<Response<Transaction?>>(StatusCodes.Status200OK)
            .Produces<Response<Transaction?>>(StatusCodes.Status404NotFound);
    }

    // Mesmas regras do CategoryEndpoints: o dono vem do token e o status é o que o handler decidiu.

    private static async Task<IResult> CreateAsync(ITransactionHandler handler, ClaimsPrincipal user, CreateTransactionRequest request)
    {
        request.UserId = user.GetUserId();

        var result = await handler.CreateAsync(request);

        return result.StatusCode == StatusCodes.Status201Created
            ? TypedResults.Created($"/v1/transactions/{result.Data!.Id}", result)
            : TypedResults.Json(result, statusCode: result.StatusCode);
    }

    private static async Task<IResult> GetByIdAsync(ITransactionHandler handler, ClaimsPrincipal user, long id)
    {
        var request = new GetTransactionByIdRequest { Id = id, UserId = user.GetUserId() };

        var result = await handler.GetByIdAsync(request);

        return TypedResults.Json(result, statusCode: result.StatusCode);
    }

    // GET sem corpo: os dados vêm da query string (?startDate=2026-11-01&endDate=...&pageNumber=2).
    // Só estes 4 parâmetros são lidos da URL. NÃO usamos [AsParameters] no request inteiro porque
    // ele leria TODA propriedade pública, inclusive o UserId: "?userId=<de outra pessoa>".
    private static async Task<IResult> GetByPeriodAsync(ITransactionHandler handler, ClaimsPrincipal user,
        DateOnly? startDate, DateOnly? endDate,
        int pageNumber = Configuration.DefaultPageNumber,
        int pageSize = Configuration.DefaultPageSize)
    {
        var request = new GetTransactionsByPeriodRequest
        {
            StartDate = startDate,
            EndDate = endDate,
            PageNumber = pageNumber,
            PageSize = pageSize,
            UserId = user.GetUserId(),
        };

        // Montamos o request aqui, então o AddValidation não o enxerga: validamos na mão
        // (mesmas regras: [Range] da página e o "fim antes do início" do IValidatableObject)
        if (!RequestValidation.TryValidate(request, out var errors))
            return TypedResults.ValidationProblem(errors);

        var result = await handler.GetByPeriodAsync(request);

        return TypedResults.Json(result, statusCode: result.StatusCode);
    }

    private static async Task<IResult> UpdateAsync(ITransactionHandler handler, ClaimsPrincipal user, long id, UpdateTransactionRequest request)
    {
        request.Id = id; // a rota manda: um "id" diferente no corpo é ignorado
        request.UserId = user.GetUserId();

        var result = await handler.UpdateAsync(request);

        return TypedResults.Json(result, statusCode: result.StatusCode);
    }

    private static async Task<IResult> DeleteAsync(ITransactionHandler handler, ClaimsPrincipal user, long id)
    {
        var request = new DeleteTransactionRequest { Id = id, UserId = user.GetUserId() };

        var result = await handler.DeleteAsync(request);

        return TypedResults.Json(result, statusCode: result.StatusCode);
    }
}
