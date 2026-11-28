using System.Net;
using System.Text;
using Microsoft.Extensions.Options;
using Trocado.Api.Auth;
using Trocado.Api.Data.Identity;
using Trocado.Tests.Api;
using Trocado.Web.Auth;
using Trocado.Web.Shared;

namespace Trocado.Tests.Web;

// A lógica de autenticação do Blazor é C# puro: dá para testar sem navegador.
// Os tokens são gerados pelo TokenService DA API, então o teste também garante que o
// Blazor entende exatamente o formato que a Api emite.

internal class InMemoryTokenStorage(string? token = null) : ITokenStorage
{
    public string? Token { get; private set; } = token;
    public ValueTask<string?> GetAsync() => ValueTask.FromResult(Token);
    public ValueTask SetAsync(string token) { Token = token; return ValueTask.CompletedTask; }
    public ValueTask RemoveAsync() { Token = null; return ValueTask.CompletedTask; }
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
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task WithoutToken_IsAnonymous()
    {
        var provider = new JwtAuthenticationStateProvider(new InMemoryTokenStorage(), new FixedClock(Now));

        var state = await provider.GetAuthenticationStateAsync();

        Assert.False(state.User.Identity!.IsAuthenticated);
    }

    [Fact]
    public async Task WithValidToken_IsAuthenticated_AndNameIsTheEmail()
    {
        var storage = new InMemoryTokenStorage(Tokens.ForUser("ana@teste.com", Now.AddMinutes(-10)));
        var provider = new JwtAuthenticationStateProvider(storage, new FixedClock(Now));

        var state = await provider.GetAuthenticationStateAsync();

        Assert.True(state.User.Identity!.IsAuthenticated);
        Assert.Equal("ana@teste.com", state.User.Identity.Name); // é o que aparece na barra do topo
    }

    [Fact]
    public async Task WithExpiredToken_IsAnonymous_AndTheTokenIsRemoved()
    {
        // Emitido há 2h, vale 1h: a tela não deve fingir que está logada
        var storage = new InMemoryTokenStorage(Tokens.ForUser("ana@teste.com", Now.AddHours(-2)));
        var provider = new JwtAuthenticationStateProvider(storage, new FixedClock(Now));

        var state = await provider.GetAuthenticationStateAsync();

        Assert.False(state.User.Identity!.IsAuthenticated);
        Assert.Null(storage.Token);
    }

    [Fact]
    public async Task WithCorruptedToken_IsAnonymous_AndTheTokenIsRemoved()
    {
        var storage = new InMemoryTokenStorage("lixo.no.localStorage");
        var provider = new JwtAuthenticationStateProvider(storage, new FixedClock(Now));

        Assert.False((await provider.GetAuthenticationStateAsync()).User.Identity!.IsAuthenticated);
        Assert.Null(storage.Token);
    }

    // Como o localStorage de verdade: a leitura passa pelo JavaScript e NÃO volta na hora
    private class SlowTokenStorage : ITokenStorage
    {
        private string? _token;
        public async ValueTask<string?> GetAsync() { await Task.Delay(20); return _token; }
        public ValueTask SetAsync(string token) { _token = token; return ValueTask.CompletedTask; }
        public ValueTask RemoveAsync() { _token = null; return ValueTask.CompletedTask; }
    }

    [Fact]
    public async Task Login_NotifiesWithAnAlreadyFinishedState()
    {
        // O bug do loop na confirmação de e-mail: com um estado "em andamento", o AuthorizeRouteView
        // destruía e recriava a página, que confirmava de novo, logava de novo... até dar 429.
        var provider = new JwtAuthenticationStateProvider(new SlowTokenStorage(), new FixedClock(Now));
        Task<Microsoft.AspNetCore.Components.Authorization.AuthenticationState>? notified = null;
        provider.AuthenticationStateChanged += task => notified = task;

        await provider.LoginAsync(Tokens.ForUser("ana@teste.com", Now));

        Assert.NotNull(notified);
        Assert.True(notified.IsCompletedSuccessfully);
        Assert.True((await notified).User.Identity!.IsAuthenticated);
    }

    [Fact]
    public async Task LoginAndLogout_StoreAndClearTheToken_AndNotifyTheScreen()
    {
        var storage = new InMemoryTokenStorage();
        var provider = new JwtAuthenticationStateProvider(storage, new FixedClock(Now));
        var notifications = 0;
        provider.AuthenticationStateChanged += _ => notifications++;

        await provider.LoginAsync(Tokens.ForUser("ana@teste.com", Now));
        Assert.NotNull(storage.Token);

        await provider.LogoutAsync();
        Assert.Null(storage.Token);
        Assert.Equal(2, notifications); // a tela é avisada nas duas mudanças
    }
}

public class AuthHeaderHandlerTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    // "Api falsa": devolve o status pedido e guarda a requisição para o teste olhar
    private class FakeApi(HttpStatusCode status) : HttpMessageHandler
    {
        public HttpRequestMessage? Received { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Received = request;
            return Task.FromResult(new HttpResponseMessage(status));
        }
    }

    private static (HttpClient Client, FakeApi Api, InMemoryTokenStorage Storage) Build(string? token, HttpStatusCode status)
    {
        var storage = new InMemoryTokenStorage(token);
        var provider = new JwtAuthenticationStateProvider(storage, TimeProvider.System);
        var api = new FakeApi(status);
        var handler = new AuthHeaderHandler(storage, provider) { InnerHandler = api };
        return (new HttpClient(handler) { BaseAddress = new Uri("http://api/") }, api, storage);
    }

    [Fact]
    public async Task AddsTheBearerToken_ToEveryRequest()
    {
        var token = Tokens.ForUser("ana@teste.com", Now);
        var (client, api, _) = Build(token, HttpStatusCode.OK);

        await client.GetAsync("v1/categories");

        Assert.Equal("Bearer", api.Received!.Headers.Authorization!.Scheme);
        Assert.Equal(token, api.Received.Headers.Authorization.Parameter);
    }

    [Fact]
    public async Task WithoutToken_SendsNoAuthorizationHeader()
    {
        var (client, api, _) = Build(null, HttpStatusCode.OK);

        await client.PostAsync("v1/account/login", null);

        Assert.Null(api.Received!.Headers.Authorization);
    }

    [Fact]
    public async Task Api401_WithToken_LogsOut()
    {
        // Token vencido ou revogado: a Api recusa, e o Blazor desloga (o AuthorizeRouteView leva ao login)
        var (client, _, storage) = Build(Tokens.ForUser("ana@teste.com", Now), HttpStatusCode.Unauthorized);

        await client.GetAsync("v1/categories");

        Assert.Null(storage.Token);
    }

    [Fact]
    public async Task OtherErrors_DoNotLogOut()
    {
        var token = Tokens.ForUser("ana@teste.com", Now);
        var (client, _, storage) = Build(token, HttpStatusCode.InternalServerError);

        await client.GetAsync("v1/categories");

        Assert.Equal(token, storage.Token);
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
