using Microsoft.EntityFrameworkCore;
using Npgsql;
using Trocado.Api.Data;
using Trocado.Core.Handlers;
using Trocado.Core.Models;
using Trocado.Core.Requests.Recurrences;
using Trocado.Core.Responses;
using Trocado.Core.Responses.Recurrences;

namespace Trocado.Api.Handlers;

public class RecurrenceHandler(AppDbContext context) : IRecurrenceHandler
{
    private const string NotFound = "Conta recorrente não encontrada.";
    private const string CategoryNotFound = "Categoria não encontrada.";
    private const string EndBeforeStart = "O mês final precisa ser igual ou depois do mês de início.";

    public async Task<Response<Recurrence?>> CreateAsync(CreateRecurrenceRequest request)
    {
        if (await ValidateAsync(request) is { } error)
            return error;

        var recurrence = new Recurrence { UserId = request.UserId };
        Apply(recurrence, request);

        context.Recurrences.Add(recurrence);
        await context.SaveChangesAsync();

        await context.Entry(recurrence).Reference(x => x.Category).LoadAsync(); // a tela mostra o nome
        return new Response<Recurrence?>(recurrence, StatusCodes.Status201Created, "Conta recorrente criada.");
    }

    public async Task<Response<List<Recurrence>>> GetAllAsync(GetAllRecurrencesRequest request)
    {
        var recurrences = await context.Recurrences
            .AsNoTracking()
            .Include(x => x.Category)
            .Where(x => x.UserId == request.UserId)
            .OrderBy(x => x.DayOfMonth)
            .ThenBy(x => x.Description)
            .ToListAsync();

        return new Response<List<Recurrence>>(recurrences);
    }

    public async Task<Response<Recurrence?>> UpdateAsync(UpdateRecurrenceRequest request)
    {
        var recurrence = await context.Recurrences
            .FirstOrDefaultAsync(x => x.Id == request.Id && x.UserId == request.UserId);

        if (recurrence is null)
            return new Response<Recurrence?>(null, StatusCodes.Status404NotFound, NotFound);

        if (await ValidateAsync(request) is { } error)
            return error;

        // Os lançamentos já feitos não mudam: eles têm o valor e a data de quando foram lançados
        Apply(recurrence, request);
        await context.SaveChangesAsync();

        await context.Entry(recurrence).Reference(x => x.Category).LoadAsync();
        return new Response<Recurrence?>(recurrence, StatusCodes.Status200OK, "Conta recorrente atualizada.");
    }

    public async Task<Response<Recurrence?>> DeleteAsync(DeleteRecurrenceRequest request)
    {
        var recurrence = await context.Recurrences
            .FirstOrDefaultAsync(x => x.Id == request.Id && x.UserId == request.UserId);

        if (recurrence is null)
            return new Response<Recurrence?>(null, StatusCodes.Status404NotFound, NotFound);

        // Os lançamentos que ela gerou ficam (FK SetNull): o histórico do mês não pode mudar
        // porque a pessoa cancelou uma assinatura
        context.Recurrences.Remove(recurrence);
        await context.SaveChangesAsync();

        return new Response<Recurrence?>(recurrence, StatusCodes.Status200OK, "Conta recorrente excluída.");
    }

    public async Task<Response<List<RecurrenceOccurrence>>> GetByMonthAsync(GetRecurrencesByMonthRequest request)
    {
        var month = new DateOnly(request.Year, request.Month, 1);

        // 1. As recorrências ATIVAS no mês: começaram até ele e não terminaram antes dele
        var recurrences = await context.Recurrences
            .AsNoTracking()
            .Include(x => x.Category)
            .Where(x => x.UserId == request.UserId
                        && x.StartMonth <= month
                        && (x.EndMonth == null || x.EndMonth >= month))
            .ToListAsync();

        // 2. Os lançamentos que já saíram delas NESTE mês (uma consulta só, não uma por conta)
        var paid = await context.Transactions
            .AsNoTracking()
            .Where(x => x.UserId == request.UserId && x.RecurrenceMonth == month && x.RecurrenceId != null)
            .ToDictionaryAsync(x => x.RecurrenceId!.Value);

        var occurrences = recurrences
            .Select(r =>
            {
                var transaction = paid.GetValueOrDefault(r.Id);
                return new RecurrenceOccurrence
                {
                    RecurrenceId = r.Id,
                    Description = r.Description,
                    CategoryId = r.CategoryId,
                    CategoryName = r.Category.Name,
                    Type = r.Category.Type,
                    ExpectedAmount = r.Amount,
                    DueDate = DueDate(month, r.DayOfMonth),
                    TransactionId = transaction?.Id,
                    PaidAmount = transaction?.Amount,
                    PaidDate = transaction?.Date,
                };
            })
            .OrderBy(x => x.DueDate)
            .ThenBy(x => x.Description)
            .ToList();

        return new Response<List<RecurrenceOccurrence>>(occurrences);
    }

    public async Task<Response<Transaction?>> PayAsync(PayRecurrenceRequest request)
    {
        var month = new DateOnly(request.Year, request.Month, 1);

        var recurrence = await context.Recurrences
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == request.RecurrenceId && x.UserId == request.UserId);

        if (recurrence is null)
            return new Response<Transaction?>(null, StatusCodes.Status404NotFound, NotFound);

        if (month < recurrence.StartMonth || month > recurrence.EndMonth)
            return new Response<Transaction?>(null, StatusCodes.Status400BadRequest,
                "Esta conta recorrente não vale para este mês.");

        var transaction = new Transaction
        {
            Amount = request.Amount,
            Date = request.Date!.Value,
            Description = recurrence.Description,
            CategoryId = recurrence.CategoryId,
            UserId = request.UserId,
            RecurrenceId = recurrence.Id,
            RecurrenceMonth = month,
        };
        context.Transactions.Add(transaction);

        try
        {
            await context.SaveChangesAsync();
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // O índice único (recurrence_id, recurrence_month) barrou: já foi lançada neste mês.
            // Conferir ANTES com um AnyAsync não bastaria: dois cliques juntos passariam os dois.
            return new Response<Transaction?>(null, StatusCodes.Status409Conflict,
                "Esta conta já foi lançada neste mês.");
        }

        return new Response<Transaction?>(transaction, StatusCodes.Status201Created, "Lançamento criado.");
    }

    // ---------- Auxiliares ----------

    // 31 em fevereiro vence no último dia do mês, e não em 3 de março
    private static DateOnly DueDate(DateOnly month, int dayOfMonth)
        => new(month.Year, month.Month, Math.Min(dayOfMonth, DateTime.DaysInMonth(month.Year, month.Month)));

    private static DateOnly FirstDay(DateOnly date) => new(date.Year, date.Month, 1);

    private async Task<Response<Recurrence?>?> ValidateAsync(CreateRecurrenceRequest request)
    {
        // A categoria precisa existir E ser do usuário (IDOR dentro do corpo do request)
        if (!await context.Categories.AnyAsync(x => x.Id == request.CategoryId && x.UserId == request.UserId))
            return new Response<Recurrence?>(null, StatusCodes.Status404NotFound, CategoryNotFound);

        if (request.EndMonth is { } end && FirstDay(end) < FirstDay(request.StartMonth!.Value))
            return new Response<Recurrence?>(null, StatusCodes.Status400BadRequest, EndBeforeStart);

        return null;
    }

    private static void Apply(Recurrence recurrence, CreateRecurrenceRequest request)
    {
        recurrence.Description = request.Description.Trim();
        recurrence.Amount = request.Amount;
        recurrence.DayOfMonth = request.DayOfMonth;
        recurrence.CategoryId = request.CategoryId;
        recurrence.StartMonth = FirstDay(request.StartMonth!.Value);
        recurrence.EndMonth = request.EndMonth is { } end ? FirstDay(end) : null;
    }
}
