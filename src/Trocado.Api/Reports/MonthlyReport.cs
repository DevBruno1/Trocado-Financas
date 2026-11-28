using Trocado.Core.Enums;
using Trocado.Core.Responses.Summary;

namespace Trocado.Api.Reports;

// Os dados do relatório, já prontos. Os dois "desenhistas" (PDF e CSV) só formatam isto:
// a regra de quais números entram fica num lugar só.
public record MonthlyReport(
    int Year,
    int Month,
    string UserEmail,
    MonthlySummary Summary,
    IReadOnlyList<ReportLine> Transactions,
    DateTimeOffset GeneratedAt);

public record ReportLine(DateOnly Date, string? Description, string Category, ETransactionType Type, decimal Amount);
