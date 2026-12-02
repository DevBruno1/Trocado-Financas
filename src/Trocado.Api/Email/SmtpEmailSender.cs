using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Trocado.Api.Email;

// SMTP é o "idioma" padrão de e-mail: quase todo provedor aceita (Azure Communication Services,
// Brevo, Resend, SendGrid...). Por isso a escolha do provedor fica para o deploy.
// MailKit em vez do System.Net.Mail.SmtpClient, que a própria Microsoft não recomenda mais.
public class SmtpEmailSender(IOptions<EmailOptions> options) : IEmailSender
{
    private readonly EmailOptions _options = options.Value;

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(_options.FromName, _options.FromAddress));
        mime.To.Add(MailboxAddress.Parse(message.To));
        if (message.ReplyTo is not null)
            mime.ReplyTo.Add(MailboxAddress.Parse(message.ReplyTo));
        mime.Subject = message.Subject;

        // HTML + texto puro: o leitor de e-mail escolhe; filtros de spam também gostam das duas versões
        mime.Body = new BodyBuilder { HtmlBody = message.HtmlBody, TextBody = message.TextBody }.ToMessageBody();

        // O padrão do MailKit é esperar 2 MINUTOS. Com a porta bloqueada (o Render grátis bloqueia
        // 25/465/587), o cadastro ficava "Criando conta..." esse tempo todo. 15 s bastam para um
        // SMTP saudável; se estourar, o cadastro segue e a pessoa usa o "reenviar".
        using var client = new SmtpClient { Timeout = (int)TimeSpan.FromSeconds(15).TotalMilliseconds };
        await client.ConnectAsync(_options.Smtp.Host, _options.Smtp.Port,
            _options.Smtp.UseTls ? SecureSocketOptions.StartTls : SecureSocketOptions.None, cancellationToken);

        if (!string.IsNullOrEmpty(_options.Smtp.Username))
            await client.AuthenticateAsync(_options.Smtp.Username, _options.Smtp.Password ?? string.Empty, cancellationToken);

        await client.SendAsync(mime, cancellationToken);
        await client.DisconnectAsync(quit: true, cancellationToken);
    }
}
