using Trocado.Api.Auth;
using Trocado.Core.Handlers;
using Trocado.Core.Requests.Account;
using Trocado.Core.Responses;
using Trocado.Core.Responses.Account;

namespace Trocado.Api.Endpoints;

public static class AccountEndpoints
{
    public static void MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("v1/account")
            .WithTags("Account")
            .AllowAnonymous()                                     // quem chama ainda não tem token
            .RequireRateLimiting(AuthSetup.AuthRateLimitPolicy);  // freio contra força bruta

        group.MapPost("/register", RegisterAsync)
            .WithName("Account: Register")
            .WithSummary("Cria uma conta e já devolve o token de acesso.")
            .WithDescription("Retorna 409 se o e-mail já estiver cadastrado e 429 se houver tentativas demais.")
            .Produces<Response<TokenResponse?>>(StatusCodes.Status201Created)
            .Produces<Response<TokenResponse?>>(StatusCodes.Status400BadRequest)
            .Produces<Response<TokenResponse?>>(StatusCodes.Status409Conflict)
            .Produces<Response<object>>(StatusCodes.Status429TooManyRequests);

        group.MapPost("/login", LoginAsync)
            .WithName("Account: Login")
            .WithSummary("Confere e-mail e senha e devolve o token de acesso.")
            .WithDescription(
                "Retorna 401 com a mesma mensagem para e-mail inexistente, senha errada e conta bloqueada " +
                "(5 erros seguidos bloqueiam por 15 minutos). Retorna 429 se houver tentativas demais.")
            .Produces<Response<TokenResponse?>>(StatusCodes.Status200OK)
            .Produces<Response<TokenResponse?>>(StatusCodes.Status400BadRequest)
            .Produces<Response<TokenResponse?>>(StatusCodes.Status401Unauthorized)
            .Produces<Response<object>>(StatusCodes.Status429TooManyRequests);
    }

    // Sem Location no 201: a conta não tem um GET próprio na v1
    private static async Task<IResult> RegisterAsync(IAccountHandler handler, RegisterRequest request)
    {
        var result = await handler.RegisterAsync(request);
        return TypedResults.Json(result, statusCode: result.StatusCode);
    }

    private static async Task<IResult> LoginAsync(IAccountHandler handler, LoginRequest request)
    {
        var result = await handler.LoginAsync(request);
        return TypedResults.Json(result, statusCode: result.StatusCode);
    }
}
