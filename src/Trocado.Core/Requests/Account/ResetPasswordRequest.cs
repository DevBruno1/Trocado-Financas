using System.ComponentModel.DataAnnotations;

namespace Trocado.Core.Requests.Account;

// UserId e Token vêm do link do e-mail (?userId=...&token=...); a senha nova, da tela.
// As regras da senha são as MESMAS do cadastro (RegisterRequest e AuthSetup).
public class ResetPasswordRequest
{
    [Required(ErrorMessage = "Link de redefinição inválido.")]
    public string UserId { get; set; } = string.Empty;

    [Required(ErrorMessage = "Link de redefinição inválido.")]
    public string Token { get; set; } = string.Empty;

    [Required(ErrorMessage = "Informe a nova senha.")]
    [MinLength(Configuration.PasswordMinLength, ErrorMessage = "A senha precisa ter pelo menos {1} caracteres.")]
    [MaxLength(Configuration.PasswordMaxLength, ErrorMessage = "A senha pode ter no máximo {1} caracteres.")]
    [RegularExpression(@"^(?=.*[A-Za-z])(?=.*\d).+$", ErrorMessage = "A senha precisa ter pelo menos uma letra e um número.")]
    public string Password { get; set; } = string.Empty;

    [Compare(nameof(Password), ErrorMessage = "As senhas não conferem.")]
    public string ConfirmPassword { get; set; } = string.Empty;

    // Classe (e não record) pelo mesmo motivo do RegisterRequest: um record imprimiria a senha no log
}
