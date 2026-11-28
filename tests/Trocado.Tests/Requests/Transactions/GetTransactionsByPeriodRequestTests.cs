using Trocado.Core.Requests.Transactions;

namespace Trocado.Tests.Requests.Transactions;

public class GetTransactionsByPeriodRequestTests
{
    private const string EndBeforeStart = "A data final não pode ser anterior à data inicial.";

    [Fact]
    public void NoDates_IsValid()
    {
        // Sem datas o handler usa o mês atual, então não é erro
        Assert.Empty(Validation.ErrorsOf(new GetTransactionsByPeriodRequest()));
    }

    [Fact]
    public void ValidPeriod_IsValid()
    {
        var request = new GetTransactionsByPeriodRequest
        {
            StartDate = new DateOnly(2026, 11, 1),
            EndDate = new DateOnly(2026, 11, 30),
        };

        Assert.Empty(Validation.ErrorsOf(request));
    }

    [Fact]
    public void SameDay_IsValid()
    {
        // "Só os lançamentos de hoje": início e fim iguais é permitido
        var day = new DateOnly(2026, 11, 28);
        var request = new GetTransactionsByPeriodRequest { StartDate = day, EndDate = day };

        Assert.Empty(Validation.ErrorsOf(request));
    }

    [Fact]
    public void EndBeforeStart_IsInvalid()
    {
        var request = new GetTransactionsByPeriodRequest
        {
            StartDate = new DateOnly(2026, 11, 30),
            EndDate = new DateOnly(2026, 11, 1),
        };

        Assert.Contains(EndBeforeStart, Validation.ErrorsOf(request));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OnlyOneDate_IsValid(bool onlyStart)
    {
        // Com uma data só não há o que comparar
        var request = new GetTransactionsByPeriodRequest
        {
            StartDate = onlyStart ? new DateOnly(2026, 11, 30) : null,
            EndDate = onlyStart ? null : new DateOnly(2026, 11, 1),
        };

        Assert.Empty(Validation.ErrorsOf(request));
    }

    [Fact]
    public void InheritsPagingRules()
    {
        // Continua sendo um PagedRequest: as regras de página valem aqui também
        var request = new GetTransactionsByPeriodRequest { PageNumber = 0 };

        Assert.Contains("A página deve ser maior que zero.", Validation.ErrorsOf(request));
    }
}
