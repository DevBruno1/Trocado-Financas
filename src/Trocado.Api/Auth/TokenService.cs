using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Trocado.Api.Data.Identity;
using Trocado.Core.Responses.Account;

namespace Trocado.Api.Auth;

// Monta e ASSINA o JWT. A assinatura (HMAC-SHA256 com a Key) é o que impede o cliente de
// trocar o "sub" para o Id de outra pessoa: mexeu no token, a assinatura não bate e a Api recusa.
// TimeProvider em vez de DateTime.UtcNow: o teste consegue controlar o relógio (token expirado).
public class TokenService(IOptions<JwtOptions> options, TimeProvider timeProvider)
{
    private readonly JwtOptions _options = options.Value;

    public TokenResponse CreateToken(User user)
    {
        var now = timeProvider.GetUtcNow();
        var expiresAt = now.AddMinutes(_options.ExpirationMinutes);

        // O que vai DENTRO do token. Ele é só assinado, não criptografado: qualquer um consegue
        // ler (jwt.io). Por isso: nada de segredo aqui, só o necessário para identificar o usuário.
        Claim[] claims =
        [
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),         // quem é: vira o UserId
            new(JwtRegisteredClaimNames.Email, user.Email!),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),  // id único do token
        ];

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.Key));

        var token = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            notBefore: now.UtcDateTime,
            expires: expiresAt.UtcDateTime,
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        return new TokenResponse
        {
            AccessToken = new JwtSecurityTokenHandler().WriteToken(token),
            ExpiresAt = expiresAt,
        };
    }
}
