using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace Trocado.Api.Auth;

public static class ClaimsPrincipalExtensions
{
    // O substituto do TemporaryUser: o dono vem do token assinado, nunca do corpo nem da URL.
    // Só é chamado em endpoints com RequireAuthorization, então o "sub" sempre existe; se não
    // existir, é bug nosso (exceção → 500 pelo GlobalExceptionHandler), não erro do cliente.
    public static Guid GetUserId(this ClaimsPrincipal user)
        => Guid.Parse(user.FindFirstValue(JwtRegisteredClaimNames.Sub)
                      ?? throw new InvalidOperationException("Token sem a claim 'sub'."));
}
