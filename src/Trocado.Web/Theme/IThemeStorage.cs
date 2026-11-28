namespace Trocado.Web.Theme;

// Onde a escolha de tema fica guardada. Interface para o teste trocar o localStorage por memória.
public interface IThemeStorage
{
    ValueTask<string?> GetAsync();
    ValueTask SetAsync(string value);
}
