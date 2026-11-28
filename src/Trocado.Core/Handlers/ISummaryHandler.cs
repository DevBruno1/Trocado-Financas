using Trocado.Core.Requests.Summary;
using Trocado.Core.Responses;
using Trocado.Core.Responses.Summary;

namespace Trocado.Core.Handlers;

public interface ISummaryHandler
{
    Task<Response<MonthlySummary>> GetMonthlyAsync(GetMonthlySummaryRequest request);
}
