using System.Net;
using Trocado.Core.Enums;
using Trocado.Core.Models;

namespace Trocado.Api.Email;

// Aviso para quem mantém o Trocado. "Responder" no Gmail vai direto para quem escreveu (ReplyTo).
public static class FeedbackEmail
{
    public static EmailMessage Create(string to, Feedback feedback, string userEmail)
    {
        var kind = feedback.Type switch
        {
            EFeedbackType.Problem => "Problema",
            EFeedbackType.Praise => "Elogio",
            _ => "Ideia",
        };
        var page = string.IsNullOrWhiteSpace(feedback.Page) ? "(não informada)" : feedback.Page;
        var preview = feedback.Message.Length > 60 ? feedback.Message[..60] + "..." : feedback.Message;

        // Tudo o que veio do usuário passa pelo HtmlEncode: a mensagem é texto livre, e um
        // "<script>" ou "<img src=...>" digitado não pode virar HTML no e-mail de quem lê
        var html = $"""
            <div style="font-family:Helvetica,Arial,sans-serif;color:#1C1B19;max-width:560px;">
              <p style="font-size:13px;color:#6B6862;margin:0 0 12px;">
                <b>{kind}</b> · de {WebUtility.HtmlEncode(userEmail)} · tela {WebUtility.HtmlEncode(page)}
              </p>
              <div style="font-size:15px;line-height:1.6;white-space:pre-wrap;border-left:3px solid #1F3D36;padding-left:12px;">{WebUtility.HtmlEncode(feedback.Message)}</div>
              <p style="font-size:12px;color:#6B6862;margin:20px 0 0;">Responda este e-mail para falar direto com a pessoa.</p>
            </div>
            """;

        var text = $"""
            {kind} de {userEmail} (tela {page})

            {feedback.Message}

            Responda este e-mail para falar direto com a pessoa.
            """;

        // Nova linha no assunto quebraria o cabeçalho do e-mail: só a primeira linha vai para lá
        var subject = $"[Trocado] {kind}: {preview.ReplaceLineEndings(" ")}";

        return new EmailMessage(to, subject, html, text, ReplyTo: userEmail);
    }
}
