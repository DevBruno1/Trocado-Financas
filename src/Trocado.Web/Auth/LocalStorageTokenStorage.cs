using Microsoft.JSInterop;

namespace Trocado.Web.Auth;

// localStorage: a sessão sobrevive a um F5 e a fechar a aba (o usuário não precisa logar de novo).
// O custo: um script malicioso rodando na página (XSS) conseguiria ler os tokens. O que limita o estrago:
// o Blazor escapa todo texto exibido; o access token vale 15 minutos; e o refresh token muda a cada
// uso, então uma cópia roubada é detectada assim que o dono renova (a sessão inteira cai).
// Por que não um cookie HttpOnly (que o JavaScript não lê)? O site e a Api ficam em domínios
// diferentes (pages.dev e onrender.com), e navegadores como o Safari bloqueiam cookie de outro domínio.
public class LocalStorageTokenStorage(IJSRuntime js) : ITokenStorage
{
    private const string AccessKey = "trocado.token";
    private const string RefreshKey = "trocado.refresh";

    public ValueTask<string?> GetAsync() => js.InvokeAsync<string?>("localStorage.getItem", AccessKey);
    public ValueTask<string?> GetRefreshAsync() => js.InvokeAsync<string?>("localStorage.getItem", RefreshKey);

    public async ValueTask SetAsync(string accessToken, string refreshToken)
    {
        await js.InvokeVoidAsync("localStorage.setItem", AccessKey, accessToken);
        await js.InvokeVoidAsync("localStorage.setItem", RefreshKey, refreshToken);
    }

    public async ValueTask RemoveAsync()
    {
        await js.InvokeVoidAsync("localStorage.removeItem", AccessKey);
        await js.InvokeVoidAsync("localStorage.removeItem", RefreshKey);
    }
}
