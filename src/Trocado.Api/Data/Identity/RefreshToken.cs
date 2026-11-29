namespace Trocado.Api.Data.Identity;

// Um refresh token emitido. O valor em si NUNCA é gravado: só o hash (SHA-256), como uma senha.
// Se o banco vazar, quem copiar a tabela não consegue usar nenhum desses tokens.
public class RefreshToken
{
    public long Id { get; set; }
    public Guid UserId { get; set; }
    public string TokenHash { get; set; } = string.Empty;

    // "Família" = uma sessão (um login). Cada renovação gera um token novo na MESMA família.
    // Se um token já trocado aparecer de novo, alguém copiou: a família inteira é revogada.
    public Guid FamilyId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }

    // Preenchidos quando o token deixa de valer, e por quê (ver RefreshTokenService.Reasons)
    public DateTimeOffset? RevokedAt { get; set; }
    public string? RevokedReason { get; set; }

    // Controle de concorrência (a coluna de sistema xmin do Postgres): duas abas trocando
    // o MESMO token ao mesmo tempo → a segunda gravação falha, em vez de gerar dois tokens válidos
    public uint Version { get; set; }
}
