using Trocado.Core.Handlers;
using Trocado.Core.Models;
using Trocado.Core.Requests.Recurrences;
using Trocado.Core.Responses;
using Trocado.Core.Responses.Recurrences;

namespace Trocado.Web.Handlers;

public class RecurrenceHandler(ApiClient api) : IRecurrenceHandler
{
    public Task<Response<Recurrence?>> CreateAsync(CreateRecurrenceRequest request)
        => api.PostAsync<Recurrence?>("v1/recurrences", request);

    public Task<Response<List<Recurrence>>> GetAllAsync(GetAllRecurrencesRequest request)
        => api.GetAsync<List<Recurrence>>("v1/recurrences");

    public Task<Response<Recurrence?>> UpdateAsync(UpdateRecurrenceRequest request)
        => api.PutAsync<Recurrence?>($"v1/recurrences/{request.Id}", request);

    public Task<Response<Recurrence?>> DeleteAsync(DeleteRecurrenceRequest request)
        => api.DeleteAsync<Recurrence?>($"v1/recurrences/{request.Id}");

    // Ano e mês da tela (data local do usuário)
    public Task<Response<List<RecurrenceOccurrence>>> GetByMonthAsync(GetRecurrencesByMonthRequest request)
        => api.GetAsync<List<RecurrenceOccurrence>>($"v1/recurrences/month?year={request.Year}&month={request.Month}");

    public Task<Response<Transaction?>> PayAsync(PayRecurrenceRequest request)
        => api.PostAsync<Transaction?>($"v1/recurrences/{request.RecurrenceId}/pay", request);
}
