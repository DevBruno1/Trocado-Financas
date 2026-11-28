using System.Security.Claims;
using Trocado.Api.Auth;
using Trocado.Api.Common;
using Trocado.Api.Reports;
using Trocado.Core.Requests.Summary;

namespace Trocado.Api.Endpoints;

public static class ReportEndpoints
{
    public static void MapReportEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("v1/reports")
            .WithTags("Reports")
            .RequireAuthorization();

        group.MapGet("/monthly", GetMonthlyAsync)
            .WithName("Reports: Monthly")
            .WithSummary("Baixa o relatório do mês em PDF ou CSV.")
            .WithDescription("?year=2026&month=11&format=pdf (ou csv). Retorna 400 se faltar algo ou o formato for outro.")
            .Produces(StatusCodes.Status200OK, contentType: "application/pdf")
            .Produces(StatusCodes.Status200OK, contentType: "text/csv")
            .ProducesValidationProblem();
    }

    // Diferente dos outros endpoints, este NÃO devolve o envelope Response<T>: devolve o ARQUIVO.
    // Os erros (400) continuam no formato de sempre, para o Blazor mostrar a mensagem.
    private static async Task<IResult> GetMonthlyAsync(MonthlyReportBuilder builder, ClaimsPrincipal user,
        int year, int month, string format)
    {
        // Mesmas regras de ano/mês do resumo, reaproveitando o request (e a validação) dele
        var request = new GetMonthlySummaryRequest { Year = year, Month = month };
        if (!RequestValidation.TryValidate(request, out var errors))
            return TypedResults.ValidationProblem(errors);

        format = format.ToLowerInvariant();
        if (format is not ("pdf" or "csv"))
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["format"] = ["Escolha o formato pdf ou csv."],
            });

        var report = await builder.BuildAsync(user.GetUserId(), year, month);
        var fileName = $"trocado-{year:D4}-{month:D2}.{format}";

        return format == "pdf"
            ? TypedResults.File(PdfReportWriter.Write(report), "application/pdf", fileName)
            : TypedResults.File(CsvReportWriter.Write(report), "text/csv; charset=utf-8", fileName);
    }
}
