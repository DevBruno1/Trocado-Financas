namespace Trocado.Api.Email;

public static class ConfirmationEmail
{
    public static EmailMessage Create(string to, string link)
    {
        const string footer = "Não criou uma conta no Trocado? Pode ignorar este e-mail.";

        var html = EmailLayout.Html(
            title: "Confirme seu e-mail",
            intro: "Falta só um passo para começar a organizar suas finanças. Este link vale por 24 horas.",
            buttonText: "Confirmar e-mail",
            link: link,
            footer: footer);

        var text = $"""
            Trocado: confirme seu e-mail

            Falta só um passo. Abra o link abaixo para confirmar (vale por 24 horas):
            {link}

            {footer}
            """;

        return new EmailMessage(to, "Confirme seu e-mail no Trocado", html, text);
    }
}
