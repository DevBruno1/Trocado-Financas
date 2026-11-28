namespace Trocado.Web.Auth;

// Onde o token do login fica guardado entre uma requisição e outra.
// Interface para os testes trocarem o localStorage do navegador por uma versão em memória.
public interface ITokenStorage
{
    ValueTask<string?> GetAsync();
    ValueTask SetAsync(string token);
    ValueTask RemoveAsync();
}
