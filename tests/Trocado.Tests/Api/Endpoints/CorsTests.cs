using Microsoft.AspNetCore.Hosting;

namespace Trocado.Tests.Api.Endpoints;

// CORS é o navegador perguntando à Api "posso?" (requisição OPTIONS, a "preflight")
// antes de mandar a chamada de verdade. A Api só diz "sim" para a origem do Blazor.
[Collection("Postgres")]
public class CorsTests(PostgresFixture db)
{
    private const string BlazorOrigin = "http://localhost:5116";

    private HttpClient ClientWithAllowedOrigin()
        => db.Api.WithWebHostBuilder(b => b.UseSetting("Cors:AllowedOrigins:0", BlazorOrigin)).CreateClient();

    private static HttpRequestMessage Preflight(string origin)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "/v1/categories");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");
        return request;
    }

    [Fact]
    public async Task BlazorOrigin_IsAllowed_WithTheAuthorizationHeader()
    {
        var response = await ClientWithAllowedOrigin().SendAsync(Preflight(BlazorOrigin));

        Assert.Equal(BlazorOrigin, response.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.Contains("authorization", response.Headers.GetValues("Access-Control-Allow-Headers").Single());
    }

    [Fact]
    public async Task AnyOtherOrigin_IsNotAllowed()
    {
        // Um site qualquer tentando usar a Api a partir do navegador de quem está logado
        var response = await ClientWithAllowedOrigin().SendAsync(Preflight("https://site-malicioso.com"));

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }
}
