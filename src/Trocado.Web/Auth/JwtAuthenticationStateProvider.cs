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
        NotifyAuthenticationStateChanged(GetAuthenticationStateAsync()); // a tela inteira se atualiza
    }

    public async Task LogoutAsync()
    {
        await storage.RemoveAsync();
        NotifyAuthenticationStateChanged(Task.FromResult(Anonymous));
    }
}
