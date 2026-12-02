using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Trocado.Api.Auth;
using Trocado.Api.Data;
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
    AppDbContext db,
    UserManager<User> userManager,
    TokenService tokenService,
    RefreshTokenService refreshTokens,
    IEmailSender emailSender,
    IOptions<EmailOptions> emailOptions,
    ILogger<AccountHandler> logger) : IAccountHandler
{
    // A MESMA mensagem para "e-mail não existe", "senha errada" e "conta bloqueada":
    // mensagens diferentes contariam a um atacante quais e-mails têm conta (enumeração de usuários).
    private const string InvalidCredentials = "E-mail ou senha inválidos.";
    private const string InvalidLink = "Este link de confirmação é inválido ou expirou. Peça um novo.";
    private const string ResendMessage = "Se houver uma conta aguardando confirmação com esse e-mail, enviamos um novo link.";
    private const string ForgotMessage = "Se houver uma conta com esse e-mail, enviamos um link para criar uma nova senha. Ele vale por 1 hora.";
    private const string InvalidResetLink = "Este link de redefinição é inválido, já foi usado ou expirou. Peça um novo.";
    private const string SessionExpired = "Sua sessão expirou. Entre de novo.";

    public async Task<Response<TokenResponse?>> RegisterAsync(RegisterRequest request)
    {
        var email = request.Email.Trim();

        // Checagem amigável antes do Identity: devolve 409 com mensagem em português.
        // (O FindByEmail compara sem diferenciar maiúsculas: o Identity normaliza o e-mail.)
        if (await userManager.FindByEmailAsync(email) is not null)
            return new Response<TokenResponse?>(null, StatusCodes.Status409Conflict, "Este e-mail já está cadastrado.");

        var user = new User { UserName = email, Email = email, FirstName = CleanName(request.FirstName) };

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

        return new Response<TokenResponse?>(await CreateSessionAsync(user), StatusCodes.Status200OK,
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
            return new Response<TokenResponse?>(await CreateSessionAsync(user), StatusCodes.Status200OK,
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

        return new Response<TokenResponse?>(await CreateSessionAsync(user), StatusCodes.Status200OK,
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

    public async Task<Response<object?>> ForgotPasswordAsync(ForgotPasswordRequest request)
    {
        var user = await userManager.FindByEmailAsync(request.Email.Trim());

        // Envia só se a conta existir; a RESPOSTA é a mesma nos dois casos (sem enumeração de e-mails).
        // Conta ainda não confirmada também recebe: abrir o link prova que o e-mail é dela (ver Reset).
        if (user is not null)
        {
            var token = await userManager.GeneratePasswordResetTokenAsync(user);
            await TrySendAsync(user, PasswordResetEmail.Create(user.Email!, BuildLink("redefinir-senha", user, token)),
                "redefinição de senha");
        }

        return new Response<object?>(null, StatusCodes.Status200OK, ForgotMessage);
    }

    public async Task<Response<object?>> ResetPasswordAsync(ResetPasswordRequest request)
    {
        // Link adulterado (id que não é Guid, token que não decodifica): a mesma resposta de link inválido
        if (!Guid.TryParse(request.UserId, out _))
            return InvalidReset();

        var user = await userManager.FindByIdAsync(request.UserId);
        if (user is null)
            return InvalidReset();

        string token;
        try
        {
            token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(request.Token));
        }
        catch (FormatException)
        {
            return InvalidReset();
        }

        // O Identity confere o token (deste usuário, dentro de 1 hora, não adulterado), aplica as regras
        // de senha, grava o hash novo e troca o "security stamp". Trocar o stamp invalida este mesmo
        // token: o link funciona UMA vez só.
        var result = await userManager.ResetPasswordAsync(user, token, request.Password);
        if (!result.Succeeded)
        {
            if (result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.InvalidToken)))
                return InvalidReset();

            // As regras do request espelham as do Identity, então isto quase nunca acontece
            return new Response<object?>(null, StatusCodes.Status400BadRequest,
                string.Join(" ", result.Errors.Select(e => e.Description)));
        }

        // Quem foi bloqueado por errar a senha 5 vezes e veio redefinir não precisa esperar os 15 minutos
        await userManager.SetLockoutEndDateAsync(user, null);
        await userManager.ResetAccessFailedCountAsync(user);

        // O link chegou no e-mail da pessoa: isso também prova que o e-mail é dela
        if (!await userManager.IsEmailConfirmedAsync(user))
            await userManager.ConfirmEmailAsync(user, await userManager.GenerateEmailConfirmationTokenAsync(user));

        // Quem trocou a senha porque alguém descobriu a antiga quer o intruso FORA: todas as sessões
        // caem. (O access token já emitido ainda vale até vencer, no máximo 15 minutos.)
        await refreshTokens.RevokeAllAsync(user.Id, RefreshTokenService.Reasons.PasswordReset);

        return new Response<object?>(null, StatusCodes.Status200OK, "Senha alterada. Entre com a nova senha.");
    }

    public async Task<Response<TokenResponse?>> RefreshAsync(RefreshTokenRequest request)
    {
        var rotated = await refreshTokens.RotateAsync(request.RefreshToken);
        if (rotated is not { } session)
            return new Response<TokenResponse?>(null, StatusCodes.Status401Unauthorized, SessionExpired);

        var user = await userManager.FindByIdAsync(session.UserId.ToString());
        if (user is null)
            return new Response<TokenResponse?>(null, StatusCodes.Status401Unauthorized, SessionExpired);

        var tokens = tokenService.CreateToken(user);
        tokens.RefreshToken = session.Token;
        tokens.RefreshTokenExpiresAt = session.ExpiresAt;

        return new Response<TokenResponse?>(tokens, StatusCodes.Status200OK);
    }

    public async Task<Response<object?>> LogoutAsync(RefreshTokenRequest request)
    {
        // Token desconhecido ou já revogado: nada a fazer, e a resposta é a mesma
        await refreshTokens.RevokeSessionAsync(request.RefreshToken);
        return new Response<object?>(null, StatusCodes.Status200OK, "Você saiu da sua conta.");
    }

    public async Task<Response<object?>> DeleteAsync(DeleteAccountRequest request)
    {
        // Token válido de um usuário que já não existe (excluído em outro aparelho há pouco)
        var user = await userManager.FindByIdAsync(request.UserId.ToString());
        if (user is null)
            return new Response<object?>(null, StatusCodes.Status404NotFound, "Conta não encontrada.");

        // As mesmas proteções do login: com o bloqueio, um token roubado não vira um jeito de
        // chutar a senha à vontade (e o rate limiting do grupo freia a velocidade dos chutes)
        if (await userManager.IsLockedOutAsync(user))
            return new Response<object?>(null, StatusCodes.Status400BadRequest,
                "Muitas tentativas com a senha errada. Tente de novo em 15 minutos.");

        if (!await userManager.CheckPasswordAsync(user, request.Password))
        {
            await userManager.AccessFailedAsync(user);
            return new Response<object?>(null, StatusCodes.Status400BadRequest, "Senha incorreta.");
        }

        // Os dados não têm chave estrangeira para o usuário (o UserId é só um Guid, desde antes do
        // Identity existir), então o banco não apaga nada em cascata a partir dele: apagamos tabela
        // por tabela, na ordem das dependências, e tudo numa transação só. Se qualquer passo
        // falhar, nada é apagado: nunca sobra "meia conta".
        // ExecuteDeleteAsync = um DELETE ... WHERE direto no banco, sem carregar nada na memória.
        await using var transaction = await db.Database.BeginTransactionAsync();

        await db.Transactions.Where(x => x.UserId == user.Id).ExecuteDeleteAsync();   // apontam para categoria e conta do mês
        await db.Recurrences.Where(x => x.UserId == user.Id).ExecuteDeleteAsync();    // apontam para categoria
        await db.Goals.Where(x => x.UserId == user.Id).ExecuteDeleteAsync();          // os aportes vão junto (cascade)
        await db.Categories.Where(x => x.UserId == user.Id).ExecuteDeleteAsync();
        await db.Feedbacks.Where(x => x.UserId == user.Id).ExecuteDeleteAsync();

        // Por último o usuário: as sessões (refresh tokens) vão junto (cascade). O UserManager
        // usa o MESMO DbContext, então este passo também está dentro da transação.
        var result = await userManager.DeleteAsync(user);
        if (!result.Succeeded)
            throw new InvalidOperationException(
                $"Falha ao excluir o usuário {user.Id}: {string.Join(" ", result.Errors.Select(e => e.Code))}");

        await transaction.CommitAsync();

        logger.LogInformation("Conta {UserId} excluída a pedido do usuário", user.Id);
        return new Response<object?>(null, StatusCodes.Status200OK, "Sua conta e todos os seus dados foram excluídos.");
    }

    public async Task<Response<ProfileResponse?>> GetProfileAsync(GetProfileRequest request)
    {
        var user = await userManager.FindByIdAsync(request.UserId.ToString());
        return user is null
            ? new Response<ProfileResponse?>(null, StatusCodes.Status404NotFound, "Conta não encontrada.")
            : new Response<ProfileResponse?>(ToProfile(user), StatusCodes.Status200OK);
    }

    public async Task<Response<ProfileResponse?>> UpdateProfileAsync(UpdateProfileRequest request)
    {
        var user = await userManager.FindByIdAsync(request.UserId.ToString());
        if (user is null)
            return new Response<ProfileResponse?>(null, StatusCodes.Status404NotFound, "Conta não encontrada.");

        user.FirstName = CleanName(request.FirstName);

        // UpdateAsync (e não SaveChanges direto): o Identity confere a ConcurrencyStamp,
        // então duas abas salvando juntas não se atropelam em silêncio
        var result = await userManager.UpdateAsync(user);
        if (!result.Succeeded)
            throw new InvalidOperationException(
                $"Falha ao salvar o nome do usuário {user.Id}: {string.Join(" ", result.Errors.Select(e => e.Code))}");

        return new Response<ProfileResponse?>(ToProfile(user), StatusCodes.Status200OK, "Pronto, nome salvo.");
    }

    private static ProfileResponse ToProfile(User user)
        => new() { Email = user.Email!, FirstName = user.FirstName };

    // "  bruno  " → "bruno" ; "" ou só espaços → sem nome (null), e não um nome em branco
    private static string? CleanName(string? name)
        => string.IsNullOrWhiteSpace(name) ? null : name.Trim();

    // Login novo = sessão nova: o access token (15 min) + um refresh token de uma família nova
    private async Task<TokenResponse> CreateSessionAsync(User user)
    {
        var tokens = tokenService.CreateToken(user);
        (tokens.RefreshToken, tokens.RefreshTokenExpiresAt) = await refreshTokens.IssueAsync(user.Id);
        return tokens;
    }

    private async Task<bool> TrySendConfirmationAsync(User user)
    {
        var token = await userManager.GenerateEmailConfirmationTokenAsync(user);
        return await TrySendAsync(user, ConfirmationEmail.Create(user.Email!, BuildLink("confirmar-email", user, token)),
            "confirmação");
    }

    // Link para uma página do Blazor com ?userId=...&token=...
    // Token em Base64URL: o token puro tem "+", "/" e "=", que quebram dentro de uma URL
    private string BuildLink(string page, User user, string token)
        => QueryHelpers.AddQueryString(
            $"{emailOptions.Value.FrontendBaseUrl.TrimEnd('/')}/{page}",
            new Dictionary<string, string?>
            {
                ["userId"] = user.Id.ToString(),
                ["token"] = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token)),
            });

    // Falha no envio NÃO desfaz o que veio antes (a conta fica criada; o pedido de nova senha
    // pode ser repetido). É a exceção à regra de "sem try/catch no handler": aqui a falha é
    // esperada (provedor de e-mail fora do ar) e tem um caminho de recuperação.
    private async Task<bool> TrySendAsync(User user, EmailMessage message, string kind)
    {
        try
        {
            await emailSender.SendAsync(message);
            return true;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Falha ao enviar o e-mail de {Kind} para o usuário {UserId}", kind, user.Id);
            return false;
        }
    }

    private static Response<TokenResponse?> Unauthorized()
        => new(null, StatusCodes.Status401Unauthorized, InvalidCredentials);

    private static Response<TokenResponse?> InvalidConfirmation()
        => new(null, StatusCodes.Status400BadRequest, InvalidLink);

    private static Response<object?> InvalidReset()
        => new(null, StatusCodes.Status400BadRequest, InvalidResetLink);
}
