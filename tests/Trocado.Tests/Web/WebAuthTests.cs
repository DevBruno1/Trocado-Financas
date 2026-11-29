using System.Net;
using System.Text;
using Microsoft.Extensions.Options;
using Trocado.Api.Auth;
using Trocado.Api.Data.Identity;
using Trocado.Core.Responses.Account;
using Trocado.Tests.Api;
using Trocado.Web.Auth;
using Trocado.Web.Shared;

namespace Trocado.Tests.Web;

// A lógica de autenticação do Blazor é C# puro: dá para testar sem navegador.
// Os tokens são gerados pelo TokenService DA API, então o teste também garante que o
// Blazor entende exatamente o formato que a Api emite.

internal class InMemoryTokenStorage(string? token = null, string? refreshToken = null) : ITokenStorage
{
    public string? Token { get; private set; } = token;
    public string? RefreshToken { get; set; } = refreshToken;
    public ValueTask<string?> GetAsync() => ValueTask.FromResult(Token);
    public ValueTask<string?> GetRefreshAsync() => ValueTask.FromResult(RefreshToken);

    public ValueTask SetAsync(string accessToken, string refreshToken)
    {
        (Token, RefreshToken) = (accessToken, refreshToken);
        return ValueTask.CompletedTask;
    }

    public ValueTask RemoveAsync()
    {
        (Token, RefreshToken) = (null, null);
        return ValueTask.CompletedTask;
    }
}

internal class FixedClock(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}

internal static class Tokens
{
    public static string ForUser(string email, DateTimeOffset issuedAt, Guid? id = null)
        => new TokenService(Options.Create(new JwtOptions
            {
                Key = ApiFactory.TestJwtKey, Issuer = "trocado-api", Audience = "trocado-web", ExpirationMinutes = 60,
            }), new FixedClock(issuedAt))
            .CreateToken(new User { Id = id ?? Guid.NewGuid(), Email = email }).AccessToken;
}

// A parte da Api que o TokenRefresher chama (v1/account/refresh e /logout), falsa.
// RefreshStatus: 200 devolve um par novo; 401 = sessão acabou; null = Api fora do ar.
internal class FakeAuthApi : HttpMessageHandler, IHttpClientFactory
{
    public HttpStatusCode? RefreshStatus { get; set; } = HttpStatusCode.OK;
    public string NewAccessToken { get; set; } = Tokens.ForUser("ana@teste.com", DateTimeOffset.UtcNow);
    public string NewRefreshToken { get; set; } = "refresh-novo";
    public List<(string Path, string Body)> Calls { get; } = [];

    public HttpClient CreateClient(string name) => new(this, disposeHandler: false) { BaseAddress = new Uri("http://api/") };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct);
        lock (Calls) Calls.Add((request.RequestUri!.AbsolutePath, body));
        await Task.Delay(10, ct); // como a rede: dá tempo de outras chamadas chegarem juntas

        if (request.RequestUri.AbsolutePath.EndsWith("/logout"))
            return Json(HttpStatusCode.OK, """{"data":null,"statusCode":200}""");

        return RefreshStatus switch
        {
            null => throw new HttpRequestException("offline"),
            HttpStatusCode.OK => Json(HttpStatusCode.OK,
                $$"""{"data":{"accessToken":"{{NewAccessToken}}","refreshToken":"{{NewRefreshToken}}"},"statusCode":200}"""),
            var status => Json(status.Value, $$"""{"data":null,"statusCode":{{(int)status}},"message":"Sua sessão expirou."}"""),
        };
    }

    public int RefreshCalls => Calls.Count(c => c.Path.EndsWith("/refresh"));

    private static HttpResponseMessage Json(HttpStatusCode status, string json)
        => new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
}

public class JwtParserTests
{
    [Fact]
    public void ReadsTheClaimsTheApiPutsInTheToken()
    {
        var id = Guid.NewGuid();
        var issuedAt = new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

        var claims = JwtParser.ReadClaims(Tokens.ForUser("ana@teste.com", issuedAt, id));

        Assert.Equal(id.ToString(), claims.Single(c => c.Type == "sub").Value);
        Assert.Equal("ana@teste.com", claims.Single(c => c.Type == "email").Value);
        Assert.Equal(issuedAt.AddMinutes(60), JwtParser.ReadExpiration(claims));
    }

    [Theory]
    [InlineData("")]
    [InlineData("nao-e-um-token")]
    [InlineData("a.b")]
    [InlineData("a.%%%invalido%%%.c")]
    public void GarbageToken_GivesNoClaims_InsteadOfCrashing(string token)
    {
        Assert.Empty(JwtParser.ReadClaims(token));
    }
}

public class JwtAuthenticationStateProviderTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    private static JwtAuthenticationStateProvider Build(ITokenStorage storage, FakeAuthApi? api = null)
        => new(storage, new TokenRefresher(storage, api ?? new FakeAuthApi()), new FixedClock(Now));

    [Fact]
    public async Task WithoutToken_IsAnonymous()
    {
        var state = await Build(new InMemoryTokenStorage()).GetAuthenticationStateAsync();

        Assert.False(state.User.Identity!.IsAuthenticated);
    }

    [Fact]
    public async Task WithValidToken_IsAuthenticated_AndNameIsTheEmail()
    {
        var storage = new InMemoryTokenStorage(Tokens.ForUser("ana@teste.com", Now.AddMinutes(-10)), "refresh");

        var state = await Build(storage).GetAuthenticationStateAsync();

        Assert.True(state.User.Identity!.IsAuthenticated);
        Assert.Equal("ana@teste.com", state.User.Identity.Name); // é o que aparece na barra do topo
    }

    [Fact]
    public async Task WithExpiredToken_RenewsWithTheRefreshToken_AndStaysLoggedIn()
    {
        // Abriu o app 2 horas depois: o access token venceu, mas a sessão (o refresh token) não
        var storage = new InMemoryTokenStorage(Tokens.ForUser("ana@teste.com", Now.AddHours(-2)), "refresh-antigo");
        var api = new FakeAuthApi();

        var state = await Build(storage, api).GetAuthenticationStateAsync();

        Assert.True(state.User.Identity!.IsAuthenticated);
        Assert.Equal(api.NewAccessToken, storage.Token);
        Assert.Equal("refresh-novo", storage.RefreshToken);
        Assert.Contains("refresh-antigo", api.Calls.Single().Body);
    }

    [Fact]
    public async Task WithExpiredToken_AndSessionEnded_IsAnonymous_AndTheTokensAreRemoved()
    {
        var storage = new InMemoryTokenStorage(Tokens.ForUser("ana@teste.com", Now.AddHours(-2)), "refresh-revogado");

        var state = await Build(storage, new FakeAuthApi { RefreshStatus = HttpStatusCode.Unauthorized })
            .GetAuthenticationStateAsync();

        Assert.False(state.User.Identity!.IsAuthenticated);
        Assert.Null(storage.Token);
        Assert.Null(storage.RefreshToken);
    }

    [Fact]
    public async Task WithExpiredToken_AndApiOffline_KeepsTheSession()
    {
        // Uma queda da Api não pode jogar a pessoa para o login e apagar a sessão
        var expired = Tokens.ForUser("ana@teste.com", Now.AddHours(-2));
        var storage = new InMemoryTokenStorage(expired, "refresh");

        var state = await Build(storage, new FakeAuthApi { RefreshStatus = null }).GetAuthenticationStateAsync();

        Assert.True(state.User.Identity!.IsAuthenticated);
        Assert.Equal(expired, storage.Token);
        Assert.Equal("refresh", storage.RefreshToken);
    }

    [Fact]
    public async Task WithCorruptedToken_AndNoRefreshToken_IsAnonymous_AndTheTokenIsRemoved()
    {
        var storage = new InMemoryTokenStorage("lixo.no.localStorage");

        Assert.False((await Build(storage).GetAuthenticationStateAsync()).User.Identity!.IsAuthenticated);
        Assert.Null(storage.Token);
    }

    // Como o localStorage de verdade: a leitura passa pelo JavaScript e NÃO volta na hora
    private class SlowTokenStorage : ITokenStorage
    {
        private string? _token;
        private string? _refresh;
        public async ValueTask<string?> GetAsync() { await Task.Delay(20); return _token; }
        public async ValueTask<string?> GetRefreshAsync() { await Task.Delay(20); return _refresh; }
        public ValueTask SetAsync(string accessToken, string refreshToken) { (_token, _refresh) = (accessToken, refreshToken); return ValueTask.CompletedTask; }
        public ValueTask RemoveAsync() { (_token, _refresh) = (null, null); return ValueTask.CompletedTask; }
    }

    [Fact]
    public async Task Login_NotifiesWithAnAlreadyFinishedState()
    {
        // O bug do loop na confirmação de e-mail: com um estado "em andamento", o AuthorizeRouteView
        // destruía e recriava a página, que confirmava de novo, logava de novo... até dar 429.
        var provider = Build(new SlowTokenStorage());
        Task<Microsoft.AspNetCore.Components.Authorization.AuthenticationState>? notified = null;
        provider.AuthenticationStateChanged += task => notified = task;

        await provider.LoginAsync(new TokenResponse { AccessToken = Tokens.ForUser("ana@teste.com", Now), RefreshToken = "r" });

        Assert.NotNull(notified);
        Assert.True(notified.IsCompletedSuccessfully);
        Assert.True((await notified).User.Identity!.IsAuthenticated);
    }

    [Fact]
    public async Task LoginAndLogout_StoreAndClearBothTokens_RevokeOnTheApi_AndNotifyTheScreen()
    {
        var storage = new InMemoryTokenStorage();
        var api = new FakeAuthApi();
        var provider = Build(storage, api);
        var notifications = 0;
        provider.AuthenticationStateChanged += _ => notifications++;

        await provider.LoginAsync(new TokenResponse { AccessToken = Tokens.ForUser("ana@teste.com", Now), RefreshToken = "r1" });
        Assert.Equal("r1", storage.RefreshToken);

        await provider.LogoutAsync();

        Assert.Null(storage.Token);
        Assert.Null(storage.RefreshToken);
        var logout = Assert.Single(api.Calls);
        Assert.EndsWith("/v1/account/logout", logout.Path); // a sessão também cai na Api
        Assert.Contains("r1", logout.Body);
        Assert.Equal(2, notifications); // a tela é avisada nas duas mudanças
    }
}

public class AuthHeaderHandlerTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    // "Api falsa": 401 para qualquer token que não seja o aceito; guarda o que recebeu
    private class FakeApi(HttpStatusCode status, string? acceptedToken = null) : HttpMessageHandler
    {
        public List<(string? Token, string? Body)> Received { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var token = request.Headers.Authorization?.Parameter;
            var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
            lock (Received) Received.Add((token, body));

            var accepted = acceptedToken is null || token == acceptedToken;
            return new HttpResponseMessage(accepted ? status : HttpStatusCode.Unauthorized);
        }
    }

    private static (HttpClient Client, FakeApi Api, InMemoryTokenStorage Storage, FakeAuthApi Auth) Build(
        string? token, HttpStatusCode status, string? acceptedToken = null, FakeAuthApi? auth = null)
    {
        auth ??= new FakeAuthApi();
        var storage = new InMemoryTokenStorage(token, token is null ? null : "refresh-antigo");
        var refresher = new TokenRefresher(storage, auth);
        var provider = new JwtAuthenticationStateProvider(storage, refresher, TimeProvider.System);
        var api = new FakeApi(status, acceptedToken);
        var handler = new AuthHeaderHandler(storage, refresher, provider, TimeProvider.System) { InnerHandler = api };
        return (new HttpClient(handler) { BaseAddress = new Uri("http://api/") }, api, storage, auth);
    }

    [Fact]
    public async Task AddsTheBearerToken_ToEveryRequest()
    {
        var token = Tokens.ForUser("ana@teste.com", Now);
        var (client, api, _, _) = Build(token, HttpStatusCode.OK);

        await client.GetAsync("v1/categories");

        Assert.Equal(token, api.Received.Single().Token);
    }

    [Fact]
    public async Task WithoutToken_SendsNoAuthorizationHeader()
    {
        var (client, api, _, auth) = Build(null, HttpStatusCode.OK);

        await client.PostAsync("v1/account/login", null);

        Assert.Null(api.Received.Single().Token);
        Assert.Equal(0, auth.RefreshCalls);
    }

    [Fact]
    public async Task Api401_RenewsTheToken_AndRepeatsTheRequest_WithTheSameBody()
    {
        // O access token foi recusado: a tela nem percebe, a chamada é repetida com o token novo
        var auth = new FakeAuthApi();
        var (client, api, storage, _) = Build(Tokens.ForUser("ana@teste.com", Now), HttpStatusCode.Created,
            acceptedToken: auth.NewAccessToken, auth: auth);

        var response = await client.PostAsync("v1/categories",
            new StringContent("""{"name":"Mercado"}""", Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(2, api.Received.Count);
        Assert.Equal(auth.NewAccessToken, api.Received[1].Token);
        Assert.Equal("""{"name":"Mercado"}""", api.Received[1].Body);
        Assert.Equal("refresh-novo", storage.RefreshToken);
    }

    [Fact]
    public async Task Api401_AndTheSessionEnded_LogsOut()
    {
        var (client, _, storage, _) = Build(Tokens.ForUser("ana@teste.com", Now), HttpStatusCode.Unauthorized,
            auth: new FakeAuthApi { RefreshStatus = HttpStatusCode.Unauthorized });

        var response = await client.GetAsync("v1/categories");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(storage.Token);
        Assert.Null(storage.RefreshToken);
    }

    [Fact]
    public async Task Api401_AndRefreshUnavailable_KeepsTheTokens()
    {
        // 429 na renovação (ou Api caindo): não é motivo para apagar a sessão
        var token = Tokens.ForUser("ana@teste.com", Now);
        var (client, _, storage, _) = Build(token, HttpStatusCode.Unauthorized,
            auth: new FakeAuthApi { RefreshStatus = HttpStatusCode.TooManyRequests });

        await client.GetAsync("v1/categories");

        Assert.Equal(token, storage.Token);
    }

    [Fact]
    public async Task TokenAboutToExpire_IsRenewedBeforeTheRequest()
    {
        // Emitido há 59 min 50 s (vale 60): vence em 10 s, então renova antes, sem passar por um 401
        var (client, api, _, auth) = Build(Tokens.ForUser("ana@teste.com", Now.AddMinutes(-60).AddSeconds(10)),
            HttpStatusCode.OK);

        await client.GetAsync("v1/categories");

        Assert.Equal(auth.NewAccessToken, api.Received.Single().Token);
        Assert.Equal(1, auth.RefreshCalls);
    }

    [Fact]
    public async Task ParallelRequests_With401_ShareASingleRenewal()
    {
        // O painel faz duas chamadas juntas. Duas renovações com o mesmo refresh token fariam
        // a segunda parecer roubo na Api (reuso) e derrubariam a sessão.
        var auth = new FakeAuthApi();
        var (client, api, _, _) = Build(Tokens.ForUser("ana@teste.com", Now), HttpStatusCode.OK,
            acceptedToken: auth.NewAccessToken, auth: auth);

        var responses = await Task.WhenAll(client.GetAsync("v1/summary"), client.GetAsync("v1/summary/history"));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Equal(1, auth.RefreshCalls);
    }

    [Fact]
    public async Task OtherErrors_DoNotRenewNorLogOut()
    {
        var token = Tokens.ForUser("ana@teste.com", Now);
        var (client, _, storage, auth) = Build(token, HttpStatusCode.InternalServerError);

        await client.GetAsync("v1/categories");

        Assert.Equal(token, storage.Token);
        Assert.Equal(0, auth.RefreshCalls);
    }
}

public class ReturnUrlTests
{
    [Theory]
    [InlineData("/categorias", "/categorias")]
    [InlineData("/lancamentos?pagina=2", "/lancamentos?pagina=2")]
    [InlineData(null, "/")]
    [InlineData("", "/")]
    [InlineData("https://site-falso.com", "/")]   // open redirect
    [InlineData("//site-falso.com", "/")]         // outro domínio sem o "https:"
    [InlineData("/\\site-falso.com", "/")]        // variação aceita por alguns navegadores
    [InlineData("/login?returnUrl=/x", "/")]      // não volta para o próprio login
    public void OnlyInternalPathsAreAccepted(string? returnUrl, string expected)
    {
        Assert.Equal(expected, ReturnUrl.Sanitize(returnUrl));
    }
}
