using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using Trocado.Api.Auth;
using Trocado.Api.Data.Identity;
using Trocado.Api.Email;
using Trocado.Core.Handlers;
using Trocado.Core.Requests.Account;
using Trocado.Core.Responses;
using Trocado.Core.Responses.Account;

namespace Trocado.Api.Handlers;

// UserManager: a peça do Identity que cria usuário, guarda a senha com hash (nunca o texto),
// confere a senha, controla o bloqueio por tentativas erradas e gera o token de confirmação.
public class AccountHandler(
    UserManager<User> userManager,
    TokenService tokenService,
    IEmailSender emailSender,
    IOptions<EmailOptions> emailOptions,
    ILogger<AccountHandler> logger) : IAccountHandler
{
    // A MESMA mensagem para "e-mail não existe", "senha errada" e "conta bloqueada":
    // mensagens diferentes contariam a um atacante quais e-mails têm conta (enumeração de usuários).
    private const string InvalidCredentials = "E-mail ou senha inválidos.";
    private const string InvalidLink = "Este link de confirmação é inválido ou expirou. Peça um novo.";
    private const string ResendMessage = "Se houver uma conta aguardando confirmação com esse e-mail, enviamos um novo link.";

    public async Task<Response<TokenResponse?>> RegisterAsync(RegisterRequest request)
    {
        var email = request.Email.Trim();

        // Checagem amigável antes do Identity: devolve 409 com mensagem em português.
        // (O FindByEmail compara sem diferenciar maiúsculas: o Identity normaliza o e-mail.)
        if (await userManager.FindByEmailAsync(email) is not null)
            return new Response<TokenResponse?>(null, StatusCodes.Status409Conflict, "Este e-mail já está cadastrado.");

        var user = new User { UserName = email, Email = email };

        // Aqui o Identity faz o hash da senha e aplica as regras de senha do AuthSetup
        var result = await userManager.CreateAsync(user, request.Password);

        if (!result.Succeeded)
        {
            // Dois cadastros com o mesmo e-mail ao mesmo tempo: o índice único do banco segura
            if (result.Errors.Any(e => e.Code is nameof(IdentityErrorDescriber.DuplicateEmail)
                                         or nameof(IdentityErrorDescriber.DuplicateUserName)))
                return new Response<TokenResponse?>(null, StatusCodes.Status409Conflict, "Este e-mail já está cadastrado.");

            // As regras do request espelham as do Identity, então isto quase nunca acontece
            return new Response<TokenResponse?>(null, StatusCodes.Status400BadRequest,
                string.Join(" ", result.Errors.Select(e => e.Description)));
        }

        // Sem token aqui: só entra quem confirmar o e-mail
        var sent = await TrySendConfirmationAsync(user);

        return new Response<TokenResponse?>(null, StatusCodes.Status201Created, sent
            ? $"Conta criada! Enviamos um link de confirmação para {email}."
            : "Conta criada, mas não conseguimos enviar o e-mail agora. Use \"reenviar\" em alguns minutos.");
    }

    public async Task<Response<TokenResponse?>> LoginAsync(LoginRequest request)
    {
        var user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null)
            return Unauthorized();

        // Bloqueada por tentativas erradas: nem confere a senha (senão o bloqueio não protegeria nada)
        if (await userManager.IsLockedOutAsync(user))
            return Unauthorized();

        if (!await userManager.CheckPasswordAsync(user, request.Password))
        {
            await userManager.AccessFailedAsync(user); // conta +1; na 5ª seguida, bloqueia
            return Unauthorized();
        }

        await userManager.ResetAccessFailedCountAsync(user); // acertou: zera a contagem

        // A checagem vem DEPOIS da senha, de propósito: só quem sabe a senha descobre que a
        // conta existe e falta confirmar. Assim isto não vira um jeito de descobrir e-mails cadastrados.
        if (!await userManager.IsEmailConfirmedAsync(user))
            return new Response<TokenResponse?>(null, StatusCodes.Status403Forbidden,
                "Confirme seu e-mail para entrar. Procure o link na sua caixa de entrada (e no spam).");

        return new Response<TokenResponse?>(tokenService.CreateToken(user), StatusCodes.Status200OK,
            "Login realizado com sucesso.");
    }

    public async Task<Response<TokenResponse?>> ConfirmEmailAsync(ConfirmEmailRequest request)
    {
        // Link adulterado (id que não é Guid, token que não decodifica): mesma resposta de link inválido
        if (!Guid.TryParse(request.UserId, out _))
            return InvalidConfirmation();

        var user = await userManager.FindByIdAsync(request.UserId);
        if (user is null)
            return InvalidConfirmation();

        // Clicou duas vezes no link: já está confirmado, então só entra
        if (await userManager.IsEmailConfirmedAsync(user))
            return new Response<TokenResponse?>(tokenService.CreateToken(user), StatusCodes.Status200OK,
                "Seu e-mail já estava confirmado.");

        string token;
        try
        {
            token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(request.Token));
        }
        catch (FormatException)
        {
            return InvalidConfirmation();
        }

        // O Identity confere: o token é deste usuário, não expirou (24 h) e não foi adulterado
        var result = await userManager.ConfirmEmailAsync(user, token);
        if (!result.Succeeded)
            return InvalidConfirmation();

        return new Response<TokenResponse?>(tokenService.CreateToken(user), StatusCodes.Status200OK,
            "E-mail confirmado. Bem-vindo ao Trocado!");
    }

    public async Task<Response<object?>> ResendConfirmationAsync(ResendConfirmationRequest request)
    {
        var user = await userManager.FindByEmailAsync(request.Email.Trim());

        // Só reenvia para quem existe e ainda não confirmou; a RESPOSTA é a mesma em todos os casos
        if (user is not null && !await userManager.IsEmailConfirmedAsync(user))
            await TrySendConfirmationAsync(user);

        return new Response<object?>(null, StatusCodes.Status200OK, ResendMessage);
    }

    // Falha no envio NÃO desfaz o cadastro: a conta fica criada e a pessoa usa o "reenviar".
    // É a exceção à regra de "sem try/catch no handler": aqui a falha é esperada (provedor de
    // e-mail fora do ar) e tem um caminho de recuperação.
    private async Task<bool> TrySendConfirmationAsync(User user)
    {
        var token = await userManager.GenerateEmailConfirmationTokenAsync(user);

        // Token em Base64URL: o token puro tem "+", "/" e "=", que quebram dentro de uma URL
        var encodedToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        var link = QueryHelpers.AddQueryString(
            $"{emailOptions.Value.FrontendBaseUrl.TrimEnd('/')}/confirmar-email",
            new Dictionary<string, string?> { ["userId"] = user.Id.ToString(), ["token"] = encodedToken });

        try
        {
            await emailSender.SendAsync(ConfirmationEmail.Create(user.Email!, link));
            return true;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Falha ao enviar o e-mail de confirmação para o usuário {UserId}", user.Id);
            return false;
        }
    }

    private static Response<TokenResponse?> Unauthorized()
        => new(null, StatusCodes.Status401Unauthorized, InvalidCredentials);

    private static Response<TokenResponse?> InvalidConfirmation()
        => new(null, StatusCodes.Status400BadRequest, InvalidLink);
}
