using Microsoft.EntityFrameworkCore;
using Trocado.Api.Data;
using Trocado.Core.Enums;
using Trocado.Core.Handlers;
using Trocado.Core.Models;
using Trocado.Core.Requests.Goals;
using Trocado.Core.Responses;

namespace Trocado.Api.Handlers;

public class GoalHandler(AppDbContext context) : IGoalHandler
{
    private const string GoalNotFound = "Meta não encontrada.";

    // ---------- Meta ----------

    public async Task<Response<Goal?>> CreateAsync(CreateGoalRequest request)
    {
        var goal = new Goal
        {
            Name = request.Name.Trim(),
            TargetAmount = request.TargetAmount,
            Deadline = request.Deadline,
            UserId = request.UserId,
        };

        context.Goals.Add(goal);
        await context.SaveChangesAsync();

        // Meta nova não tem aportes: o CurrentAmount 0 aqui está certo
        return new Response<Goal?>(goal, StatusCodes.Status201Created, "Meta criada com sucesso.");
    }

    public async Task<Response<Goal?>> GetByIdAsync(GetGoalByIdRequest request)
    {
        var goal = await context.Goals
            .AsNoTracking()
            // Include com ordenação: o extrato da meta vem do aporte mais recente para o mais antigo
            .Include(x => x.Contributions.OrderByDescending(c => c.Date).ThenByDescending(c => c.Id))
            .FirstOrDefaultAsync(x => x.Id == request.Id && x.UserId == request.UserId);

        return goal is null
            ? new Response<Goal?>(null, StatusCodes.Status404NotFound, GoalNotFound)
            : new Response<Goal?>(goal);
    }

    public async Task<Response<List<Goal>>> GetAllAsync(GetAllGoalsRequest request)
    {
        var goals = await context.Goals
            .AsNoTracking()
            .Include(x => x.Contributions) // sem isto, o CurrentAmount de todas viria 0
            .Where(x => x.UserId == request.UserId)
            // Prazo mais próximo primeiro; sem prazo vai para o fim (false < true); nome desempata
            .OrderBy(x => x.Deadline == null)
            .ThenBy(x => x.Deadline)
            .ThenBy(x => x.Name)
            .ToListAsync();

        return new Response<List<Goal>>(goals);
    }

    public async Task<Response<Goal?>> UpdateAsync(UpdateGoalRequest request)
    {
        // Com os aportes: a resposta precisa mostrar o saldo certo
        var goal = await context.Goals
            .Include(x => x.Contributions)
            .FirstOrDefaultAsync(x => x.Id == request.Id && x.UserId == request.UserId);

        if (goal is null)
            return new Response<Goal?>(null, StatusCodes.Status404NotFound, GoalNotFound);

        // Baixar o alvo para menos que o saldo é permitido: a meta só passa a estar "batida"
        goal.Name = request.Name.Trim();
        goal.TargetAmount = request.TargetAmount;
        goal.Deadline = request.Deadline;

        await context.SaveChangesAsync();

        return new Response<Goal?>(goal, StatusCodes.Status200OK, "Meta atualizada com sucesso.");
    }

    public async Task<Response<Goal?>> DeleteAsync(DeleteGoalRequest request)
    {
        // Com os aportes: o EF os apaga junto (Cascade) e a resposta mostra o que foi apagado
        var goal = await context.Goals
            .Include(x => x.Contributions)
            .FirstOrDefaultAsync(x => x.Id == request.Id && x.UserId == request.UserId);

        if (goal is null)
            return new Response<Goal?>(null, StatusCodes.Status404NotFound, GoalNotFound);

        context.Goals.Remove(goal);
        await context.SaveChangesAsync();

        return new Response<Goal?>(goal, StatusCodes.Status200OK, "Meta excluída com sucesso.");
    }

    // ---------- Aportes ----------

    public async Task<Response<GoalContribution?>> CreateContributionAsync(CreateGoalContributionRequest request)
    {
        // 1. A meta precisa ser do usuário (o aporte não tem UserId: o dono é o da meta)
        if (!await GoalBelongsToUserAsync(request.GoalId, request.UserId))
            return new Response<GoalContribution?>(null, StatusCodes.Status404NotFound, GoalNotFound);

        // 2. Não dá para tirar mais do que tem. 409: o pedido é válido, mas conflita com o saldo atual.
        //    (v2: duas retiradas simultâneas podem passar juntas; resolver com transação/lock.)
        if (request.Type == EContributionType.Withdrawal
            && request.Amount > await BalanceAsync(request.GoalId))
            return new Response<GoalContribution?>(null, StatusCodes.Status409Conflict,
                "Saldo insuficiente na meta.");

        // 3. Depositar além do alvo é permitido: passar da meta não é erro
        var contribution = new GoalContribution
        {
            GoalId = request.GoalId,
            Type = request.Type,
            Amount = request.Amount,
            Date = request.Date!.Value, // seguro: o [Required] já barrou a data ausente
        };

        context.GoalContributions.Add(contribution);
        await context.SaveChangesAsync();

        return new Response<GoalContribution?>(contribution, StatusCodes.Status201Created,
            "Aporte registrado com sucesso.");
    }

    public async Task<Response<GoalContribution?>> DeleteContributionAsync(DeleteGoalContributionRequest request)
    {
        // 1. Primeiro a meta (é ela que prova o dono), depois o aporte DENTRO dela
        if (!await GoalBelongsToUserAsync(request.GoalId, request.UserId))
            return new Response<GoalContribution?>(null, StatusCodes.Status404NotFound, GoalNotFound);

        var contribution = await context.GoalContributions
            .FirstOrDefaultAsync(x => x.Id == request.Id && x.GoalId == request.GoalId);

        if (contribution is null)
            return new Response<GoalContribution?>(null, StatusCodes.Status404NotFound, "Aporte não encontrado.");

        // 2. A armadilha escondida: depósito 100, retirada 80, exclui o depósito → saldo −80
        if (contribution.Type == EContributionType.Deposit
            && await BalanceAsync(request.GoalId) - contribution.Amount < 0)
            return new Response<GoalContribution?>(null, StatusCodes.Status409Conflict,
                "Excluir este depósito deixaria a meta com saldo negativo. Exclua antes as retiradas.");

        context.GoalContributions.Remove(contribution);
        await context.SaveChangesAsync();

        return new Response<GoalContribution?>(contribution, StatusCodes.Status200OK, "Aporte excluído com sucesso.");
    }

    // ---------- Auxiliares ----------

    private Task<bool> GoalBelongsToUserAsync(long goalId, Guid userId)
        => context.Goals.AnyAsync(x => x.Id == goalId && x.UserId == userId);

    // A mesma conta do Goal.CurrentAmount, só que feita NO BANCO (SUM com CASE WHEN):
    // não precisa carregar os aportes para saber o saldo. Sem aportes, o EF devolve 0.
    private Task<decimal> BalanceAsync(long goalId)
        => context.GoalContributions
            .Where(x => x.GoalId == goalId)
            .SumAsync(x => x.Type == EContributionType.Deposit ? x.Amount : -x.Amount);
}
