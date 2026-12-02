using Trocado.Core.Responses.Summary;
using Trocado.Web.Shared;

namespace Trocado.Tests.Web;

// O perfil do mês: conta pura, sem banco nem HTTP
public class SpendingProfileTests
{
    // Dezembro está pela metade: só setembro, outubro e novembro (fechados) contam
    private static readonly DateOnly Today = new(2026, 12, 10);

    private static MonthTotals Month(int month, decimal income, decimal expense, int year = 2026)
        => new() { Year = year, Month = month, TotalIncome = income, TotalExpense = expense };

    private static SpendingProfile? Build(params MonthTotals[] history)
        => SpendingProfile.Build(history, 2026, 12, Today);

    [Theory]
    [InlineData(-0.01, SpendingLevel.InTheRed)]
    [InlineData(0.00, SpendingLevel.Tight)]    // sobrou zero: não gastou mais do que ganhou
    [InlineData(0.10, SpendingLevel.Tight)]    // "até 10%" inclui os 10%
    [InlineData(0.1001, SpendingLevel.Balanced)]
    [InlineData(0.20, SpendingLevel.Balanced)] // "mais de 20%" não inclui os 20%
    [InlineData(0.2001, SpendingLevel.Saver)]
    public void LevelOf_FollowsTheTable_IncludingTheEdges(decimal rate, SpendingLevel expected)
        => Assert.Equal(expected, SpendingProfile.LevelOf(rate));

    [Fact]
    public void UsesTheLast3ClosedMonths_AndIgnoresTheCurrentOne()
    {
        var profile = Build(
            Month(8, 1000m, 5000m),  // fora da janela de 3: não pode puxar para o vermelho
            Month(9, 5000m, 4000m),
            Month(10, 5000m, 4000m),
            Month(11, 5000m, 4000m),
            Month(12, 5000m, 100m)); // mês atual, pela metade: não conta

        Assert.NotNull(profile);
        Assert.Equal(0.20m, profile.SavingsRate); // 15.000 de renda, sobraram 3.000
        Assert.Equal(SpendingLevel.Balanced, profile.Level);
        Assert.Equal(3, profile.Months);
    }

    [Fact]
    public void OneBadMonth_DoesNotLabelAnyone()
    {
        // Novembro sozinho estaria no vermelho (IPVA, presentes), mas nos 3 meses
        // entraram 15.000, saíram 13.000 e sobraram 2.000 (13,3%)
        var profile = Build(Month(9, 5000m, 3500m), Month(10, 5000m, 3500m), Month(11, 5000m, 6000m));

        Assert.Equal(SpendingLevel.Balanced, profile!.Level);
    }

    [Fact]
    public void SpendingMoreThanEarning_IsInTheRed()
    {
        var profile = Build(Month(10, 3000m, 3300m), Month(11, 3000m, 3300m));

        Assert.Equal(SpendingLevel.InTheRed, profile!.Level);
        Assert.Equal(-0.10m, profile.SavingsRate);
        Assert.Equal(2, profile.Months); // usuário recente: só 2 meses fechados
    }

    [Fact]
    public void EmptyMonths_BeforeTheSignUp_AreSkipped()
    {
        // Setembro zerado = a pessoa ainda não usava o Trocado, não "um mês sem gastos"
        var profile = Build(Month(8, 4000m, 1000m), Month(9, 0m, 0m), Month(10, 4000m, 3000m), Month(11, 4000m, 3000m));

        Assert.Equal(3, profile!.Months); // agosto, outubro e novembro
    }

    [Fact]
    public void WithoutAnyIncome_ThereIsNoProfile_InsteadOfAWrongInTheRed()
    {
        // Lançou só as despesas: sem o salário, a conta diria "No vermelho", e seria mentira
        Assert.Null(Build(Month(10, 0m, 2000m), Month(11, 0m, 1800m)));
    }

    [Fact]
    public void ANewUser_WithOnlyTheCurrentMonth_HasNoProfileYet()
        => Assert.Null(Build(Month(12, 5000m, 1000m)));

    [Fact]
    public void OnlyForTheCurrentMonth()
        => Assert.Null(SpendingProfile.Build([Month(10, 5000m, 1000m)], 2026, 11, Today));

    [Fact]
    public void WithoutHistory_ThereIsNoProfile()
        => Assert.Null(SpendingProfile.Build(null, 2026, 12, Today));

    [Fact]
    public void ShowsTheEvolution_WhenTheLevelChanged()
    {
        // Janela de agora (set, out, nov): sobram 20% → Equilibrado
        // Janela de um mês antes (ago, set, out): agosto puxa para baixo → sobram 3,3%, No limite
        var profile = Build(Month(8, 5000m, 6500m), Month(9, 5000m, 4000m), Month(10, 5000m, 4000m), Month(11, 5000m, 4000m));

        Assert.Equal(SpendingLevel.Balanced, profile!.Level);
        Assert.Equal(SpendingLevel.Tight, profile.PreviousLevel);
    }

    [Fact]
    public void HidesTheEvolution_WhenTheLevelIsTheSame()
    {
        var profile = Build(Month(8, 5000m, 3000m), Month(9, 5000m, 3000m), Month(10, 5000m, 3000m), Month(11, 5000m, 3000m));

        Assert.Equal(SpendingLevel.Saver, profile!.Level);
        Assert.Null(profile.PreviousLevel);
    }

    [Fact]
    public void HidesTheEvolution_WhenThereWasNoDataBefore()
    {
        var profile = Build(Month(11, 5000m, 3000m)); // um mês fechado só: não há "antes"

        Assert.Null(profile!.PreviousLevel);
    }

    [Fact]
    public void WorksAcrossTheYearTurn()
    {
        // Em janeiro, os meses fechados são do ano anterior
        var january = new DateOnly(2027, 1, 15);
        var profile = SpendingProfile.Build(
            [Month(11, 5000m, 4800m), Month(12, 5000m, 4800m), Month(1, 5000m, 0m, year: 2027)], 2027, 1, january);

        Assert.Equal(SpendingLevel.Tight, profile!.Level); // 4% (janeiro, pela metade, não conta)
        Assert.Equal(2, profile.Months);
    }

    [Theory]
    [InlineData(SpendingLevel.InTheRed, "No vermelho")]
    [InlineData(SpendingLevel.Tight, "No limite")]
    [InlineData(SpendingLevel.Balanced, "Equilibrado")]
    [InlineData(SpendingLevel.Saver, "Poupador")]
    public void Names_DescribeTheMonth_NotThePerson(SpendingLevel level, string name)
        => Assert.Equal(name, SpendingProfile.NameOf(level));
}
