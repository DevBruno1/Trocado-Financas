using System.ComponentModel.DataAnnotations;

namespace Trocado.Api.Email;

// Seção "Email" da configuração. Usuário e SENHA do SMTP NUNCA no repositório:
// em produção vêm de App settings (Email__Smtp__Username / Email__Smtp__Password).
public class EmailOptions
{
    public const string SectionName = "Email";

    [Required, EmailAddress]
    public string FromAddress { get; set; } = string.Empty;

    public string FromName { get; set; } = "Trocado";

    // Para montar o link do e-mail: o endereço do SITE (Blazor), não o da Api
    [Required, Url]
    public string FrontendBaseUrl { get; set; } = string.Empty;

    // Quem recebe os feedbacks. Opcional: sem ele, o feedback só fica no banco.
    [EmailAddress]
    public string? FeedbackTo { get; set; }

    [Required]
    public SmtpOptions Smtp { get; set; } = new();
}

public class SmtpOptions
{
    [Required]
    public string Host { get; set; } = string.Empty;

    [Range(1, 65535)]
    public int Port { get; set; } = 587;

    public string? Username { get; set; }
    public string? Password { get; set; }

    // true em produção (STARTTLS na 587); o Mailpit local não usa criptografia
    public bool UseTls { get; set; } = true;
}
