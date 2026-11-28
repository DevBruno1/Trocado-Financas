using Microsoft.EntityFrameworkCore;
using Trocado.Api.Data;
using Trocado.Core.Handlers;
using Trocado.Core.Models;
using Trocado.Core.Requests.Transactions;
using Trocado.Core.Responses;

namespace Trocado.Api.Handlers;

public class TransactionHandler(AppDbContext context) : ITransactionHandler
{
    public async Task<Response<Transaction?>> CreateAsync(CreateTransactionRequest request)
    {
        // 1. A categoria precisa existir E ser do usuário (IDOR dentro do corpo do request)
        if (!await CategoryBelongsToUserAsync(request.CategoryId, request.UserId))
            return new Response<Transaction?>(null, StatusCodes.Status404NotFound, "Categoria não encontrada.");

        // 2. Monta o lançamento. Id NÃO é preenchido: quem gera é o banco (identity).
        var transaction = new Transaction
        {
            Amount = request.Amount,
            Date = request.Date!.Value, // seguro: o [Required] já barrou a data ausente
            Description = NormalizeDescription(request.Description),
            CategoryId = request.CategoryId,
            UserId = request.UserId,
        };

        // 3. Salva
        context.Transactions.Add(transaction);
        await context.SaveChangesAsync();

        return new Response<Transaction?>(transaction, StatusCodes.Status201Created, "Lançamento criado com sucesso.");
    }

    public async Task<Response<Transaction?>> GetByIdAsync(GetTransactionByIdRequest request)
    {
        var transaction = await context.Transactions
            .AsNoTracking()             // só leitura: o EF não precisa vigiar mudanças
            .Include(x => x.Category)   // a tela precisa do nome e do tipo da categoria
            .FirstOrDefaultAsync(x => x.Id == request.Id && x.UserId == request.UserId);

        return transaction is null
            ? new Response<Transaction?>(null, StatusCodes.Status404NotFound, TransactionNotFound)
            : new Response<Transaction?>(transaction);
    }

    public async Task<PagedResponse<List<Transaction>>> GetByPeriodAsync(GetTransactionsByPeriodRequest request)
    {
        // 1. Completa as datas que faltarem (plano B: o Blazor deve sempre mandar as duas)
        var (startDate, endDate) = ResolvePeriod(request.StartDate, request.EndDate);

        // 2. A "receita" da consulta. Nada vai ao banco ainda.
        //    O mesmo filtro serve para a contagem E para a página.
        var query = context.Transactions
            .AsNoTracking()
            .Where(x => x.UserId == request.UserId
                        && x.Date >= startDate
                        && x.Date <= endDate); // <= inclui o último dia inteiro (DateOnly não tem hora)

        // 3. 1ª ida ao banco: quantos lançamentos existem no período (para "Página 2 de 5")
        var totalCount = await query.CountAsync();

        // 4. 2ª ida ao banco: só os itens da página pedida
        var transactions = await query
            .Include(x => x.Category)
            .OrderByDescending(x => x.Date)
            .ThenByDescending(x => x.Id) // desempate: ordem estável entre páginas
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync();

        return new PagedResponse<List<Transaction>>(transactions, totalCount, request.PageNumber, request.PageSize);
    }

    public async Task<Response<Transaction?>> UpdateAsync(UpdateTransactionRequest request)
    {
        // 1. Carrega COM rastreamento: o EF vai perceber sozinho o que mudou
        var transaction = await context.Transactions
            .FirstOrDefaultAsync(x => x.Id == request.Id && x.UserId == request.UserId);

        if (transaction is null)
            return new Response<Transaction?>(null, StatusCodes.Status404NotFound, TransactionNotFound);

        // 2. Trocou de categoria? A NOVA também precisa ser do usuário
        if (transaction.CategoryId != request.CategoryId
            && !await CategoryBelongsToUserAsync(request.CategoryId, request.UserId))
            return new Response<Transaction?>(null, StatusCodes.Status404NotFound, "Categoria não encontrada.");

        // 3. Atribui; sem context.Update(): o change tracking já sabe o que mudou
        transaction.Amount = request.Amount;
        transaction.Date = request.Date!.Value;
        transaction.Description = NormalizeDescription(request.Description);
        transaction.CategoryId = request.CategoryId;

        await context.SaveChangesAsync();

        return new Response<Transaction?>(transaction, StatusCodes.Status200OK, "Lançamento atualizado com sucesso.");
    }

    public async Task<Response<Transaction?>> DeleteAsync(DeleteTransactionRequest request)
    {
        var transaction = await context.Transactions
            .FirstOrDefaultAsync(x => x.Id == request.Id && x.UserId == request.UserId);

        if (transaction is null)
            return new Response<Transaction?>(null, StatusCodes.Status404NotFound, TransactionNotFound);

        context.Transactions.Remove(transaction);
        await context.SaveChangesAsync();

        return new Response<Transaction?>(transaction, StatusCodes.Status200OK, "Lançamento excluído com sucesso.");
    }

    // ---------- Auxiliares ----------

    private const string TransactionNotFound = "Lançamento não encontrado.";

    // "Não existe" e "é de outra pessoa" dão o mesmo false: quem chuta Ids não descobre nada
    private Task<bool> CategoryBelongsToUserAsync(long categoryId, Guid userId)
        => context.Categories.AnyAsync(x => x.Id == categoryId && x.UserId == userId);

    // "   " e "" viram null: uma ausência só, em vez de três jeitos de "sem descrição"
    private static string? NormalizeDescription(string? description)
        => string.IsNullOrWhiteSpace(description) ? null : description.Trim();

    // Data que faltar é completada com o mês da OUTRA data; sem nenhuma, usa o mês atual.
    // TODO (Identity/Blazor): "hoje" aqui é o do servidor (UTC). O Blazor deve sempre mandar as datas.
    private static (DateOnly Start, DateOnly End) ResolvePeriod(DateOnly? start, DateOnly? end)
    {
        var reference = start ?? end ?? DateOnly.FromDateTime(DateTime.Today);

        var resolvedStart = start ?? FirstDayOfMonth(reference);
        var resolvedEnd = end ?? FirstDayOfMonth(resolvedStart).AddMonths(1).AddDays(-1);

        return (resolvedStart, resolvedEnd);
    }

    private static DateOnly FirstDayOfMonth(DateOnly date) => new(date.Year, date.Month, 1);
}
