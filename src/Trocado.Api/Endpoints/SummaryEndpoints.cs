using System.Security.Claims;
using Trocado.Api.Auth;
using Trocado.Api.Common;
using Trocado.Core.Handlers;
using Trocado.Core.Requests.Summary;
using Trocado.Core.Responses;
using Trocado.Core.Responses.Summary;

namespace Trocado.Api.Endpoints;

public static class SummaryEndpoints
{
    public static void MapSummaryEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("v1/summary")
            .WithTags("Summary")
            .RequireAuthorization(); // sem token válido → 401

        group.MapGet("/", GetMonthlyAsync)
            .WithName("Summary: Monthly")
            .WithSummary("Resumo do mês: receitas, despesas, saldo e gasto vs limite por categoria.")
            .WithDescription("Ano e mês obrigatórios (?year=2026&month=11). Retorna 400 se faltarem ou forem inválidos.")
            .Produces<Response<MonthlySummary>>(StatusCodes.Status200OK)
            .Produces<Response<MonthlySummary>>(StatusCodes.Status400BadRequest);
    }

    // Mesmo padrão do GET de lançamentos: só ano e mês vêm da URL (nunca o UserId),
    // o request é montado aqui e validado na mão.
    // int SEM valor padrão = obrigatório na URL: faltou, o ASP.NET recusa → 400 (GlobalExceptionHandler)
    private static async Task<IResult> GetMonthlyAsync(ISummaryHandler handler, ClaimsPrincipal user,
        int year, int month)
    {
        var request = new GetMonthlySummaryRequest { Year = year, Month = month, UserId = user.GetUserId() };

        if (!RequestValidation.TryValidate(request, out var errors))
            return TypedResults.ValidationProblem(errors);

        var result = await handler.GetMonthlyAsync(request);

        return TypedResults.Json(result, statusCode: result.StatusCode);
    }
}
