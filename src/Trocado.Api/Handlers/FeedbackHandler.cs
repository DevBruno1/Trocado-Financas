using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Trocado.Api.Data;
using Trocado.Api.Email;
using Trocado.Core.Handlers;
using Trocado.Core.Models;
using Trocado.Core.Requests.Feedbacks;
using Trocado.Core.Responses;

namespace Trocado.Api.Handlers;

public class FeedbackHandler(
    AppDbContext db,
    IEmailSender emailSender,
    IOptions<EmailOptions> emailOptions,
    TimeProvider timeProvider,
    ILogger<FeedbackHandler> logger) : IFeedbackHandler
{
    public async Task<Response<object?>> CreateAsync(CreateFeedbackRequest request)
    {
        // Primeiro o banco: o feedback nunca se perde, mesmo que o e-mail falhe depois
        var feedback = new Feedback
        {
            Type = request.Type,
            Message = request.Message.Trim(),
            Page = string.IsNullOrWhiteSpace(request.Page) ? null : request.Page.Trim(),
            CreatedAt = timeProvider.GetUtcNow(),
            UserId = request.UserId,
        };

        db.Feedbacks.Add(feedback);
        await db.SaveChangesAsync();

        await TryNotifyAsync(feedback);

        return new Response<object?>(null, StatusCodes.Status201Created, "Obrigado! Sua mensagem foi enviada.");
    }

    // Como no cadastro: falha no envio é esperada (provedor fora do ar) e não desfaz nada.
    // O feedback já está salvo; o aviso por e-mail é só conveniência.
    private async Task TryNotifyAsync(Feedback feedback)
    {
        var to = emailOptions.Value.FeedbackTo;
        if (string.IsNullOrWhiteSpace(to))
            return;

        try
        {
            // O e-mail vem do banco, e não do token: é o endereço confirmado da conta
            var userEmail = await db.Users.Where(u => u.Id == feedback.UserId).Select(u => u.Email).SingleAsync()
                            ?? "(sem e-mail)";
            await emailSender.SendAsync(FeedbackEmail.Create(to, feedback, userEmail));
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Falha ao enviar o aviso do feedback {FeedbackId}", feedback.Id);
        }
    }
}
