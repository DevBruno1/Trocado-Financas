using System.Security.Claims;
using Trocado.Api.Auth;
using Trocado.Core.Handlers;
using Trocado.Core.Requests.Feedbacks;
using Trocado.Core.Responses;

namespace Trocado.Api.Endpoints;

public static class FeedbackEndpoints
{
    public static void MapFeedbackEndpoints(this IEndpointRouteBuilder app)
    {
        // Só com login: um formulário aberto que manda e-mail viraria canal de spam.
        // O rate limiting freia quem clicar "enviar" sem parar (cada envio é um e-mail).
        var group = app.MapGroup("v1/feedback")
            .WithTags("Feedback")
            .RequireAuthorization()
            .RequireRateLimiting(AuthSetup.AuthRateLimitPolicy);

        group.MapPost("/", CreateAsync)
            .WithName("Feedback: Create")
            .WithSummary("Envia uma ideia, um problema ou um elogio para quem mantém o Trocado.")
            .WithDescription("Fica salvo no banco e é avisado por e-mail. O e-mail falhar não muda a resposta (201).")
            .Produces<Response<object?>>(StatusCodes.Status201Created)
            .Produces<Response<object?>>(StatusCodes.Status400BadRequest)
            .Produces<Response<object>>(StatusCodes.Status429TooManyRequests);
    }

    // Sem Location no 201: o feedback não tem um GET (quem lê é o dono do Trocado, pelo e-mail)
    private static async Task<IResult> CreateAsync(IFeedbackHandler handler, ClaimsPrincipal user, CreateFeedbackRequest request)
    {
        request.UserId = user.GetUserId(); // o autor vem do token, nunca do corpo
        var result = await handler.CreateAsync(request);
        return TypedResults.Json(result, statusCode: result.StatusCode);
    }
}
