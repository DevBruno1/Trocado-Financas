using Microsoft.EntityFrameworkCore;
using Trocado.Api.Data;
using Trocado.Core.Enums;
using Trocado.Core.Handlers;
using Trocado.Core.Requests.Summary;
using Trocado.Core.Responses;
using Trocado.Core.Responses.Summary;

namespace Trocado.Api.Handlers;

public class SummaryHandler(AppDbContext context) : ISummaryHandler
{
    public async Task<Response<MonthlySummary>> GetMonthlyAsync(GetMonthlySummaryRequest request)
    {
        var firstDay = new DateOnly(request.Year, request.Month, 1);
        var lastDay = firstDay.AddMonths(1).AddDays(-1);

        // 1. A SOMA por categoria é feita NO BANCO (GROUP BY + SUM): volta uma linha por categoria,
        //    não um lançamento por linha. Com 2.000 lançamentos no mês, trafegam ~10 linhas, não 2.000.
        //    Usa o índice (user_id, date) da 4b.
        var totalsByCategory = await context.Transactions
            .AsNoTracking()
            .Where(x => x.UserId == request.UserId && x.Date >= firstDay && x.Date <= lastDay)
            .GroupBy(x => x.CategoryId)
            .Select(g => new { CategoryId = g.Key, Total = g.Sum(x => x.Amount) })
            .ToDictionaryAsync(x => x.CategoryId, x => x.Total);

        // 2. Todas as categorias do usuário (são poucas), inclusive as sem lançamento no mês
        var categories = await context.Categories
            .AsNoTracking()
            .Where(x => x.UserId == request.UserId)
            .ToListAsync();

        // 3. Junta as duas coisas na memória: o pesado (a soma) já veio pronto do banco
        var lines = categories
            .Select(c => new CategorySummary
            {
                CategoryId = c.Id,
                Name = c.Name,
                Type = c.Type,
                Total = totalsByCategory.GetValueOrDefault(c.Id), // sem lançamento → 0
                MonthlyLimit = c.MonthlyLimit,
            })
            // Despesas primeiro (é onde está o orçamento), as que mais gastaram no topo, nome desempata
            .OrderByDescending(x => x.Type == ETransactionType.Expense)
            .ThenByDescending(x => x.Total)
            .ThenBy(x => x.Name)
            .ToList();

        var summary = new MonthlySummary
        {
            Year = request.Year,
            Month = request.Month,
            // O tipo vem da CATEGORIA (o valor do lançamento é sempre positivo, desde o bloco 2)
            TotalIncome = lines.Where(x => x.Type == ETransactionType.Income).Sum(x => x.Total),
            TotalExpense = lines.Where(x => x.Type == ETransactionType.Expense).Sum(x => x.Total),
            Categories = lines,
        };

        return new Response<MonthlySummary>(summary);
    }

    public async Task<Response<List<MonthTotals>>> GetHistoryAsync(GetMonthlyHistoryRequest request)
    {
        var lastMonth = new DateOnly(request.Year, request.Month, 1);
        var firstDay = lastMonth.AddMonths(-(request.Months - 1));
        var lastDay = lastMonth.AddMonths(1).AddDays(-1);

        // Soma NO BANCO por (ano, mês, tipo, veio de conta do mês?): no máximo 4 linhas por mês,
        // não os lançamentos. O filtro é pelo UserId do LANÇAMENTO (mesma regra do resumo do mês).
        var totals = await context.Transactions
            .AsNoTracking()
            .Where(x => x.UserId == request.UserId && x.Date >= firstDay && x.Date <= lastDay)
            .GroupBy(x => new { x.Date.Year, x.Date.Month, x.Category.Type, Recurring = x.RecurrenceId != null })
            .Select(g => new { g.Key.Year, g.Key.Month, g.Key.Type, g.Key.Recurring, Total = g.Sum(x => x.Amount) })
            .ToListAsync();

        // Todos os meses do período, mesmo os sem lançamento: o gráfico precisa do "zero" no eixo,
        // senão a barra de março encostaria na de maio como se abril não existisse
        var months = Enumerable.Range(0, request.Months)
            .Select(i => firstDay.AddMonths(i))
            .Select(d => new MonthTotals
            {
                Year = d.Year,
                Month = d.Month,
                TotalIncome = totals.Where(t => t.Year == d.Year && t.Month == d.Month && t.Type == ETransactionType.Income).Sum(t => t.Total),
                TotalExpense = totals.Where(t => t.Year == d.Year && t.Month == d.Month && t.Type == ETransactionType.Expense).Sum(t => t.Total),
                VariableExpense = totals.Where(t => t.Year == d.Year && t.Month == d.Month && t.Type == ETransactionType.Expense && !t.Recurring).Sum(t => t.Total),
            })
            .ToList();

        return new Response<List<MonthTotals>>(months);
    }
}
