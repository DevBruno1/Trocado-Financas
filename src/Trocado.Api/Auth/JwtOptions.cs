using System.ComponentModel.DataAnnotations;

namespace Trocado.Api.Auth;

// A seção "Jwt" da configuração. Issuer/Audience/expiração ficam no appsettings.json (não são segredo);
// a Key NUNCA vai para o repositório: dev = user-secrets, Docker = variável de ambiente Jwt__Key.
public class JwtOptions
{
    public const string SectionName = "Jwt";

    // 32 caracteres = 256 bits, o mínimo para HMAC-SHA256. Chave curta = token fácil de forjar.
    [Required, MinLength(32)]
    public string Key { get; set; } = string.Empty;

    [Required]
    public string Issuer { get; set; } = string.Empty;   // quem emitiu o token (esta Api)

    [Required]
    public string Audience { get; set; } = string.Empty; // para quem ele foi emitido (o Blazor)

    // Curto de propósito: o access token não pode ser "cancelado" (a Api não guarda nada dele).
    // Quanto menor, menos tempo dura um token roubado ou a sessão de quem já trocou a senha.
    [Range(1, 1440)]
    public int ExpirationMinutes { get; set; } = 15;

    // O refresh token renova o access token sem pedir a senha. Cada uso gera um novo (com novo prazo),
    // então quem usa o app pelo menos a cada 14 dias não precisa entrar de novo.
    [Range(1, 90)]
    public int RefreshTokenDays { get; set; } = 14;
}
