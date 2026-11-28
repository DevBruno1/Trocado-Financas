using System.Globalization;
using Trocado.Core.Handlers;
using Trocado.Core.Models;
using Trocado.Core.Requests.Transactions;
using Trocado.Core.Responses;

namespace Trocado.Web.Handlers;

public class TransactionHandler(ApiClient api) : ITransactionHandler
{
    private const string Url = "v1/transactions";

    public Task<Response<Transaction?>> CreateAsync(CreateTransactionRequest request)
        => api.PostAsync<Transaction?>(Url, request);

    public Task<Response<Transaction?>> GetByIdAsync(GetTransactionByIdRequest request)
        => api.GetAsync<Transaction?>($"{Url}/{request.Id}");

    // O Blazor SEMPRE manda as datas (ele sabe a data local do usuário; a Api, em UTC, erraria
    // o mês nas últimas horas do último dia). Formato yyyy-MM-dd, o que a Api lê.
    public Task<PagedResponse<List<Transaction>>> GetByPeriodAsync(GetTransactionsByPeriodRequest request)
    {
        var query = new List<string>
        {
            $"pageNumber={request.PageNumber}",
            $"pageSize={request.PageSize}",
        };
        if (request.StartDate is { } start) query.Add($"startDate={Iso(start)}");
        if (request.EndDate is { } end) query.Add($"endDate={Iso(end)}");

        return api.GetPagedAsync<List<Transaction>>($"{Url}?{string.Join('&', query)}");
    }

    public Task<Response<Transaction?>> UpdateAsync(UpdateTransactionRequest request)
        => api.PutAsync<Transaction?>($"{Url}/{request.Id}", request);

    public Task<Response<Transaction?>> DeleteAsync(DeleteTransactionRequest request)
        => api.DeleteAsync<Transaction?>($"{Url}/{request.Id}");

    // InvariantCulture: com a cultura pt-BR, "yyyy-MM-dd" continua igual, mas é o tipo de detalhe
    // que não se deixa ao acaso numa URL
    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
