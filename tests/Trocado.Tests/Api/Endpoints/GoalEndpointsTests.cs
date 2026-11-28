using System.Net;
using System.Net.Http.Json;
using Trocado.Core.Enums;
using Trocado.Core.Models;
using Trocado.Core.Responses;

namespace Trocado.Tests.Api.Endpoints;

// HTTP de ponta a ponta. As regras estão no GoalHandlerTests; aqui: rotas (inclusive a aninhada),
// status, Location, ids vindos da rota, validação e o JSON sem ciclo.
[Collection("Postgres")]
public class GoalEndpointsTests(PostgresFixture db) : IAsyncLifetime
{
    private const string Url = "/v1/goals";
    private HttpClient _client = null!;

    // Cada teste se cadastra como um usuário novo e usa o token dele
    public async Task InitializeAsync() => _client = await db.Api.CreateAuthenticatedClientAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<Goal> CreateGoalAsync(decimal target = 1000m)
    {
        var response = await _client.PostAsJsonAsync(Url, new { name = "Viagem", targetAmount = target });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<Response<Goal?>>())!.Data!;
    }

    private Task<HttpResponseMessage> PostContributionAsync(long goalId, EContributionType type, decimal amount)
        => _client.PostAsJsonAsync($"{Url}/{goalId}/contributions", new { type, amount, date = "2026-11-28" });

    private async Task<Goal> GetGoalAsync(long id)
        => (await _client.GetFromJsonAsync<Response<Goal?>>($"{Url}/{id}"))!.Data!;

    private async Task<Goal> SeedForAnotherUserAsync()
    {
        await using var context = db.CreateContext();
        var goal = new Goal
        {
            Name = "Do outro", TargetAmount = 10m, UserId = Guid.NewGuid(),
            Contributions = [new GoalContribution { Type = EContributionType.Deposit, Amount = 5m, Date = new DateOnly(2026, 11, 28) }],
        };
        context.Goals.Add(goal);
        await context.SaveChangesAsync();
        return goal;
    }

    // ---------- Meta ----------

    [Fact]
    public async Task Post_Valid_Returns201WithLocation()
    {
        var response = await _client.PostAsJsonAsync(Url, new { name = "Reserva", targetAmount = 5000m, deadline = "2027-12-31" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<Response<Goal?>>())!;
        Assert.Equal(new DateOnly(2027, 12, 31), body.Data!.Deadline);
        Assert.Equal($"{Url}/{body.Data.Id}", response.Headers.Location!.ToString());
    }

    [Theory]
    [InlineData("", 100)]   // nome vazio
    [InlineData("Ok", 0)]   // alvo zero
    public async Task Post_Invalid_Returns400(string name, decimal targetAmount)
    {
        var response = await _client.PostAsJsonAsync(Url, new { name, targetAmount });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetById_WithContributions_Returns200_AndJsonHasBalanceWithoutCycle()
    {
        // Se a navegação aporte → meta existisse, este GET daria 500 ("object cycle detected")
        var goal = await CreateGoalAsync();
        await PostContributionAsync(goal.Id, EContributionType.Deposit, 300m);

        var response = await _client.GetAsync($"{Url}/{goal.Id}");
        var json = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("\"currentAmount\":300", json);
        Assert.Contains("\"contributions\":[", json);
    }

    [Fact]
    public async Task GetById_OfAnotherUser_Returns404()
    {
        var others = await SeedForAnotherUserAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{Url}/{others.Id}")).StatusCode);
    }

    [Fact]
    public async Task GetAll_IncludesCreatedGoal_WithBalance()
    {
        var goal = await CreateGoalAsync();
        await PostContributionAsync(goal.Id, EContributionType.Deposit, 42m);

        var body = await _client.GetFromJsonAsync<Response<List<Goal>>>(Url);

        Assert.Equal(42m, body!.Data!.Single(x => x.Id == goal.Id).CurrentAmount);
    }

    [Fact]
    public async Task Put_IdInRouteWins_AndChangesGoal()
    {
        var target = await CreateGoalAsync();
        var other = await CreateGoalAsync();

        var response = await _client.PutAsJsonAsync($"{Url}/{target.Id}", new
        {
            id = other.Id, name = "Renomeada", targetAmount = 2000m,
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Renomeada", (await GetGoalAsync(target.Id)).Name);
        Assert.Equal("Viagem", (await GetGoalAsync(other.Id)).Name);
    }

    [Fact]
    public async Task Delete_Returns200_AndThenGetReturns404()
    {
        var goal = await CreateGoalAsync();
        await PostContributionAsync(goal.Id, EContributionType.Deposit, 10m);

        var response = await _client.DeleteAsync($"{Url}/{goal.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{Url}/{goal.Id}")).StatusCode);
    }

    // ---------- Aportes (rota aninhada) ----------

    [Fact]
    public async Task PostContribution_Returns201_WithLocationPointingToTheGoal()
    {
        var goal = await CreateGoalAsync();

        var response = await PostContributionAsync(goal.Id, EContributionType.Deposit, 100m);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal($"{Url}/{goal.Id}", response.Headers.Location!.ToString());
        Assert.Equal(100m, (await GetGoalAsync(goal.Id)).CurrentAmount);
    }

    [Fact]
    public async Task PostContribution_GoalIdComesFromRoute_NotFromBody()
    {
        var target = await CreateGoalAsync();
        var other = await CreateGoalAsync();

        await _client.PostAsJsonAsync($"{Url}/{target.Id}/contributions", new
        {
            goalId = other.Id, type = EContributionType.Deposit, amount = 10m, date = "2026-11-28",
        });

        Assert.Equal(10m, (await GetGoalAsync(target.Id)).CurrentAmount);
        Assert.Equal(0m, (await GetGoalAsync(other.Id)).CurrentAmount);
    }

    [Fact]
    public async Task PostContribution_WithdrawalOverBalance_Returns409()
    {
        var goal = await CreateGoalAsync();
        await PostContributionAsync(goal.Id, EContributionType.Deposit, 50m);

        var response = await PostContributionAsync(goal.Id, EContributionType.Withdrawal, 60m);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("Saldo insuficiente na meta.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task PostContribution_ToGoalOfAnotherUser_Returns404()
    {
        var others = await SeedForAnotherUserAsync();

        var response = await PostContributionAsync(others.Id, EContributionType.Deposit, 10m);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    public static TheoryData<object> InvalidContributions => new()
    {
        new { type = 0, amount = 10m, date = "2026-11-28" },                          // tipo não escolhido
        new { type = EContributionType.Deposit, amount = 0m, date = "2026-11-28" },   // valor zero
        new { type = EContributionType.Deposit, amount = 10m },                       // sem data
    };

    [Theory]
    [MemberData(nameof(InvalidContributions))]
    public async Task PostContribution_Invalid_Returns400(object body)
    {
        var goal = await CreateGoalAsync();

        var response = await _client.PostAsJsonAsync($"{Url}/{goal.Id}/contributions", body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task DeleteContribution_Returns200_AndUpdatesBalance()
    {
        var goal = await CreateGoalAsync();
        await PostContributionAsync(goal.Id, EContributionType.Deposit, 100m);
        var withdrawal = (await (await PostContributionAsync(goal.Id, EContributionType.Withdrawal, 30m))
            .Content.ReadFromJsonAsync<Response<GoalContribution?>>())!.Data!;

        var response = await _client.DeleteAsync($"{Url}/{goal.Id}/contributions/{withdrawal.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(100m, (await GetGoalAsync(goal.Id)).CurrentAmount);
    }

    [Fact]
    public async Task DeleteContribution_OfAnotherUsersGoal_Returns404()
    {
        var others = await SeedForAnotherUserAsync();

        var response = await _client.DeleteAsync($"{Url}/{others.Id}/contributions/{others.Contributions[0].Id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
