namespace Trocado.Api.Email;

public static class PasswordResetEmail
{
    public static EmailMessage Create(string to, string link)
    {
        // Quem não pediu precisa saber que a senha continua a mesma: o e-mail sozinho não muda nada
        const string footer = "Não pediu para trocar a senha? Pode ignorar este e-mail: sua senha continua a mesma.";

        var html = EmailLayout.Html(
            title: "Redefina sua senha",
            intro: "Recebemos um pedido para trocar a senha da sua conta. Este link vale por 1 hora e só pode ser usado uma vez.",
            buttonText: "Criar nova senha",
            link: link,
            footer: footer);

        var text = $"""
            Trocado: redefina sua senha

            Recebemos um pedido para trocar a senha da sua conta.
            Abra o link abaixo para criar uma nova (vale por 1 hora e só pode ser usado uma vez):
            {link}

            {footer}
            """;

        return new EmailMessage(to, "Redefina sua senha no Trocado", html, text);
    }
}
