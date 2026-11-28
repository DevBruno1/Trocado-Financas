using Microsoft.JSInterop;

namespace Trocado.Web.Auth;

// localStorage: o token sobrevive a um F5 e a fechar a aba (o usuário não precisa logar de novo).
// O custo: um script malicioso rodando na página (XSS) conseguiria ler o token. O Blazor escapa
// todo texto exibido, o que reduz esse risco; o token também expira em 60 minutos.
// Alternativa mais segura (v2): cookie HttpOnly emitido pela Api, que o JavaScript não lê.
public class LocalStorageTokenStorage(IJSRuntime js) : ITokenStorage
{
    private const string Key = "trocado.token";

    public ValueTask<string?> GetAsync() => js.InvokeAsync<string?>("localStorage.getItem", Key);
    public ValueTask SetAsync(string token) => js.InvokeVoidAsync("localStorage.setItem", Key, token);
    public ValueTask RemoveAsync() => js.InvokeVoidAsync("localStorage.removeItem", Key);
}
