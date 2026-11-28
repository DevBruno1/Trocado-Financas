using System.Net;
using System.Text;
using Trocado.Web.Handlers;

namespace Trocado.Tests.Web;

// O ApiClient precisa transformar os 3 formatos de resposta da Api num Response<T>, sem nunca
// jogar exceção na tela. Aqui a "Api" é falsa e devolve exatamente o formato de cada caso.
public class ApiClientTests
{
    private class FakeApi(Func<HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            => Task.FromResult(respond());
    }

    private class OfflineApi : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            => throw new HttpRequestException("Connection refused");
    }

    private static ApiClient Client(HttpMessageHandler handler)
        => new(new HttpClient(handler) { BaseAddress = new Uri("http://api/") });

    private static HttpResponseMessage Json(HttpStatusCode status, string json, string mediaType = "application/json")
        => new(status) { Content = new StringContent(json, Encoding.UTF8, mediaType) };

    [Fact]
    public async Task Envelope_IsReadAsIs()
    {
        var api = Client(new FakeApi(() => Json(HttpStatusCode.Conflict,
            """{"data":null,"message":"Este e-mail já está cadastrado.","statusCode":409}""")));

        var result = await api.PostAsync<object>("v1/account/register", new { });

        Assert.Equal(409, result.StatusCode);
        Assert.False(result.IsSuccess);
        Assert.Equal("Este e-mail já está cadastrado.", result.Message);
    }

    [Fact]
    public async Task Success_ReturnsTheData()
    {
        var api = Client(new FakeApi(() => Json(HttpStatusCode.OK,
            """{"data":{"accessToken":"abc"},"message":null,"statusCode":200}""")));

        var result = await api.PostAsync<Trocado.Core.Responses.Account.TokenResponse?>("v1/account/login", new { });

        Assert.True(result.IsSuccess);
        Assert.Equal("abc", result.Data!.AccessToken);
    }

    [Fact]
    public async Task ValidationProblem_BecomesOneReadableMessage()
    {
        // O 400 do AddValidation NÃO vem no envelope: vem como ValidationProblem
        var api = Client(new FakeApi(() => Json(HttpStatusCode.BadRequest,
            """{"title":"One or more validation errors occurred.","errors":{"Email":["Informe o e-mail."],"Password":["Informe a senha."]}}""",
            "application/problem+json")));

        var result = await api.PostAsync<object>("v1/account/login", new { });

        Assert.Equal(400, result.StatusCode);
        Assert.Equal("Informe o e-mail. Informe a senha.", result.Message);
    }

    [Fact]
    public async Task ApiOffline_ReturnsAFriendlyMessage_InsteadOfAnException()
    {
        var result = await Client(new OfflineApi()).GetAsync<object>("v1/categories");

        Assert.Equal(503, result.StatusCode);
        Assert.StartsWith("Não foi possível conectar ao servidor.", result.Message);
    }

    // Base do aviso "acordando o servidor"
    [Theory]
    [InlineData(HttpStatusCode.OK, true)]
    [InlineData(HttpStatusCode.ServiceUnavailable, false)] // /health com o banco fora do ar
    public async Task IsHealthy_FollowsTheHealthEndpoint(HttpStatusCode status, bool expected)
    {
        var api = Client(new FakeApi(() => new HttpResponseMessage(status)));

        Assert.Equal(expected, await api.IsHealthyAsync());
    }

    [Fact]
    public async Task IsHealthy_ApiOffline_IsFalse_NotAnException()
    {
        Assert.False(await Client(new OfflineApi()).IsHealthyAsync());
    }

    [Fact]
    public async Task UnexpectedBody_ReturnsTheGenericMessage()
    {
        var api = Client(new FakeApi(() => Json(HttpStatusCode.BadGateway, "<html>502 Bad Gateway</html>", "text/html")));

        var result = await api.GetAsync<object>("v1/categories");

        Assert.Equal(502, result.StatusCode);
        Assert.Equal("Ocorreu um erro inesperado. Tente novamente.", result.Message);
    }
}
