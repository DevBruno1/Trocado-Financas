using Trocado.Core.Requests.Summary;
using Trocado.Core.Responses.Summary;
using Trocado.Tests.Requests;

namespace Trocado.Tests.Responses;

// Unidade pura: as contas que o resumo entrega prontas para o Blazor
public class CategorySummaryTests
{
    [Fact]
    public void WithoutLimit_LimitFieldsAreNull_AndNeverOverLimit()
    {
        var line = new CategorySummary { Total = 500m, MonthlyLimit = null };

        Assert.Null(line.RemainingLimit);
        Assert.Null(line.LimitUsedPercent);
        Assert.False(line.IsOverLimit);
    }

    [Fact]
    public void UnderLimit_ShowsRemainingAndPercent()
    {
        var line = new CategorySummary { Total = 700m, MonthlyLimit = 800m };

        Assert.Equal(100m, line.RemainingLimit);
        Assert.Equal(87.5m, line.LimitUsedPercent);
        Assert.False(line.IsOverLimit);
    }

    [Fact]
    public void ExactlyAtLimit_IsNotOverLimit()
    {
        var line = new CategorySummary { Total = 800m, MonthlyLimit = 800m };

        Assert.Equal(0m, line.RemainingLimit);
        Assert.Equal(100m, line.LimitUsedPercent);
        Assert.False(line.IsOverLimit); // gastar exatamente o limite ainda está dentro
    }

    [Fact]
    public void OverLimit_RemainingIsNegative()
    {
        var line = new CategorySummary { Total = 850m, MonthlyLimit = 800m };

        Assert.Equal(-50m, line.RemainingLimit);  // "estourou R$ 50"
        Assert.Equal(106.3m, line.LimitUsedPercent); // 106,25 arredondado para 1 casa
        Assert.True(line.IsOverLimit);
    }
}

public class MonthlySummaryTests
{
    [Theory]
    [InlineData(5000, 3200, 1800)]
    [InlineData(1000, 1500, -500)] // gastou mais do que entrou: saldo negativo, não erro
    [InlineData(0, 0, 0)]
    public void Balance_IsIncomeMinusExpense(decimal income, decimal expense, decimal balance)
    {
        Assert.Equal(balance, new MonthlySummary { TotalIncome = income, TotalExpense = expense }.Balance);
    }
}

public class GetMonthlySummaryRequestTests
{
    [Fact]
    public void Valid_HasNoErrors()
    {
        Assert.Empty(Validation.ErrorsOf(new GetMonthlySummaryRequest { Year = 2026, Month = 11 }));
    }

    [Theory]
    [InlineData(0, "Informe um mês entre 1 e 12.")]
    [InlineData(13, "Informe um mês entre 1 e 12.")]
    public void InvalidMonth_IsInvalid(int month, string message)
    {
        Assert.Contains(message, Validation.ErrorsOf(new GetMonthlySummaryRequest { Year = 2026, Month = month }));
    }

    [Theory]
    [InlineData(1999)]
    [InlineData(2101)]
    public void InvalidYear_IsInvalid(int year)
    {
        Assert.Contains("Informe um ano entre 2000 e 2100.",
            Validation.ErrorsOf(new GetMonthlySummaryRequest { Year = year, Month = 1 }));
    }
}
