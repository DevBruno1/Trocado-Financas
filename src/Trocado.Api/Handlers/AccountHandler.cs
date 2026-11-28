using Microsoft.AspNetCore.Identity;
using Trocado.Api.Auth;
using Trocado.Api.Data.Identity;
using Trocado.Core.Handlers;
using Trocado.Core.Requests.Account;
using Trocado.Core.Responses;
using Trocado.Core.Responses.Account;

namespace Trocado.Api.Handlers;

// UserManager: a peça do Identity que cria usuário, guarda a senha com hash (nunca o texto),
// confere a senha e controla o bloqueio por tentativas erradas.
public class AccountHandler(UserManager<User> userManager, TokenService tokenService) : IAccountHandler
{
    // A MESMA mensagem para "e-mail não existe", "senha errada" e "conta bloqueada":
    // mensagens diferentes contariam a um atacante quais e-mails têm conta (enumeração de usuários).
    private const string InvalidCredentials = "E-mail ou senha inválidos.";

    public async Task<Response<TokenResponse?>> RegisterAsync(RegisterRequest request)
    {
        var email = request.Email.Trim();

        // Checagem amigável antes do Identity: devolve 409 com mensagem em português.
        // (O FindByEmail compara sem diferenciar maiúsculas: o Identity normaliza o e-mail.)
        if (await userManager.FindByEmailAsync(email) is not null)
            return new Response<TokenResponse?>(null, StatusCodes.Status409Conflict, "Este e-mail já está cadastrado.");

        var user = new User { UserName = email, Email = email };

        // Aqui o Identity faz o hash da senha e aplica as regras de senha do Program.cs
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

        // Já sai logado: o cadastro devolve o token, sem obrigar a fazer login em seguida
        return new Response<TokenResponse?>(tokenService.CreateToken(user), StatusCodes.Status201Created,
            "Conta criada com sucesso.");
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

        return new Response<TokenResponse?>(tokenService.CreateToken(user), StatusCodes.Status200OK,
            "Login realizado com sucesso.");
    }

    private static Response<TokenResponse?> Unauthorized()
        => new(null, StatusCodes.Status401Unauthorized, InvalidCredentials);
}
