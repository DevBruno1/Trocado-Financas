using System.ComponentModel.DataAnnotations;

namespace Trocado.Core.Requests.Account;

public class ResendConfirmationRequest
{
    [Required(ErrorMessage = "Informe o e-mail.")]
    [EmailAddress(ErrorMessage = "Informe um e-mail válido.")]
    [MaxLength(Configuration.EmailMaxLength, ErrorMessage = "O e-mail pode ter no máximo {1} caracteres.")]
    public string Email { get; set; } = string.Empty;
}
