using Microsoft.JSInterop;

namespace Trocado.Web.Theme;

public class LocalStorageThemeStorage(IJSRuntime js) : IThemeStorage
{
    // A mesma chave é lida pelo script do index.html, ANTES do Blazor carregar (evita o "flash" claro)
    private const string Key = "trocado.theme";

    public ValueTask<string?> GetAsync() => js.InvokeAsync<string?>("localStorage.getItem", Key);
    public ValueTask SetAsync(string value) => js.InvokeVoidAsync("localStorage.setItem", Key, value);
}
