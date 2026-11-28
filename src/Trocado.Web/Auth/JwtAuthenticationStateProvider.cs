using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;

namespace Trocado.Web.Auth;

// A peça que responde, para o Blazor inteiro, "quem está logado?". O <AuthorizeView>, o
// [Authorize] das páginas e o menu perguntam para ela.
//
// Registrada como SINGLETON (ver Program.cs): o AuthHeaderHandler do HttpClient vive em outro
// "escopo" de DI; se cada um tivesse a sua instância, o logout feito por ele não chegaria na tela.
public class JwtAuthenticationStateProvider(ITokenStorage storage, TimeProvider timeProvider)
    : AuthenticationStateProvider
{
    private static readonly AuthenticationState Anonymous = new(new ClaimsPrincipal(new ClaimsIdentity()));

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        var token = await storage.GetAsync();
        if (string.IsNullOrWhiteSpace(token))
            return Anonymous;

        var claims = JwtParser.ReadClaims(token);
        var expiresAt = JwtParser.ReadExpiration(claims);

        // Token corrompido ou vencido: limpa e trata como "não logado" (evita a tela piscar
        // como logada e só depois cair no 401 da primeira chamada)
        if (claims.Count == 0 || expiresAt is null || expiresAt <= timeProvider.GetUtcNow())
        {
            await storage.RemoveAsync();
            return Anonymous;
        }

        // "jwt" = authenticationType; sem ele, o .NET considera a identidade NÃO autenticada
        var identity = new ClaimsIdentity(claims, authenticationType: "jwt", nameType: "email", roleType: "role");
        return new AuthenticationState(new ClaimsPrincipal(identity));
    }

    public async Task LoginAsync(string token)
    {
        await storage.SetAsync(token);

        // Calcula o estado ANTES e avisa com uma Task JÁ TERMINADA. Com uma Task em andamento,
        // o AuthorizeRouteView mostra o "carregando" no lugar da página, DESTRÓI a página atual
        // e a recria em seguida; a tela de confirmar e-mail rodava o OnInitializedAsync de novo,
        // confirmava de novo, logava de novo... em loop, até o rate limiting da Api dar 429.
        var state = await GetAuthenticationStateAsync();
        NotifyAuthenticationStateChanged(Task.FromResult(state)); // a tela inteira se atualiza
    }

    public async Task LogoutAsync()
    {
        await storage.RemoveAsync();
        NotifyAuthenticationStateChanged(Task.FromResult(Anonymous));
    }
}
