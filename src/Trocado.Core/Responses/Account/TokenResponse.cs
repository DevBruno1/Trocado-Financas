namespace Trocado.Core.Responses.Account;

// O que o Blazor guarda depois do login:
// - AccessToken: vai no header "Authorization: Bearer <token>" de cada requisição. Vale pouco (15 min).
// - RefreshToken: só serve para pedir um par novo em v1/account/refresh, sem pedir a senha. Vale 14 dias
//   e muda a cada uso.
public class TokenResponse
{
    public string AccessToken { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; set; }

    public string RefreshToken { get; set; } = string.Empty;
    public DateTimeOffset RefreshTokenExpiresAt { get; set; }
}
