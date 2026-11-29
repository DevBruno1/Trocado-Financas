using System.ComponentModel.DataAnnotations;

namespace Trocado.Core.Requests.Account;

// "Esqueci minha senha": só o e-mail. A resposta é sempre a mesma, exista a conta ou não.
public class ForgotPasswordRequest
{
    [Required(ErrorMessage = "Informe o e-mail.")]
    [EmailAddress(ErrorMessage = "Informe um e-mail válido.")]
    [MaxLength(Configuration.EmailMaxLength, ErrorMessage = "O e-mail pode ter no máximo {1} caracteres.")]
    public string Email { get; set; } = string.Empty;
}
