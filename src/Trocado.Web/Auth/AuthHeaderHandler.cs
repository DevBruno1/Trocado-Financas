using System.Net;
using System.Net.Http.Headers;

namespace Trocado.Web.Auth;

// "Middleware" do HttpClient: roda em TODA chamada para a Api.
// - Na ida: coloca o "Authorization: Bearer <token>", para nenhuma tela ter que lembrar disso.
//   Se o token vence em menos de 30 s, renova ANTES (evita a ida e volta de um 401).
// - Na volta: 401 com token = ele venceu ou foi recusado. Renova e repete a chamada UMA vez,
//   sem a tela perceber. Se a sessão acabou de vez, desloga e o AuthorizeRouteView manda para o login.
public class AuthHeaderHandler(ITokenStorage storage, TokenRefresher refresher,
    JwtAuthenticationStateProvider authState, TimeProvider timeProvider) : DelegatingHandler
{
    private static readonly TimeSpan RefreshMargin = TimeSpan.FromSeconds(30);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var token = await storage.GetAsync();

        if (!string.IsNullOrWhiteSpace(token) && ExpiresSoon(token)
            && await refresher.RefreshAsync() == RefreshOutcome.Refreshed)
            token = await storage.GetAsync();

        if (!string.IsNullOrWhiteSpace(token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Guarda o corpo na memória: assim ele pode ser enviado de novo na repetição
        if (request.Content is not null)
            await request.Content.LoadIntoBufferAsync(cancellationToken);

        var response = await base.SendAsync(request, cancellationToken);

        // Só trata o 401 de quem FOI com token: o 401 de "senha errada" no login não conta
        if (response.StatusCode != HttpStatusCode.Unauthorized || string.IsNullOrWhiteSpace(token))
            return response;

        switch (await refresher.RefreshAsync())
        {
            case RefreshOutcome.Refreshed:
                response.Dispose();
                var retry = Clone(request);
                retry.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await storage.GetAsync());
                return await base.SendAsync(retry, cancellationToken);

            case RefreshOutcome.SessionEnded:
                await authState.EndSessionAsync();
                break;
        }

        return response; // Unavailable: devolve o 401 e mantém os tokens para a próxima tentativa
    }

    private bool ExpiresSoon(string token)
        => JwtParser.ReadExpiration(JwtParser.ReadClaims(token)) is { } expiresAt
           && expiresAt - timeProvider.GetUtcNow() <= RefreshMargin;

    // Uma HttpRequestMessage só pode ser enviada uma vez: a repetição vai numa cópia
    private static HttpRequestMessage Clone(HttpRequestMessage request)
    {
        var clone = new HttpRequestMessage(request.Method, request.RequestUri)
        {
            Content = request.Content,
            Version = request.Version,
        };

        foreach (var header in request.Headers)
            clone.Headers.TryAddWithoutValidation(header.Key, header.Value);

        return clone;
    }
}
