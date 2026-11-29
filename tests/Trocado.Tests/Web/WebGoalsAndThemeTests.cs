using System.Text.Json;
using MudBlazor;
using Trocado.Core.Enums;
using Trocado.Core.Requests.Goals;
using Trocado.Core.Requests.Summary;
using Trocado.Web.Handlers;
using Trocado.Web.Shared;
using Trocado.Web.Theme;

namespace Trocado.Tests.Web;

internal class InMemoryThemeStorage(string? value = null) : IThemeStorage
{
    public string? Value { get; private set; } = value;
    public ValueTask<string?> GetAsync() => ValueTask.FromResult(Value);
    public ValueTask SetAsync(string value) { Value = value; return ValueTask.CompletedTask; }
}

public class ThemeStateTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task WithoutChoice_FollowsTheSystem(bool systemDark)
    {
        var theme = new ThemeState(new InMemoryThemeStorage());

        await theme.InitializeAsync(systemDark);

        Assert.Equal(systemDark, theme.IsDarkMode);
    }

    [Theory]
    [InlineData("dark", false, true)]  // escolheu escuro num sistema claro
    [InlineData("light", true, false)] // escolheu claro num sistema escuro
    public async Task SavedChoice_BeatsTheSystem(string saved, bool systemDark, bool expected)
    {
        var theme = new ThemeState(new InMemoryThemeStorage(saved));

        await theme.InitializeAsync(systemDark);

        Assert.Equal(expected, theme.IsDarkMode);
    }

    [Fact]
    public async Task Toggle_SwitchesAndSaves()
    {
        var storage = new InMemoryThemeStorage();
        var theme = new ThemeState(storage);
        await theme.InitializeAsync(systemPrefersDark: false);

        await theme.ToggleAsync();

        Assert.True(theme.IsDarkMode);
        Assert.Equal("dark", storage.Value);

        await theme.ToggleAsync();

        Assert.False(theme.IsDarkMode);
        Assert.Equal("light", storage.Value);
    }

    [Fact]
    public async Task SystemChange_IsFollowed_OnlyUntilTheUserChooses()
    {
        var theme = new ThemeState(new InMemoryThemeStorage());
        await theme.InitializeAsync(systemPrefersDark: false);

        theme.OnSystemChanged(true);    // o Windows escureceu à noite
        Assert.True(theme.IsDarkMode);

        await theme.ToggleAsync();      // o usuário escolheu claro
        theme.OnSystemChanged(true);    // o sistema não manda mais
        Assert.False(theme.IsDarkMode);
    }

    [Fact]
    public async Task Changed_FiresOnlyWhenTheThemeReallyChanges()
    {
        var theme = new ThemeState(new InMemoryThemeStorage());
        var changes = 0;
        theme.Changed += () => changes++;

        await theme.InitializeAsync(systemPrefersDark: false); // já era claro: nada muda
        theme.OnSystemChanged(false);                           // idem
        await theme.ToggleAsync();                              // muda

        Assert.Equal(1, changes);
    }
}

public class ProgressTests
{
    [Theory]
    [InlineData(1200, 5000, 24)]
    [InlineData(850, 800, 106)]   // passou do limite: o número real aparece
    [InlineData(0, 800, 0)]
    [InlineData(100, 0, 0)]       // alvo zero não divide por zero
    public void Percent_IsTheRealValue(decimal current, decimal target, decimal expected)
    {
        Assert.Equal(expected, Progress.Percent(current, target));
    }

    [Theory]
    [InlineData(850, 800, 100)]   // a barra para no fim
    [InlineData(-50, 800, 0)]     // e não fica negativa
    [InlineData(400, 800, 50)]
    public void Bar_StaysBetweenZeroAndHundred(decimal current, decimal target, double expected)
    {
        Assert.Equal(expected, Progress.Bar(current, target));
    }

    [Theory]
    [InlineData(500, 800, Color.Primary)]  // 63%: tranquilo
    [InlineData(700, 800, Color.Warning)]  // 88%: atenção
    [InlineData(800, 800, Color.Warning)]  // exatamente no limite: ainda não estourou
    [InlineData(850, 800, Color.Error)]    // estourou
    public void BudgetColor_WarnsBeforeTheLimit(decimal spent, decimal limit, Color expected)
    {
        Assert.Equal(expected, Progress.BudgetColor(spent, limit));
    }
}

public class WebGoalHandlerTests
{
    [Fact]
    public async Task Contribution_GoesToTheNestedRoute()
    {
        var api = new RecordingApi();

        await new GoalHandler(api.Client()).CreateContributionAsync(new CreateGoalContributionRequest
        {
            GoalId = 9, Type = EContributionType.Withdrawal, Amount = 50m, Date = new DateOnly(2026, 11, 28),
        });

        Assert.Equal(HttpMethod.Post, api.Request!.Method);
        Assert.Equal("/v1/goals/9/contributions", api.Request.RequestUri!.AbsolutePath);
        using var json = JsonDocument.Parse(api.Body!);
        Assert.Equal(2, json.RootElement.GetProperty("type").GetInt32()); // Withdrawal = 2
    }

    [Fact]
    public async Task DeleteContribution_UsesGoalAndContributionIds()
    {
        var api = new RecordingApi();

        await new GoalHandler(api.Client()).DeleteContributionAsync(new DeleteGoalContributionRequest { GoalId = 9, Id = 31 });

        Assert.Equal(HttpMethod.Delete, api.Request!.Method);
        Assert.Equal("/v1/goals/9/contributions/31", api.Request.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task GetById_RecomputesTheBalanceFromTheContributions()
    {
        // O CurrentAmount é só "get": no Blazor ele é recalculado a partir do extrato que veio no JSON
        var api = new RecordingApi("""
            {"data":{"id":9,"name":"Viagem","targetAmount":5000,"currentAmount":999,
                     "contributions":[{"id":1,"type":1,"amount":300},{"id":2,"type":2,"amount":50}]},
             "statusCode":200}
            """);

        var result = await new GoalHandler(api.Client()).GetByIdAsync(new GetGoalByIdRequest { Id = 9 });

        Assert.Equal(250m, result.Data!.CurrentAmount);
    }
}

public class WebSummaryHandlerTests
{
    [Fact]
    public async Task SendsYearAndMonth_FromTheUser()
    {
        var api = new RecordingApi("""{"data":{"year":2026,"month":11,"totalIncome":5000,"totalExpense":850,"categories":[]},"statusCode":200}""");

        var result = await new Trocado.Web.Handlers.SummaryHandler(api.Client())
            .GetMonthlyAsync(new GetMonthlySummaryRequest { Year = 2026, Month = 11 });

        Assert.Equal("?year=2026&month=11", api.Request!.RequestUri!.Query);
        Assert.Equal(4150m, result.Data!.Balance); // calculado no Core, nos dois lados
    }
}

public class WebSummaryHistoryHandlerTests
{
    [Fact]
    public async Task SendsYearMonthAndMonths()
    {
        var api = new RecordingApi("""{"data":[{"year":2026,"month":11,"totalIncome":5000,"totalExpense":850}],"statusCode":200}""");

        var result = await new Trocado.Web.Handlers.SummaryHandler(api.Client())
            .GetHistoryAsync(new GetMonthlyHistoryRequest { Year = 2026, Month = 11, Months = 6 });

        Assert.Equal("?year=2026&month=11&months=6", api.Request!.RequestUri!.Query);
        Assert.Equal(4150m, Assert.Single(result.Data!).Balance);
    }
}
