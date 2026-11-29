using Trocado.Core.Requests.Summary;
using Trocado.Core.Responses;
using Trocado.Core.Responses.Summary;

namespace Trocado.Core.Handlers;

public interface ISummaryHandler
{
    Task<Response<MonthlySummary>> GetMonthlyAsync(GetMonthlySummaryRequest request);

    // Um item por mês, do mais antigo ao mais recente, inclusive meses sem lançamento (zerados)
    Task<Response<List<MonthTotals>>> GetHistoryAsync(GetMonthlyHistoryRequest request);
}
