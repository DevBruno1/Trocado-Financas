using System.Security.Claims;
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
            .RequireRateLimiting(AuthSetup.AuthRateLimitPolicy);  // freio contra força bruta (e contra spam de e-mail)

        group.MapPost("/register", RegisterAsync)
            .WithName("Account: Register")
            .WithSummary("Cria uma conta e envia o e-mail de confirmação.")
            .WithDescription("Não devolve token: só entra quem confirmar o e-mail. Retorna 409 se o e-mail já estiver cadastrado.")
            .Produces<Response<TokenResponse?>>(StatusCodes.Status201Created)
            .Produces<Response<TokenResponse?>>(StatusCodes.Status400BadRequest)
            .Produces<Response<TokenResponse?>>(StatusCodes.Status409Conflict)
            .Produces<Response<object>>(StatusCodes.Status429TooManyRequests);

        group.MapPost("/login", LoginAsync)
            .WithName("Account: Login")
            .WithSummary("Confere e-mail e senha e devolve o token de acesso.")
            .WithDescription(
                "Retorna 401 com a mesma mensagem para e-mail inexistente, senha errada e conta bloqueada " +
                "(5 erros seguidos bloqueiam por 15 minutos). Retorna 403 se a senha estiver certa mas o e-mail " +
                "ainda não foi confirmado. Retorna 429 se houver tentativas demais.")
            .Produces<Response<TokenResponse?>>(StatusCodes.Status200OK)
            .Produces<Response<TokenResponse?>>(StatusCodes.Status400BadRequest)
            .Produces<Response<TokenResponse?>>(StatusCodes.Status401Unauthorized)
            .Produces<Response<TokenResponse?>>(StatusCodes.Status403Forbidden)
            .Produces<Response<object>>(StatusCodes.Status429TooManyRequests);

        group.MapPost("/confirm-email", ConfirmEmailAsync)
            .WithName("Account: ConfirmEmail")
            .WithSummary("Confirma o e-mail com o link enviado no cadastro e devolve o token de acesso.")
            .WithDescription("Retorna 400 se o link for inválido, adulterado ou tiver passado de 24 horas.")
            .Produces<Response<TokenResponse?>>(StatusCodes.Status200OK)
            .Produces<Response<TokenResponse?>>(StatusCodes.Status400BadRequest);

        group.MapPost("/resend-confirmation", ResendConfirmationAsync)
            .WithName("Account: ResendConfirmation")
            .WithSummary("Envia um novo link de confirmação.")
            .WithDescription("Responde sempre a mesma mensagem, exista a conta ou não, para não revelar quais e-mails estão cadastrados.")
            .Produces<Response<object?>>(StatusCodes.Status200OK)
            .Produces<Response<object>>(StatusCodes.Status429TooManyRequests);

        group.MapPost("/forgot-password", ForgotPasswordAsync)
            .WithName("Account: ForgotPassword")
            .WithSummary("Envia um link para criar uma nova senha (vale por 1 hora).")
            .WithDescription("Responde sempre a mesma mensagem, exista a conta ou não, para não revelar quais e-mails estão cadastrados.")
            .Produces<Response<object?>>(StatusCodes.Status200OK)
            .Produces<Response<object>>(StatusCodes.Status429TooManyRequests);

        group.MapPost("/reset-password", ResetPasswordAsync)
            .WithName("Account: ResetPassword")
            .WithSummary("Troca a senha usando o link do e-mail.")
            .WithDescription(
                "Retorna 400 se o link for inválido, adulterado, já tiver sido usado ou tiver passado de 1 hora, " +
                "ou se a senha não seguir as regras. Desbloqueia a conta e confirma o e-mail, se ainda não estava.")
            .Produces<Response<object?>>(StatusCodes.Status200OK)
            .Produces<Response<object?>>(StatusCodes.Status400BadRequest)
            .Produces<Response<object>>(StatusCodes.Status429TooManyRequests);

        // Sem token de acesso de propósito (o grupo é AllowAnonymous): quem renova está justamente
        // com o access token vencido. O refresh token, no corpo, é a credencial.
        group.MapPost("/refresh", RefreshAsync)
            .WithName("Account: Refresh")
            .WithSummary("Troca o refresh token por um par novo (access token + refresh token).")
            .WithDescription(
                "O refresh token usado deixa de valer. Retorna 401 se ele for inválido, vencido ou revogado; " +
                "se um token já trocado for reapresentado, a sessão inteira é revogada (sinal de cópia).")
            .Produces<Response<TokenResponse?>>(StatusCodes.Status200OK)
            .Produces<Response<TokenResponse?>>(StatusCodes.Status401Unauthorized)
            .Produces<Response<object>>(StatusCodes.Status429TooManyRequests);

        group.MapPost("/logout", LogoutAsync)
            .WithName("Account: Logout")
            .WithSummary("Revoga a sessão do refresh token informado.")
            .WithDescription("Responde 200 sempre, mesmo para token desconhecido ou já revogado. Outros aparelhos continuam logados.")
            .Produces<Response<object?>>(StatusCodes.Status200OK);

        // Grupo SEPARADO, com token: o grupo acima é AllowAnonymous, e misturar um endpoint
        // protegido dentro dele dependeria da ordem em que o ASP.NET lê os dois atributos.
        // O rate limiting continua: aqui também se digita senha.
        var authenticated = app.MapGroup("v1/account")
            .WithTags("Account")
            .RequireAuthorization()
            .RequireRateLimiting(AuthSetup.AuthRateLimitPolicy);

        // POST, e não DELETE: o pedido leva a senha no corpo, e corpo em DELETE é mal suportado
        // (a especificação do HTTP não define o que ele significa, e proxies podem descartá-lo).
        authenticated.MapPost("/delete", DeleteAsync)
            .WithName("Account: Delete")
            .WithSummary("Exclui a conta e todos os dados dela (pede a senha de novo).")
            .WithDescription(
                "Apaga lançamentos, contas do mês, metas, categorias e sessões, numa transação só. " +
                "Retorna 400 se a senha estiver errada (5 erros seguidos bloqueiam por 15 minutos, como no login). " +
                "Não tem volta.")
            .Produces<Response<object?>>(StatusCodes.Status200OK)
            .Produces<Response<object?>>(StatusCodes.Status400BadRequest)
            .Produces<Response<object?>>(StatusCodes.Status404NotFound)
            .Produces<Response<object>>(StatusCodes.Status429TooManyRequests);

        authenticated.MapGet("/me", GetProfileAsync)
            .WithName("Account: GetProfile")
            .WithSummary("Retorna o e-mail e o nome da própria conta.")
            .Produces<Response<ProfileResponse?>>(StatusCodes.Status200OK)
            .Produces<Response<ProfileResponse?>>(StatusCodes.Status404NotFound);

        authenticated.MapPut("/me", UpdateProfileAsync)
            .WithName("Account: UpdateProfile")
            .WithSummary("Troca o nome usado na saudação (vazio = sem nome).")
            .Produces<Response<ProfileResponse?>>(StatusCodes.Status200OK)
            .Produces<Response<ProfileResponse?>>(StatusCodes.Status400BadRequest)
            .Produces<Response<ProfileResponse?>>(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> GetProfileAsync(IAccountHandler handler, ClaimsPrincipal user)
    {
        var result = await handler.GetProfileAsync(new GetProfileRequest { UserId = user.GetUserId() });
        return TypedResults.Json(result, statusCode: result.StatusCode);
    }

    private static async Task<IResult> UpdateProfileAsync(IAccountHandler handler, ClaimsPrincipal user, UpdateProfileRequest request)
    {
        request.UserId = user.GetUserId(); // de quem é a conta vem do token, nunca do corpo
        var result = await handler.UpdateProfileAsync(request);
        return TypedResults.Json(result, statusCode: result.StatusCode);
    }

    private static async Task<IResult> DeleteAsync(IAccountHandler handler, ClaimsPrincipal user, DeleteAccountRequest request)
    {
        request.UserId = user.GetUserId(); // o dono vem do token, nunca do corpo
        var result = await handler.DeleteAsync(request);
        return TypedResults.Json(result, statusCode: result.StatusCode);
    }

    private static async Task<IResult> RefreshAsync(IAccountHandler handler, RefreshTokenRequest request)
    {
        var result = await handler.RefreshAsync(request);
        return TypedResults.Json(result, statusCode: result.StatusCode);
    }

    private static async Task<IResult> LogoutAsync(IAccountHandler handler, RefreshTokenRequest request)
    {
        var result = await handler.LogoutAsync(request);
        return TypedResults.Json(result, statusCode: result.StatusCode);
    }

    private static async Task<IResult> ForgotPasswordAsync(IAccountHandler handler, ForgotPasswordRequest request)
    {
        var result = await handler.ForgotPasswordAsync(request);
        return TypedResults.Json(result, statusCode: result.StatusCode);
    }

    private static async Task<IResult> ResetPasswordAsync(IAccountHandler handler, ResetPasswordRequest request)
    {
        var result = await handler.ResetPasswordAsync(request);
        return TypedResults.Json(result, statusCode: result.StatusCode);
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

    private static async Task<IResult> ConfirmEmailAsync(IAccountHandler handler, ConfirmEmailRequest request)
    {
        var result = await handler.ConfirmEmailAsync(request);
        return TypedResults.Json(result, statusCode: result.StatusCode);
    }

    private static async Task<IResult> ResendConfirmationAsync(IAccountHandler handler, ResendConfirmationRequest request)
    {
        var result = await handler.ResendConfirmationAsync(request);
        return TypedResults.Json(result, statusCode: result.StatusCode);
    }
}
