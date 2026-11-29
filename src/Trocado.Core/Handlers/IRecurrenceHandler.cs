using Trocado.Core.Models;
using Trocado.Core.Requests.Recurrences;
using Trocado.Core.Responses;
using Trocado.Core.Responses.Recurrences;

namespace Trocado.Core.Handlers;

public interface IRecurrenceHandler
{
    Task<Response<Recurrence?>> CreateAsync(CreateRecurrenceRequest request);
    Task<Response<List<Recurrence>>> GetAllAsync(GetAllRecurrencesRequest request);
    Task<Response<Recurrence?>> UpdateAsync(UpdateRecurrenceRequest request);

    // Os lançamentos que ela já gerou FICAM (são histórico); só perdem a ligação com ela
    Task<Response<Recurrence?>> DeleteAsync(DeleteRecurrenceRequest request);

    // O checklist: as recorrências ativas no mês, com vencimento e situação (lançada ou não)
    Task<Response<List<RecurrenceOccurrence>>> GetByMonthAsync(GetRecurrencesByMonthRequest request);

    // Cria o lançamento do mês. 409 se esta conta já foi lançada neste mês.
    Task<Response<Transaction?>> PayAsync(PayRecurrenceRequest request);
}
