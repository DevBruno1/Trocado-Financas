using System.Net;

namespace Trocado.Api.Email;

// O e-mail de confirmação, no tom do app: sóbrio, curto, um botão só.
// Estilos inline: muitos leitores de e-mail (Gmail, Outlook) ignoram <style> e CSS externo.
public static class ConfirmationEmail
{
    public static EmailMessage Create(string to, string link)
    {
        var safeLink = WebUtility.HtmlEncode(link);

        var html = $"""
            <div style="background:#F7F6F2;padding:40px 16px;font-family:Helvetica,Arial,sans-serif;color:#1C1B19;">
              <div style="max-width:480px;margin:0 auto;background:#FFFFFF;border:1px solid #E7E4DC;border-radius:16px;padding:40px;">
                <div style="font-family:Georgia,serif;font-style:italic;font-size:28px;color:#1F3D36;margin-bottom:24px;">Trocado</div>
                <h1 style="font-size:20px;font-weight:600;margin:0 0 12px;">Confirme seu e-mail</h1>
                <p style="font-size:15px;line-height:1.6;color:#6B6862;margin:0 0 28px;">
                  Falta só um passo para começar a organizar suas finanças. Este link vale por 24 horas.
                </p>
                <a href="{safeLink}" style="display:inline-block;background:#1F3D36;color:#F7F6F2;text-decoration:none;
                   font-weight:600;font-size:15px;padding:14px 28px;border-radius:12px;">Confirmar e-mail</a>
                <p style="font-size:12px;line-height:1.6;color:#6B6862;margin:32px 0 0;">
                  Se o botão não funcionar, copie este endereço no navegador:<br>
                  <span style="word-break:break-all;color:#1F3D36;">{safeLink}</span>
                </p>
                <p style="font-size:12px;color:#6B6862;margin:24px 0 0;">Não criou uma conta no Trocado? Pode ignorar este e-mail.</p>
              </div>
            </div>
            """;

        var text = $"""
            Trocado: confirme seu e-mail

            Falta só um passo. Abra o link abaixo para confirmar (vale por 24 horas):
            {link}

            Não criou uma conta no Trocado? Pode ignorar este e-mail.
            """;

        return new EmailMessage(to, "Confirme seu e-mail no Trocado", html, text);
    }
}
