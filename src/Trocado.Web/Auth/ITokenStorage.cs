namespace Trocado.Web.Auth;

// Onde os tokens do login ficam guardados entre uma requisição e outra.
// Interface para os testes trocarem o localStorage do navegador por uma versão em memória.
public interface ITokenStorage
{
    ValueTask<string?> GetAsync();         // o access token (vai no header de cada chamada)
    ValueTask<string?> GetRefreshAsync();  // o refresh token (só para renovar e para sair)
    ValueTask SetAsync(string accessToken, string refreshToken);
    ValueTask RemoveAsync();
}
