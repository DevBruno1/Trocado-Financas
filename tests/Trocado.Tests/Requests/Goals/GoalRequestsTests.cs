using Trocado.Core.Enums;
using Trocado.Core.Requests.Goals;

namespace Trocado.Tests.Requests.Goals;

public class CreateGoalRequestTests
{
    private static CreateGoalRequest Valid() => new()
    {
        Name = "Viagem", TargetAmount = 5000m, Deadline = new DateOnly(2027, 7, 1),
    };

    [Fact]
    public void ValidRequest_HasNoErrors() => Assert.Empty(Validation.ErrorsOf(Valid()));

    [Fact]
    public void WithoutDeadline_IsValid()
    {
        var request = Valid();
        request.Deadline = null; // prazo é opcional

        Assert.Empty(Validation.ErrorsOf(request));
    }

    [Fact]
    public void PastDeadline_IsValid_InV1()
    {
        // Decisão: a v1 não valida prazo no passado (meta atrasada precisa poder ser editada; fuso UTC)
        var request = Valid();
        request.Deadline = new DateOnly(2020, 1, 1);

        Assert.Empty(Validation.ErrorsOf(request));
    }

    [Theory]
    [InlineData("", "O nome da meta é obrigatório.")]
    [InlineData("A", "O nome da meta precisa ter pelo menos 2 caracteres.")]
    public void InvalidName_IsInvalid(string name, string message)
    {
        var request = Valid();
        request.Name = name;

        Assert.Contains(message, Validation.ErrorsOf(request));
    }

    [Fact]
    public void NameTooLong_IsInvalid()
    {
        var request = Valid();
        request.Name = new string('a', 51);

        Assert.Contains("O nome da meta pode ter no máximo 50 caracteres.", Validation.ErrorsOf(request));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ZeroOrNegativeTarget_IsInvalid(decimal target)
    {
        var request = Valid();
        request.TargetAmount = target;

        Assert.Contains("O valor da meta deve ser maior que zero.", Validation.ErrorsOf(request));
    }
}

public class UpdateGoalRequestTests
{
    // Mesmas regras do Create: garante que nenhum atributo ficou para trás na cópia
    private static UpdateGoalRequest Valid() => new() { Id = 1, Name = "Viagem", TargetAmount = 5000m };

    [Fact]
    public void ValidRequest_HasNoErrors() => Assert.Empty(Validation.ErrorsOf(Valid()));

    [Fact]
    public void EmptyName_IsInvalid()
    {
        var request = Valid();
        request.Name = "";

        Assert.Contains("O nome da meta é obrigatório.", Validation.ErrorsOf(request));
    }

    [Fact]
    public void ZeroTarget_IsInvalid()
    {
        var request = Valid();
        request.TargetAmount = 0;

        Assert.Contains("O valor da meta deve ser maior que zero.", Validation.ErrorsOf(request));
    }
}

public class CreateGoalContributionRequestTests
{
    private static CreateGoalContributionRequest Valid() => new()
    {
        GoalId = 1, Type = EContributionType.Deposit, Amount = 100m, Date = new DateOnly(2026, 11, 28),
    };

    [Fact]
    public void ValidRequest_HasNoErrors() => Assert.Empty(Validation.ErrorsOf(Valid()));

    [Fact]
    public void TypeNotChosen_IsInvalid()
    {
        // "Nenhum tipo escolhido" chega como 0, que não existe no enum
        var request = Valid();
        request.Type = 0;

        Assert.Contains("Selecione o tipo do aporte (depósito ou retirada).", Validation.ErrorsOf(request));
    }

    [Fact]
    public void ZeroAmount_IsInvalid()
    {
        var request = Valid();
        request.Amount = 0;

        Assert.Contains("O valor deve ser maior que zero.", Validation.ErrorsOf(request));
    }

    [Fact]
    public void MissingDate_IsInvalid()
    {
        var request = Valid();
        request.Date = null;

        Assert.Contains("Informe a data do aporte.", Validation.ErrorsOf(request));
    }
}
