namespace Trocado.Api.Email;

// A Api só conhece esta interface. Quem entrega de verdade é configuração:
// dev = Mailpit (SMTP local), produção = o provedor escolhido no deploy (também via SMTP),
// testes = uma versão em memória que guarda os e-mails para o teste ler o link.
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}

// ReplyTo: para onde vai o "Responder" do leitor de e-mail (no feedback, o e-mail de quem escreveu)
public record EmailMessage(string To, string Subject, string HtmlBody, string TextBody, string? ReplyTo = null);
