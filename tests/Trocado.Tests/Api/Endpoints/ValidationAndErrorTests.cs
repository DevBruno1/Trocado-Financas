using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Trocado.Core.Enums;
using Trocado.Core.Handlers;
using Trocado.Core.Models;
using Trocado.Core.Requests.Categories;
using Trocado.Core.Responses;

namespace Trocado.Tests.Api.Endpoints;

[Collection("Postgres")]
public class ValidationAndErrorTests(PostgresFixture db) : IAsyncLifetime
{
    private const string Url = "/v1/categories";
    private HttpClient _client = null!;

    // Logado: sem token, o 401 viria ANTES da validação e estes testes nem chegariam nela
    public async Task InitializeAsync() => _client = await db.Api.CreateAuthenticatedClientAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    // ---------- AddValidation: DataAnnotations rodando na Api ----------

    public static TheoryData<object> InvalidCreateBodies => new()
    {
        new { name = "", type = ETransactionType.Expense },                         // nome vazio
        new { name = "A", type = ETransactionType.Expense },                        // curto demais
        new { name = new string('a', 51), type = ETransactionType.Expense },        // longo demais
        new { name = "Mercado válido", type = 0 },                                  // tipo não escolhido
        new { name = "Mercado válido", type = ETransactionType.Expense, monthlyLimit = 0 }, // limite zero
    };

    [Theory]
    [MemberData(nameof(InvalidCreateBodies))]
    public async Task Post_InvalidRequest_Returns400(object body)
    {
        var response = await _client.PostAsJsonAsync(Url, body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Post_EmptyName_IsNotSaved()
    {
        var client = _client;

        await client.PostAsJsonAsync(Url, new { name = "", type = ETransactionType.Expense });

        var all = await client.GetFromJsonAsync<Response<List<Category>>>(Url);
        Assert.DoesNotContain(all!.Data!, c => c.Name == "");
    }

    [Fact]
    public async Task Post_EmptyName_ReturnsTheMessageFromTheRequest()
    {
        var response = await _client.PostAsJsonAsync(Url, new { name = "", type = ETransactionType.Expense });

        // As mensagens das DataAnnotations do Core chegam ao cliente
        Assert.Contains("O nome da categoria é obrigatório.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Put_InvalidRequest_Returns400()
    {
        var response = await _client.PutAsJsonAsync($"{Url}/1", new { name = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Post_MalformedJson_Returns400_NotA500()
    {
        // O ASP.NET não consegue nem ler o corpo: erro de quem chamou, não do servidor
        var content = new StringContent("{ \"name\": ", System.Text.Encoding.UTF8, "application/json");

        var response = await _client.PostAsync(Url, content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Requisição inválida. Confira os dados enviados.", await response.Content.ReadAsStringAsync());
    }

    // ---------- GlobalExceptionHandler: erro inesperado ----------

    [Fact]
    public async Task UnexpectedError_Returns500WithGenericMessage_AndDoesNotLeakDetails()
    {
        // Troca o handler real por um que explode, simulando "banco fora do ar"
        await using var factory = db.Api.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.AddScoped<ICategoryHandler, ExplodingCategoryHandler>()));

        var response = await (await factory.CreateAuthenticatedClientAsync()).GetAsync(Url);
        var text = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Contains("Ocorreu um erro inesperado. Tente novamente.", text);
        Assert.DoesNotContain(ExplodingCategoryHandler.SecretDetail, text); // nada da exceção vaza
        Assert.DoesNotContain("at Trocado", text);                          // nem stack trace
    }

    private class ExplodingCategoryHandler : ICategoryHandler
    {
        public const string SecretDetail = "Host=db-prod;Password=segredo";

        private static Exception Boom() => new InvalidOperationException($"Falha ao conectar: {SecretDetail}");

        public Task<Response<Category?>> CreateAsync(CreateCategoryRequest request) => throw Boom();
        public Task<Response<Category?>> GetByIdAsync(GetCategoryByIdRequest request) => throw Boom();
        public Task<Response<List<Category>>> GetAllAsync(GetAllCategoriesRequest request) => throw Boom();
        public Task<Response<Category?>> UpdateAsync(UpdateCategoryRequest request) => throw Boom();
        public Task<Response<Category?>> DeleteAsync(DeleteCategoryRequest request) => throw Boom();
    }
}
