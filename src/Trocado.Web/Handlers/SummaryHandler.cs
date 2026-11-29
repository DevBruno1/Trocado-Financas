using Trocado.Core.Handlers;
using Trocado.Core.Requests.Summary;
using Trocado.Core.Responses;
using Trocado.Core.Responses.Summary;

namespace Trocado.Web.Handlers;

public class SummaryHandler(ApiClient api) : ISummaryHandler
{
    // Ano e mês vêm do Blazor (data local do usuário), nunca do relógio UTC da Api
    public Task<Response<MonthlySummary>> GetMonthlyAsync(GetMonthlySummaryRequest request)
        => api.GetAsync<MonthlySummary>($"v1/summary?year={request.Year}&month={request.Month}");

    public Task<Response<List<MonthTotals>>> GetHistoryAsync(GetMonthlyHistoryRequest request)
        => api.GetAsync<List<MonthTotals>>(
            $"v1/summary/history?year={request.Year}&month={request.Month}&months={request.Months}");
}
