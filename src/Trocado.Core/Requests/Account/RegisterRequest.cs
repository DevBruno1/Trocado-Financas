using System.ComponentModel.DataAnnotations;

namespace Trocado.Core.Requests.Account;

// Não herda de Request: quem se cadastra ainda não tem UserId.
public class RegisterRequest
{
    [Required(ErrorMessage = "Informe o e-mail.")]
    [EmailAddress(ErrorMessage = "Informe um e-mail válido.")]
    [MaxLength(Configuration.EmailMaxLength, ErrorMessage = "O e-mail pode ter no máximo {1} caracteres.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Informe a senha.")]
    [MinLength(Configuration.PasswordMinLength, ErrorMessage = "A senha precisa ter pelo menos {1} caracteres.")]
    [MaxLength(Configuration.PasswordMaxLength, ErrorMessage = "A senha pode ter no máximo {1} caracteres.")]
    // Pelo menos uma letra e um número. (?=...) = "olhe adiante": confere sem consumir os caracteres
    [RegularExpression(@"^(?=.*[A-Za-z])(?=.*\d).+$", ErrorMessage = "A senha precisa ter pelo menos uma letra e um número.")]
    public string Password { get; set; } = string.Empty;

    [Compare(nameof(Password), ErrorMessage = "As senhas não conferem.")]
    public string ConfirmPassword { get; set; } = string.Empty;

    // Opcional: só para a saudação. Dá para preencher ou mudar depois, em "Minha conta".
    [MaxLength(Configuration.FirstNameMaxLength, ErrorMessage = "O nome pode ter no máximo {1} caracteres.")]
    public string? FirstName { get; set; }

    // Sem ToString com a senha: classe (e não record) de propósito. Um record imprimiria
    // Password no log em qualquer "logger.LogInformation("{Request}", request)".
}
