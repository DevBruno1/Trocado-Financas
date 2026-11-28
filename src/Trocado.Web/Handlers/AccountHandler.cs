using Trocado.Core.Handlers;
using Trocado.Core.Requests.Account;
using Trocado.Core.Responses;
using Trocado.Core.Responses.Account;

namespace Trocado.Web.Handlers;

// A MESMA interface do Core que a Api implementa com o banco; aqui, implementada com HTTP.
// A tela só conhece o IAccountHandler: não sabe (nem precisa saber) que existe uma Api do outro lado.
public class AccountHandler(ApiClient api) : IAccountHandler
{
    public Task<Response<TokenResponse?>> RegisterAsync(RegisterRequest request)
        => api.PostAsync<TokenResponse?>("v1/account/register", request);

    public Task<Response<TokenResponse?>> LoginAsync(LoginRequest request)
        => api.PostAsync<TokenResponse?>("v1/account/login", request);
}
