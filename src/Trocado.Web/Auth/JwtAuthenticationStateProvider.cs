using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Trocado.Core.Responses.Account;

namespace Trocado.Web.Auth;

// A peça que responde, para o Blazor inteiro, "quem está logado?". O <AuthorizeView>, o
// [Authorize] das páginas e o menu perguntam para ela.
//
// Registrada como SINGLETON (ver Program.cs): o AuthHeaderHandler do HttpClient vive em outro
// "escopo" de DI; se cada um tivesse a sua instância, o logout feito por ele não chegaria na tela.
public class JwtAuthenticationStateProvider(ITokenStorage storage, TokenRefresher refresher, TimeProvider timeProvider)
    : AuthenticationStateProvider
{
    private static readonly AuthenticationState Anonymous = new(new ClaimsPrincipal(new ClaimsIdentity()));

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        var token = await storage.GetAsync();
        var claims = string.IsNullOrWhiteSpace(token) ? [] : JwtParser.ReadClaims(token);

        // Access token vencido (o normal ao abrir o app depois de 15 min): renova com o refresh
        // token em vez de mandar para o login. Só cai no login se a sessão acabou de verdade.
        if (!IsValid(claims))
        {
            switch (await refresher.RefreshAsync())
            {
                case RefreshOutcome.Refreshed:
                    claims = JwtParser.ReadClaims((await storage.GetAsync())!);
                    break;

                case RefreshOutcome.Unavailable when claims.Count > 0:
                    // Api fora do ar: mantém a pessoa na tela (as chamadas mostram "sem conexão")
                    // em vez de jogar no login e perder a sessão por causa de uma queda
                    break;

                default:
                    await storage.RemoveAsync();
                    return Anonymous;
            }
        }

        // "jwt" = authenticationType; sem ele, o .NET considera a identidade NÃO autenticada
        var identity = new ClaimsIdentity(claims, authenticationType: "jwt", nameType: "email", roleType: "role");
        return new AuthenticationState(new ClaimsPrincipal(identity));
    }

    public async Task LoginAsync(TokenResponse tokens)
    {
        await storage.SetAsync(tokens.AccessToken, tokens.RefreshToken);

        // Calcula o estado ANTES e avisa com uma Task JÁ TERMINADA. Com uma Task em andamento,
        // o AuthorizeRouteView mostra o "carregando" no lugar da página, DESTRÓI a página atual
        // e a recria em seguida; a tela de confirmar e-mail rodava o OnInitializedAsync de novo,
        // confirmava de novo, logava de novo... em loop, até o rate limiting da Api dar 429.
        var state = await GetAuthenticationStateAsync();
        NotifyAuthenticationStateChanged(Task.FromResult(state)); // a tela inteira se atualiza
    }

    // Botão Sair: revoga a sessão na Api (o refresh token deixa de valer) e limpa o navegador
    public async Task LogoutAsync()
    {
        await refresher.RevokeAsync();
        await EndSessionAsync();
    }

    // A sessão já acabou (a Api recusou a renovação): só limpa o navegador e volta para o login
    public async Task EndSessionAsync()
    {
        await storage.RemoveAsync();
        NotifyAuthenticationStateChanged(Task.FromResult(Anonymous));
    }

    private bool IsValid(IReadOnlyList<Claim> claims)
        => claims.Count > 0
           && JwtParser.ReadExpiration(claims) is { } expiresAt
           && expiresAt > timeProvider.GetUtcNow();
}
