using System.Security.Claims;
using System.Text;
using System.Text.Json;

namespace Trocado.Web.Auth;

// Lê o CONTEÚDO do JWT (o "payload", a parte do meio) para o Blazor saber o e-mail e quando
// o token expira. NÃO confere a assinatura, e nem precisa: a chave fica só na Api, e é a Api
// que recusa token alterado. Aqui é só para a tela; quem decide o acesso continua sendo a Api.
public static class JwtParser
{
    public static IReadOnlyList<Claim> ReadClaims(string token)
    {
        var parts = token.Split('.');
        if (parts.Length != 3)
            return [];

        try
        {
            using var json = JsonDocument.Parse(DecodeBase64Url(parts[1]));
            var claims = new List<Claim>();

            foreach (var property in json.RootElement.EnumerateObject())
            {
                if (property.Value.ValueKind == JsonValueKind.Array)
                    claims.AddRange(property.Value.EnumerateArray().Select(v => new Claim(property.Name, v.ToString())));
                else
                    claims.Add(new Claim(property.Name, property.Value.ToString()));
            }

            return claims;
        }
        catch (Exception e) when (e is FormatException or JsonException)
        {
            return []; // token corrompido: tratado como "não logado"
        }
    }

    // "exp" = segundos desde 01/01/1970 (Unix time), em UTC
    public static DateTimeOffset? ReadExpiration(IEnumerable<Claim> claims)
    {
        var exp = claims.FirstOrDefault(c => c.Type == "exp")?.Value;
        return long.TryParse(exp, out var seconds) ? DateTimeOffset.FromUnixTimeSeconds(seconds) : null;
    }

    // Base64URL = Base64 com "-" e "_" no lugar de "+" e "/", e sem o "=" do final
    private static byte[] DecodeBase64Url(string value)
    {
        var base64 = value.Replace('-', '+').Replace('_', '/');
        base64 = base64.PadRight(base64.Length + (4 - base64.Length % 4) % 4, '=');
        return Convert.FromBase64String(base64);
    }
}
