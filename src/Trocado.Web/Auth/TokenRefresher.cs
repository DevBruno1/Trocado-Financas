using Trocado.Core.Requests.Account;
using Trocado.Web.Handlers;

namespace Trocado.Web.Auth;

public enum RefreshOutcome
{
    Refreshed,    // par novo guardado: pode repetir a chamada
    SessionEnded, // a Api recusou (401): a sessão acabou de verdade, entrar de novo
    Unavailable,  // sem resposta útil (offline, 429): os tokens ficam, tenta na próxima
}

// Troca o refresh token por um par novo. Fala com a Api por um HttpClient SEM o AuthHeaderHandler:
// senão um 401 na renovação dispararia outra renovação, que daria 401... em loop.
public class TokenRefresher(ITokenStorage storage, IHttpClientFactory httpClientFactory)
{
    public const string ClientName = "auth";

    private Task<RefreshOutcome>? _inFlight;

    // Várias chamadas recebem 401 ao mesmo tempo (o painel faz duas em paralelo): todas esperam
    // a MESMA renovação. Duas renovações com o mesmo token = a segunda pareceria reuso na Api.
    public Task<RefreshOutcome> RefreshAsync()
    {
        if (_inFlight is { IsCompleted: false })
            return _inFlight;

        return _inFlight = RefreshOnceAsync();
    }

    // Sair: avisa a Api para revogar a sessão. Se não der (offline), sai mesmo assim: o token
    // fica sem uso no navegador e vence sozinho.
    public async Task RevokeAsync()
    {
        var refreshToken = await storage.GetRefreshAsync();
        if (!string.IsNullOrWhiteSpace(refreshToken))
            await CreateAccountHandler().LogoutAsync(new RefreshTokenRequest { RefreshToken = refreshToken });
    }

    private async Task<RefreshOutcome> RefreshOnceAsync()
    {
        var refreshToken = await storage.GetRefreshAsync();
        if (string.IsNullOrWhiteSpace(refreshToken))
            return RefreshOutcome.SessionEnded;

        var result = await CreateAccountHandler().RefreshAsync(new RefreshTokenRequest { RefreshToken = refreshToken });

        if (result is { IsSuccess: true, Data: { } tokens })
        {
            await storage.SetAsync(tokens.AccessToken, tokens.RefreshToken);
            return RefreshOutcome.Refreshed;
        }

        if (result.StatusCode != 401)
            return RefreshOutcome.Unavailable;

        // Outra aba pode ter renovado com este mesmo token um instante antes (a Api recusa o
        // repetido): se o guardado já é outro, a sessão continua, com o par que a outra aba salvou
        if (await storage.GetRefreshAsync() is { } current && current != refreshToken)
            return RefreshOutcome.Refreshed;

        await storage.RemoveAsync();
        return RefreshOutcome.SessionEnded;
    }

    private AccountHandler CreateAccountHandler()
        => new(new ApiClient(httpClientFactory.CreateClient(ClientName)));
}
