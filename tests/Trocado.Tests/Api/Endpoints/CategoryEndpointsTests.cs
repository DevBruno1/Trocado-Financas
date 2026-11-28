using System.Net;
using System.Net.Http.Json;
using Trocado.Core.Enums;
using Trocado.Core.Models;
using Trocado.Core.Responses;

namespace Trocado.Tests.Api.Endpoints;

// Testes de INTEGRAÇÃO: requisições HTTP de verdade contra a Api inteira
// (rotas → endpoint → handler → Postgres). O handler já tem os testes das regras;
// aqui conferimos o que é responsabilidade do endpoint: rota, status, UserId e Id da rota.
//
// Cada teste tem o seu usuário (InitializeAsync), então um não enxerga os dados do outro.
[Collection("Postgres")]
public class CategoryEndpointsTests(PostgresFixture db) : IAsyncLifetime
{
    private const string Url = "/v1/categories";
    private HttpClient _client = null!;

    // Cada teste se cadastra como um usuário novo e usa o token dele
    public async Task InitializeAsync() => _client = await db.Api.CreateAuthenticatedClientAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private static string UniqueName(string prefix = "Cat") => $"{prefix}-{Guid.NewGuid():N}"[..20];

    private async Task<Category> CreateAsync(string? name = null, decimal? limit = null)
    {
        var response = await _client.PostAsJsonAsync(Url, new
        {
            name = name ?? UniqueName(), type = ETransactionType.Expense, monthlyLimit = limit,
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<Response<Category?>>())!.Data!;
    }

    private async Task<Response<Category?>> ReadAsync(HttpResponseMessage response)
        => (await response.Content.ReadFromJsonAsync<Response<Category?>>())!;

    // ---------- POST ----------

    [Fact]
    public async Task Post_Valid_Returns201WithLocation()
    {
        var name = UniqueName("Mercado");

        var response = await _client.PostAsJsonAsync(Url, new
        {
            name, type = ETransactionType.Expense, monthlyLimit = 800m,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadAsync(response);
        Assert.Equal(name, body.Data!.Name);
        Assert.Equal($"{Url}/{body.Data.Id}", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Post_Duplicate_Returns409NotBadRequest()
    {
        // O endpoint repassa o status do handler; antes, toda falha virava 400
        var name = UniqueName();
        await CreateAsync(name);

        var response = await _client.PostAsJsonAsync(Url, new { name = name.ToUpper(), type = ETransactionType.Expense });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Post_IncomeWithLimit_Returns400()
    {
        var response = await _client.PostAsJsonAsync(Url, new
        {
            name = UniqueName(), type = ETransactionType.Income, monthlyLimit = 100m,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Post_UserIdInBody_IsIgnored()
    {
        // Tentativa de IDOR: mandar a categoria para outro dono pelo JSON
        var response = await _client.PostAsJsonAsync(Url, new
        {
            name = UniqueName(), type = ETransactionType.Expense, userId = Guid.NewGuid(),
        });
        var created = (await ReadAsync(response)).Data!;

        // Se o userId do JSON tivesse sido aceito, o usuário atual não enxergaria a categoria (404)
        var get = await _client.GetAsync($"{Url}/{created.Id}");
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
    }

    // ---------- GET ----------

    [Fact]
    public async Task GetById_Existing_Returns200()
    {
        var created = await CreateAsync();

        var response = await _client.GetAsync($"{Url}/{created.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(created.Name, (await ReadAsync(response)).Data!.Name);
    }

    [Fact]
    public async Task GetById_Missing_Returns404()
    {
        var response = await _client.GetAsync($"{Url}/999999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetById_NonNumericId_Returns404ByRouteConstraint()
    {
        // {id:long}: "abc" nem chega ao endpoint
        var response = await _client.GetAsync($"{Url}/abc");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetAll_Returns200WithCreatedCategories()
    {
        var a = await CreateAsync();
        var b = await CreateAsync();

        var response = await _client.GetAsync(Url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<Response<List<Category>>>();
        var ids = body!.Data!.Select(c => c.Id).ToList();
        Assert.Contains(a.Id, ids);
        Assert.Contains(b.Id, ids);
    }

    // ---------- PUT ----------

    [Fact]
    public async Task Put_Valid_Returns200AndUpdates()
    {
        // Antes da revisão o PUT não preenchia o UserId: sempre dava 404
        var created = await CreateAsync(limit: 500m);
        var newName = UniqueName("Novo");

        var response = await _client.PutAsJsonAsync($"{Url}/{created.Id}", new { name = newName, monthlyLimit = 900m });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = (await ReadAsync(await _client.GetAsync($"{Url}/{created.Id}"))).Data!;
        Assert.Equal(newName, updated.Name);
        Assert.Equal(900m, updated.MonthlyLimit);
    }

    [Fact]
    public async Task Put_RouteIdWinsOverBodyId()
    {
        var target = await CreateAsync();
        var other = await CreateAsync();

        // URL aponta para "target", corpo tenta apontar para "other"
        await _client.PutAsJsonAsync($"{Url}/{target.Id}", new { id = other.Id, name = UniqueName("Trocado") });

        var otherAfter = (await ReadAsync(await _client.GetAsync($"{Url}/{other.Id}"))).Data!;
        Assert.Equal(other.Name, otherAfter.Name); // "other" ficou intacta
    }

    [Fact]
    public async Task Put_Missing_Returns404()
    {
        var response = await _client.PutAsJsonAsync($"{Url}/999999999", new { name = UniqueName() });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Put_NameOfAnotherCategory_Returns409()
    {
        var first = await CreateAsync();
        var second = await CreateAsync();

        var response = await _client.PutAsJsonAsync($"{Url}/{second.Id}", new { name = first.Name });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    // ---------- DELETE ----------

    [Fact]
    public async Task Delete_Existing_Returns200AndRemoves()
    {
        var created = await CreateAsync();

        var response = await _client.DeleteAsync($"{Url}/{created.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{Url}/{created.Id}")).StatusCode);
    }

    [Fact]
    public async Task Delete_Missing_Returns404()
    {
        var response = await _client.DeleteAsync($"{Url}/999999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
