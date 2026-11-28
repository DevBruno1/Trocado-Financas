using Microsoft.EntityFrameworkCore;
using Trocado.Api.Handlers;
using Trocado.Core.Enums;
using Trocado.Core.Models;
using Trocado.Core.Requests.Goals;

namespace Trocado.Tests.Api.Handlers;

// Postgres de verdade, usuário novo por teste (mesmo esquema dos outros HandlerTests)
[Collection("Postgres")]
public class GoalHandlerTests(PostgresFixture db)
{
    private readonly Guid _userId = Guid.NewGuid();
    private static readonly DateOnly Nov28 = new(2026, 11, 28);

    private GoalHandler NewHandler() => new(db.CreateContext());

    private async Task<Goal> SeedGoalAsync(string name = "Viagem", DateOnly? deadline = null, Guid? userId = null,
        params (EContributionType Type, decimal Amount)[] contributions)
    {
        await using var context = db.CreateContext();
        var goal = new Goal
        {
            Name = name, TargetAmount = 1000m, Deadline = deadline, UserId = userId ?? _userId,
            Contributions = contributions
                .Select(c => new GoalContribution { Type = c.Type, Amount = c.Amount, Date = Nov28 })
                .ToList(),
        };
        context.Goals.Add(goal);
        await context.SaveChangesAsync();
        return goal;
    }

    private static (EContributionType, decimal) In(decimal amount) => (EContributionType.Deposit, amount);
    private static (EContributionType, decimal) Out(decimal amount) => (EContributionType.Withdrawal, amount);

    private CreateGoalContributionRequest Contribution(long goalId, EContributionType type, decimal amount) => new()
    {
        GoalId = goalId, Type = type, Amount = amount, Date = Nov28, UserId = _userId,
    };

    private async Task<decimal> BalanceInDbAsync(long goalId)
    {
        await using var context = db.CreateContext();
        var goal = await context.Goals.AsNoTracking().Include(x => x.Contributions).SingleAsync(x => x.Id == goalId);
        return goal.CurrentAmount;
    }

    // ---------- Meta ----------

    [Fact]
    public async Task Create_Valid_Returns201_TrimsName_AndStartsWithZeroBalance()
    {
        var result = await NewHandler().CreateAsync(new CreateGoalRequest
        {
            Name = "  Reserva  ", TargetAmount = 10_000m, Deadline = new DateOnly(2027, 12, 31), UserId = _userId,
        });

        Assert.Equal(201, result.StatusCode);
        Assert.Equal("Meta criada com sucesso.", result.Message);
        Assert.Equal("Reserva", result.Data!.Name);
        Assert.Equal(0m, result.Data.CurrentAmount);
        Assert.True(result.Data.Id > 0);
    }

    [Fact]
    public async Task GetById_ReturnsBalance_AndContributionsNewestFirst()
    {
        var goal = await SeedGoalAsync(contributions: [In(300m), Out(50m)]);
        await using (var context = db.CreateContext())
        {
            context.GoalContributions.Add(new GoalContribution
            {
                GoalId = goal.Id, Type = EContributionType.Deposit, Amount = 10m, Date = Nov28.AddDays(5),
            });
            await context.SaveChangesAsync();
        }

        var result = await NewHandler().GetByIdAsync(new GetGoalByIdRequest { Id = goal.Id, UserId = _userId });

        Assert.Equal(200, result.StatusCode);
        Assert.Equal(260m, result.Data!.CurrentAmount); // o Include trouxe os aportes
        Assert.Equal(Nov28.AddDays(5), result.Data.Contributions[0].Date); // mais recente primeiro
    }

    [Fact]
    public async Task GetById_OfAnotherUser_Returns404()
    {
        var others = await SeedGoalAsync(userId: Guid.NewGuid());

        var result = await NewHandler().GetByIdAsync(new GetGoalByIdRequest { Id = others.Id, UserId = _userId });

        Assert.Equal(404, result.StatusCode);
        Assert.Equal("Meta não encontrada.", result.Message);
    }

    [Fact]
    public async Task GetAll_ReturnsOnlyUsersGoals_ClosestDeadlineFirst_NoDeadlineLast_WithBalances()
    {
        var noDeadline = await SeedGoalAsync("Aaa sem prazo", contributions: [In(10m)]);
        var later = await SeedGoalAsync("Carro", new DateOnly(2028, 1, 1));
        var sooner = await SeedGoalAsync("Viagem", new DateOnly(2027, 1, 1), contributions: [In(100m), Out(40m)]);
        await SeedGoalAsync("De outro", userId: Guid.NewGuid());

        var result = await NewHandler().GetAllAsync(new GetAllGoalsRequest { UserId = _userId });

        Assert.Equal([sooner.Id, later.Id, noDeadline.Id], result.Data!.Select(x => x.Id));
        Assert.Equal(60m, result.Data![0].CurrentAmount);   // sem o Include, viria 0
        Assert.Equal(10m, result.Data![2].CurrentAmount);
    }

    [Fact]
    public async Task Update_ChangesFields_AndReturnsCorrectBalance()
    {
        var goal = await SeedGoalAsync(contributions: [In(500m)]);

        var result = await NewHandler().UpdateAsync(new UpdateGoalRequest
        {
            Id = goal.Id, Name = " Europa ", TargetAmount = 300m, Deadline = null, UserId = _userId,
        });

        Assert.Equal(200, result.StatusCode);
        Assert.Equal("Europa", result.Data!.Name);
        Assert.Equal(300m, result.Data.TargetAmount);     // alvo abaixo do saldo é permitido
        Assert.Equal(500m, result.Data.CurrentAmount);   // a resposta mostra o saldo certo
        Assert.Null(result.Data.Deadline);               // dá para tirar o prazo
    }

    [Fact]
    public async Task Update_OfAnotherUser_Returns404()
    {
        var others = await SeedGoalAsync(userId: Guid.NewGuid());

        var result = await NewHandler().UpdateAsync(new UpdateGoalRequest
        {
            Id = others.Id, Name = "Roubada", TargetAmount = 1m, UserId = _userId,
        });

        Assert.Equal(404, result.StatusCode);
    }

    [Fact]
    public async Task Delete_RemovesGoal_AndItsContributions()
    {
        var goal = await SeedGoalAsync(contributions: [In(100m), Out(20m)]);

        var result = await NewHandler().DeleteAsync(new DeleteGoalRequest { Id = goal.Id, UserId = _userId });

        Assert.Equal(200, result.StatusCode);
        Assert.Equal("Meta excluída com sucesso.", result.Message);
        await using var context = db.CreateContext();
        Assert.False(await context.Goals.AnyAsync(x => x.Id == goal.Id));
        Assert.False(await context.GoalContributions.AnyAsync(x => x.GoalId == goal.Id)); // cascade
    }

    [Fact]
    public async Task Delete_OfAnotherUser_Returns404AndKeepsIt()
    {
        var others = await SeedGoalAsync(userId: Guid.NewGuid());

        var result = await NewHandler().DeleteAsync(new DeleteGoalRequest { Id = others.Id, UserId = _userId });

        Assert.Equal(404, result.StatusCode);
        await using var context = db.CreateContext();
        Assert.True(await context.Goals.AnyAsync(x => x.Id == others.Id));
    }

    // ---------- Aportes ----------

    [Fact]
    public async Task Deposit_Returns201_AndIncreasesBalance()
    {
        var goal = await SeedGoalAsync();

        var result = await NewHandler().CreateContributionAsync(Contribution(goal.Id, EContributionType.Deposit, 250m));

        Assert.Equal(201, result.StatusCode);
        Assert.Equal("Aporte registrado com sucesso.", result.Message);
        Assert.Equal(250m, await BalanceInDbAsync(goal.Id));
    }

    [Fact]
    public async Task Deposit_BeyondTarget_IsAllowed()
    {
        var goal = await SeedGoalAsync(); // alvo 1000

        var result = await NewHandler().CreateContributionAsync(Contribution(goal.Id, EContributionType.Deposit, 1500m));

        Assert.Equal(201, result.StatusCode);
    }

    [Fact]
    public async Task Withdrawal_UpToTheBalance_IsAllowed()
    {
        var goal = await SeedGoalAsync(contributions: [In(100m)]);

        var result = await NewHandler().CreateContributionAsync(Contribution(goal.Id, EContributionType.Withdrawal, 100m));

        Assert.Equal(201, result.StatusCode);
        Assert.Equal(0m, await BalanceInDbAsync(goal.Id));
    }

    [Fact]
    public async Task Withdrawal_GreaterThanBalance_Returns409AndDoesNotSave()
    {
        var goal = await SeedGoalAsync(contributions: [In(100m), Out(30m)]); // saldo 70

        var result = await NewHandler().CreateContributionAsync(Contribution(goal.Id, EContributionType.Withdrawal, 70.01m));

        Assert.Equal(409, result.StatusCode);
        Assert.Equal("Saldo insuficiente na meta.", result.Message);
        Assert.Equal(70m, await BalanceInDbAsync(goal.Id));
    }

    [Fact]
    public async Task Withdrawal_FromEmptyGoal_Returns409()
    {
        // Meta sem aportes: a soma no banco tem que dar 0, e não erro
        var goal = await SeedGoalAsync();

        var result = await NewHandler().CreateContributionAsync(Contribution(goal.Id, EContributionType.Withdrawal, 1m));

        Assert.Equal(409, result.StatusCode);
    }

    [Fact]
    public async Task Contribution_ToGoalOfAnotherUser_Returns404AndDoesNotSave()
    {
        // O IDOR: o aporte não tem UserId, então é a checagem da meta que protege
        var others = await SeedGoalAsync(userId: Guid.NewGuid());

        var result = await NewHandler().CreateContributionAsync(Contribution(others.Id, EContributionType.Deposit, 10m));

        Assert.Equal(404, result.StatusCode);
        Assert.Equal("Meta não encontrada.", result.Message);
        Assert.Equal(0m, await BalanceInDbAsync(others.Id));
    }

    [Fact]
    public async Task DeleteContribution_Withdrawal_Returns200AndRestoresBalance()
    {
        var goal = await SeedGoalAsync(contributions: [In(100m), Out(40m)]);
        var withdrawal = goal.Contributions.Single(x => x.Type == EContributionType.Withdrawal);

        var result = await NewHandler().DeleteContributionAsync(new DeleteGoalContributionRequest
        {
            GoalId = goal.Id, Id = withdrawal.Id, UserId = _userId,
        });

        Assert.Equal(200, result.StatusCode);
        Assert.Equal(100m, await BalanceInDbAsync(goal.Id));
    }

    [Fact]
    public async Task DeleteContribution_DepositThatWouldMakeBalanceNegative_Returns409()
    {
        // A armadilha escondida: depósito 100, retirada 80; sem o depósito, o saldo viraria −80
        var goal = await SeedGoalAsync(contributions: [In(100m), Out(80m)]);
        var deposit = goal.Contributions.Single(x => x.Type == EContributionType.Deposit);

        var result = await NewHandler().DeleteContributionAsync(new DeleteGoalContributionRequest
        {
            GoalId = goal.Id, Id = deposit.Id, UserId = _userId,
        });

        Assert.Equal(409, result.StatusCode);
        Assert.Equal(20m, await BalanceInDbAsync(goal.Id)); // nada mudou
    }

    [Fact]
    public async Task DeleteContribution_DepositWithEnoughLeft_IsAllowed()
    {
        var goal = await SeedGoalAsync(contributions: [In(100m), In(50m), Out(80m)]); // saldo 70; sem o de 50 fica 20
        var smallDeposit = goal.Contributions.Single(x => x.Amount == 50m);

        var result = await NewHandler().DeleteContributionAsync(new DeleteGoalContributionRequest
        {
            GoalId = goal.Id, Id = smallDeposit.Id, UserId = _userId,
        });

        Assert.Equal(200, result.StatusCode);
        Assert.Equal(20m, await BalanceInDbAsync(goal.Id));
    }

    [Fact]
    public async Task DeleteContribution_FromAnotherGoal_Returns404()
    {
        // O aporte existe e é do usuário, mas de OUTRA meta: a rota diz uma meta, o aporte é de outra
        var goalA = await SeedGoalAsync("A", contributions: [In(10m)]);
        var goalB = await SeedGoalAsync("B");

        var result = await NewHandler().DeleteContributionAsync(new DeleteGoalContributionRequest
        {
            GoalId = goalB.Id, Id = goalA.Contributions[0].Id, UserId = _userId,
        });

        Assert.Equal(404, result.StatusCode);
        Assert.Equal("Aporte não encontrado.", result.Message);
        Assert.Equal(10m, await BalanceInDbAsync(goalA.Id));
    }

    [Fact]
    public async Task DeleteContribution_OfAnotherUsersGoal_Returns404()
    {
        var others = await SeedGoalAsync(userId: Guid.NewGuid(), contributions: [In(10m)]);

        var result = await NewHandler().DeleteContributionAsync(new DeleteGoalContributionRequest
        {
            GoalId = others.Id, Id = others.Contributions[0].Id, UserId = _userId,
        });

        Assert.Equal(404, result.StatusCode);
        Assert.Equal("Meta não encontrada.", result.Message);
    }
}
