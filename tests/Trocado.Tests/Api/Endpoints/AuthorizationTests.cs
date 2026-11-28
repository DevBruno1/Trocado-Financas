using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Options;
using Trocado.Api.Auth;
using Trocado.Api.Data.Identity;
using Trocado.Core.Enums;
using Trocado.Core.Models;
using Trocado.Core.Responses;

namespace Trocado.Tests.Api.Endpoints;

// "Quem pode entrar" e "quem vê o quê", agora que o dono vem do token
[Collection("Postgres")]
public class AuthorizationTests(PostgresFixture db)
{
    public static TheoryData<string, string> ProtectedEndpoints => new()
    {
        { "GET", "/v1/categories" },
        { "POST", "/v1/categories" },
        { "GET", "/v1/transactions" },
        { "DELETE", "/v1/transactions/1" },
        { "GET", "/v1/goals" },
        { "POST", "/v1/goals/1/contributions" },
    };

    [Theory]
    [MemberData(nameof(ProtectedEndpoints))]
    public async Task WithoutToken_Returns401_InTheStandardEnvelope(string method, string url)
    {
        var response = await db.Api.CreateClient().SendAsync(new HttpRequestMessage(new HttpMethod(method), url));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Faça login para continuar.",
            (await response.Content.ReadFromJsonAsync<Response<object>>())!.Message);
    }

    [Fact]
    public async Task GarbageToken_Returns401()
    {
        var client = db.Api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "isto.nao.e-um-token");

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/v1/categories")).StatusCode);
    }

    // Monta um token "por fora" da Api, para simular ataques e expiração
    private static string Token(Guid userId, string key = ApiFactory.TestJwtKey,
        string issuer = "trocado-api", DateTimeOffset? now = null)
    {
        var options = Options.Create(new JwtOptions
        {
            Key = key, Issuer = issuer, Audience = "trocado-web", ExpirationMinutes = 60,
        });
        var clock = new FixedTimeProvider(now ?? DateTimeOffset.UtcNow);
        return new TokenService(options, clock)
            .CreateToken(new User { Id = userId, Email = "x@teste.com" }).AccessToken;
    }

    private HttpClient ClientWith(string token)
    {
        var client = db.Api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    [Fact]
    public async Task TokenSignedWithAnotherKey_Returns401()
    {
        // O ataque clássico: forjar um token com o Id de outra pessoa. Sem a Key, a assinatura não bate.
        var forged = Token(Guid.NewGuid(), key: "uma-chave-que-o-atacante-inventou-123456");

        Assert.Equal(HttpStatusCode.Unauthorized, (await ClientWith(forged).GetAsync("/v1/categories")).StatusCode);
    }

    [Fact]
    public async Task TokenFromAnotherIssuer_Returns401()
    {
        var token = Token(Guid.NewGuid(), issuer: "outra-api");

        Assert.Equal(HttpStatusCode.Unauthorized, (await ClientWith(token).GetAsync("/v1/categories")).StatusCode);
    }

    [Fact]
    public async Task ExpiredToken_Returns401()
    {
        // Emitido há 2 horas, valendo 60 minutos: venceu há 1 hora
        var expired = Token(Guid.NewGuid(), now: DateTimeOffset.UtcNow.AddHours(-2));

        Assert.Equal(HttpStatusCode.Unauthorized, (await ClientWith(expired).GetAsync("/v1/categories")).StatusCode);
    }

    [Fact]
    public async Task TokenWithValidSignature_IsAccepted()
    {
        // Controle dos testes acima: o mesmo tipo de token, mas certo, funciona
        var valid = Token(Guid.NewGuid());

        Assert.Equal(HttpStatusCode.OK, (await ClientWith(valid).GetAsync("/v1/categories")).StatusCode);
    }

    [Fact]
    public async Task UsersDoNotSeeEachOthersData()
    {
        // O teste de IDOR mais importante do projeto: agora com DOIS usuários de verdade
        var ana = await db.Api.CreateAuthenticatedClientAsync();
        var bia = await db.Api.CreateAuthenticatedClientAsync();

        var created = await ana.PostAsJsonAsync("/v1/categories", new { name = "Da Ana", type = ETransactionType.Expense });
        var category = (await created.Content.ReadFromJsonAsync<Response<Category?>>())!.Data!;

        // A Bia não acha, não lista, não altera e não apaga a categoria da Ana
        Assert.Equal(HttpStatusCode.NotFound, (await bia.GetAsync($"/v1/categories/{category.Id}")).StatusCode);
        var biasList = await bia.GetFromJsonAsync<Response<List<Category>>>("/v1/categories");
        Assert.DoesNotContain(biasList!.Data!, c => c.Id == category.Id);
        Assert.Equal(HttpStatusCode.NotFound,
            (await bia.PutAsJsonAsync($"/v1/categories/{category.Id}", new { name = "Roubada" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bia.DeleteAsync($"/v1/categories/{category.Id}")).StatusCode);

        // E a Ana continua vendo a dela, intacta
        var anas = await ana.GetFromJsonAsync<Response<Category?>>($"/v1/categories/{category.Id}");
        Assert.Equal("Da Ana", anas!.Data!.Name);
    }

    private class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
