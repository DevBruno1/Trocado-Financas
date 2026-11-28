using Trocado.Core.Responses;

namespace Trocado.Web.Handlers;

// Sem interface no Core: o relatório não é um "Response<T>" comum (é um arquivo),
// e só o Blazor precisa baixá-lo.
public class ReportClient(ApiClient api)
{
    public Task<Response<FileDownload?>> GetMonthlyAsync(int year, int month, string format)
        => api.GetFileAsync($"v1/reports/monthly?year={year}&month={month}&format={format}");
}
