using Microsoft.EntityFrameworkCore;
using Trocado.Api.Data;
using Trocado.Core.Handlers;
using Trocado.Core.Requests.Summary;

namespace Trocado.Api.Reports;

// Junta o resumo do mês (o MESMO do painel, via ISummaryHandler) com a lista completa
// de lançamentos. Sem paginação: o relatório é o mês inteiro.
public class MonthlyReportBuilder(AppDbContext context, ISummaryHandler summaryHandler, TimeProvider timeProvider)
{
    public async Task<MonthlyReport> BuildAsync(Guid userId, int year, int month)
    {
        // Reaproveita o resumo: o relatório nunca mostra números diferentes dos do painel
        var summary = (await summaryHandler.GetMonthlyAsync(
            new GetMonthlySummaryRequest { Year = year, Month = month, UserId = userId })).Data!;

        var firstDay = new DateOnly(year, month, 1);
        var lastDay = firstDay.AddMonths(1).AddDays(-1);

        // Ordem cronológica (no app é do mais recente; num relatório se lê do começo do mês)
        var lines = await context.Transactions
            .AsNoTracking()
            .Where(x => x.UserId == userId && x.Date >= firstDay && x.Date <= lastDay)
            .OrderBy(x => x.Date).ThenBy(x => x.Id)
            .Select(x => new ReportLine(x.Date, x.Description, x.Category.Name, x.Category.Type, x.Amount))
            .ToListAsync();

        var email = await context.Users.Where(u => u.Id == userId).Select(u => u.Email).SingleOrDefaultAsync();

        return new MonthlyReport(year, month, email ?? string.Empty, summary, lines, timeProvider.GetUtcNow());
    }
}
