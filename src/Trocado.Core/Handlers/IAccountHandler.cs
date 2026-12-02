using Trocado.Core.Requests.Account;
using Trocado.Core.Responses;
using Trocado.Core.Responses.Account;

namespace Trocado.Core.Handlers;

public interface IAccountHandler
{
    // Cria a conta e envia o e-mail de confirmação. NÃO devolve token: só entra quem confirmar.
    Task<Response<TokenResponse?>> RegisterAsync(RegisterRequest request);

    Task<Response<TokenResponse?>> LoginAsync(LoginRequest request);

    // Confirma pelo link do e-mail e já devolve o token (a pessoa entra direto)
    Task<Response<TokenResponse?>> ConfirmEmailAsync(ConfirmEmailRequest request);

    // Sempre a mesma resposta, exista a conta ou não (não revela quais e-mails estão cadastrados)
    Task<Response<object?>> ResendConfirmationAsync(ResendConfirmationRequest request);

    // Envia o link de redefinição. Também responde sempre igual, pelo mesmo motivo.
    Task<Response<object?>> ForgotPasswordAsync(ForgotPasswordRequest request);

    // Troca a senha pelo link do e-mail. Não devolve token: a pessoa entra com a senha nova.
    // Derruba todas as sessões (refresh tokens) da conta.
    Task<Response<object?>> ResetPasswordAsync(ResetPasswordRequest request);

    // Troca o refresh token por um par novo (access + refresh). 401 = a sessão acabou: entrar de novo.
    Task<Response<TokenResponse?>> RefreshAsync(RefreshTokenRequest request);

    // Sair: revoga a sessão deste refresh token na Api. Sempre 200 (sair nunca "falha" para a tela).
    Task<Response<object?>> LogoutAsync(RefreshTokenRequest request);

    // Apaga a conta e TODOS os dados dela (lançamentos, contas do mês, metas, categorias, sessões).
    // Pede a senha de novo. Senha errada = 400 (e não 401: 401 faria o Blazor achar que a sessão caiu).
    Task<Response<object?>> DeleteAsync(DeleteAccountRequest request);

    // Os dados da própria conta (e-mail e nome) e a troca do nome
    Task<Response<ProfileResponse?>> GetProfileAsync(GetProfileRequest request);
    Task<Response<ProfileResponse?>> UpdateProfileAsync(UpdateProfileRequest request);
}
