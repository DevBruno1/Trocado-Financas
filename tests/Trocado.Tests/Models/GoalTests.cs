using Trocado.Core.Enums;
using Trocado.Core.Models;

namespace Trocado.Tests.Models;

// Teste de unidade puro: sem banco, só a conta do saldo calculado
public class GoalTests
{
    private static GoalContribution Deposit(decimal amount) => new() { Type = EContributionType.Deposit, Amount = amount };
    private static GoalContribution Withdrawal(decimal amount) => new() { Type = EContributionType.Withdrawal, Amount = amount };

    [Fact]
    public void WithoutContributions_CurrentAmountIsZero()
    {
        Assert.Equal(0m, new Goal().CurrentAmount);
    }

    [Fact]
    public void DepositsAdd_AndWithdrawalsSubtract()
    {
        var goal = new Goal { Contributions = [Deposit(100m), Deposit(50.50m), Withdrawal(30m)] };

        Assert.Equal(120.50m, goal.CurrentAmount);
    }

    [Fact]
    public void CurrentAmount_FollowsTheContributions()
    {
        // Calculado na hora: mudou a lista, mudou o saldo (não existe valor guardado para desatualizar)
        var goal = new Goal { Contributions = [Deposit(100m)] };
        goal.Contributions.Add(Withdrawal(100m));

        Assert.Equal(0m, goal.CurrentAmount);
    }
}
