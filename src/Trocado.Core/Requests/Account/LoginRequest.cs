using System.ComponentModel.DataAnnotations;

namespace Trocado.Core.Requests.Account;

// Sem regras de tamanho/força na senha: no login, quem decide se a senha está certa é o banco.
// Dizer "a senha precisa de 8 caracteres" no login só ajudaria quem está chutando senhas.
public class LoginRequest
{
    [Required(ErrorMessage = "Informe o e-mail.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Informe a senha.")]
    public string Password { get; set; } = string.Empty;
}
