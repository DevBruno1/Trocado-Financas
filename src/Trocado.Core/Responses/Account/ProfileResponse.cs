namespace Trocado.Core.Responses.Account;

// O que a tela precisa saber da própria conta: para o avatar, a saudação e o "Minha conta"
public class ProfileResponse
{
    public string Email { get; set; } = string.Empty;
    public string? FirstName { get; set; }
}
