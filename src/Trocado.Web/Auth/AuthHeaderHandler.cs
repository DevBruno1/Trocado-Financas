using System.Net;
using System.Net.Http.Headers;

namespace Trocado.Web.Auth;

// "Middleware" do HttpClient: roda em TODA chamada para a Api.
// - Na ida: coloca o "Authorization: Bearer <token>", para nenhuma tela ter que lembrar disso.
// - Na volta: se a Api disser 401 (token vencido ou inválido), desloga. O AuthorizeRouteView
//   percebe a mudança e manda para o login.
public class AuthHeaderHandler(ITokenStorage storage, JwtAuthenticationStateProvider authState) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var token = await storage.GetAsync();
        if (!string.IsNullOrWhiteSpace(token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await base.SendAsync(request, cancellationToken);

        // Só desloga se a requisição FOI com token: o 401 de "senha errada" no login não conta
        if (response.StatusCode == HttpStatusCode.Unauthorized && !string.IsNullOrWhiteSpace(token))
            await authState.LogoutAsync();

        return response;
    }
}
