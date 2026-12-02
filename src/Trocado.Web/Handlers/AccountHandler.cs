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

    public Task<Response<TokenResponse?>> ConfirmEmailAsync(ConfirmEmailRequest request)
        => api.PostAsync<TokenResponse?>("v1/account/confirm-email", request);

    public Task<Response<object?>> ResendConfirmationAsync(ResendConfirmationRequest request)
        => api.PostAsync<object?>("v1/account/resend-confirmation", request);

    public Task<Response<object?>> ForgotPasswordAsync(ForgotPasswordRequest request)
        => api.PostAsync<object?>("v1/account/forgot-password", request);

    public Task<Response<object?>> ResetPasswordAsync(ResetPasswordRequest request)
        => api.PostAsync<object?>("v1/account/reset-password", request);

    public Task<Response<TokenResponse?>> RefreshAsync(RefreshTokenRequest request)
        => api.PostAsync<TokenResponse?>("v1/account/refresh", request);

    public Task<Response<object?>> LogoutAsync(RefreshTokenRequest request)
        => api.PostAsync<object?>("v1/account/logout", request);

    public Task<Response<object?>> DeleteAsync(DeleteAccountRequest request)
        => api.PostAsync<object?>("v1/account/delete", request);

    public Task<Response<ProfileResponse?>> GetProfileAsync(GetProfileRequest request)
        => api.GetAsync<ProfileResponse?>("v1/account/me");

    public Task<Response<ProfileResponse?>> UpdateProfileAsync(UpdateProfileRequest request)
        => api.PutAsync<ProfileResponse?>("v1/account/me", request);
}
