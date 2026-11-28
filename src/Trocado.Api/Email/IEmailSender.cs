namespace Trocado.Api.Email;

// A Api só conhece esta interface. Quem entrega de verdade é configuração:
// dev = Mailpit (SMTP local), produção = o provedor escolhido no deploy (também via SMTP),
// testes = uma versão em memória que guarda os e-mails para o teste ler o link.
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}

public record EmailMessage(string To, string Subject, string HtmlBody, string TextBody);
