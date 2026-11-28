using Trocado.Core.Requests.Account;
using Trocado.Core.Responses;
using Trocado.Core.Responses.Account;

namespace Trocado.Core.Handlers;

public interface IAccountHandler
{
    Task<Response<TokenResponse?>> RegisterAsync(RegisterRequest request);
    Task<Response<TokenResponse?>> LoginAsync(LoginRequest request);
}
