namespace Trocado.Core.Responses.Account;

// O que o Blazor guarda depois do login: o token vai no header "Authorization: Bearer <token>"
// de cada requisição, e o ExpiresAt diz quando mandar o usuário logar de novo (sem refresh na v1).
public class TokenResponse
{
    public string AccessToken { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; set; }
}
