using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Trocado.Api.Data;
using Trocado.Api.Data.Identity;

namespace Trocado.Api.Auth;

// Emite, troca (rotação) e revoga refresh tokens.
//
// Rotação: cada renovação devolve um token NOVO e invalida o usado. Assim, um token copiado vale
// no máximo até o dono renovar; e se o token antigo aparecer de novo depois disso, é sinal de
// que alguém copiou → a sessão inteira (a família) cai, para o dono e para o invasor.
public class RefreshTokenService(AppDbContext context, IOptions<JwtOptions> options, TimeProvider timeProvider,
    ILogger<RefreshTokenService> logger)
{
    public static class Reasons
    {
        public const string Rotated = "rotated";               // trocado por um novo (uso normal)
        public const string Logout = "logout";                 // a pessoa clicou em Sair
        public const string PasswordReset = "password-reset";  // trocou a senha: todas as sessões caem
        public const string Reuse = "reuse";                   // token velho reapareceu: família revogada
    }

    // Duas abas abertas podem renovar com o MESMO token quase juntas: a segunda chega com um token
    // que acabou de ser trocado. Dentro desta janela, isso é corrida, não roubo: recusa sem derrubar
    // a sessão (a aba lê o token novo que a outra gravou).
    public static readonly TimeSpan ReuseGracePeriod = TimeSpan.FromSeconds(30);

    private readonly JwtOptions _options = options.Value;

    public async Task<(string Token, DateTimeOffset ExpiresAt)> IssueAsync(Guid userId, Guid? familyId = null)
    {
        var now = timeProvider.GetUtcNow();

        // Faxina: os tokens VENCIDOS deste usuário não servem nem para detectar reuso (vencido já é recusado)
        await context.RefreshTokens
            .Where(x => x.UserId == userId && x.ExpiresAt < now)
            .ExecuteDeleteAsync();

        // 32 bytes aleatórios de um gerador criptográfico (não o Random comum, que é previsível)
        var token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var expiresAt = now.AddDays(_options.RefreshTokenDays);

        context.RefreshTokens.Add(new RefreshToken
        {
            UserId = userId,
            TokenHash = Hash(token),
            FamilyId = familyId ?? Guid.NewGuid(), // sem família = login novo = sessão nova
            CreatedAt = now,
            ExpiresAt = expiresAt,
        });
        await context.SaveChangesAsync();

        return (token, expiresAt);
    }

    // Troca o token por um novo, na mesma família. null = recusado (inválido, vencido, revogado ou reusado).
    public async Task<(Guid UserId, string Token, DateTimeOffset ExpiresAt)?> RotateAsync(string token)
    {
        var now = timeProvider.GetUtcNow();
        var hash = Hash(token);
        var current = await context.RefreshTokens.SingleOrDefaultAsync(x => x.TokenHash == hash);

        if (current is null || current.ExpiresAt <= now)
            return null;

        if (current.RevokedAt is { } revokedAt)
        {
            var isReuse = current.RevokedReason == Reasons.Rotated && now - revokedAt > ReuseGracePeriod;
            if (isReuse)
            {
                logger.LogWarning("Refresh token reutilizado: sessão {FamilyId} do usuário {UserId} revogada",
                    current.FamilyId, current.UserId);
                await RevokeAsync(x => x.FamilyId == current.FamilyId, Reasons.Reuse);
            }

            return null;
        }

        current.RevokedAt = now;
        current.RevokedReason = Reasons.Rotated;

        try
        {
            // Grava a revogação ANTES de emitir: se outra requisição trocou este mesmo token
            // agora há pouco, o xmin mudou e esta gravação falha
            await context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return null; // a outra requisição venceu; esta aba vai ler o token que ela gravou
        }

        var (newToken, expiresAt) = await IssueAsync(current.UserId, current.FamilyId);
        return (current.UserId, newToken, expiresAt);
    }

    // Sair: derruba a sessão deste token (a família), não as de outros aparelhos
    public async Task RevokeSessionAsync(string token)
    {
        var hash = Hash(token);
        var current = await context.RefreshTokens.AsNoTracking().SingleOrDefaultAsync(x => x.TokenHash == hash);
        if (current is not null)
            await RevokeAsync(x => x.FamilyId == current.FamilyId, Reasons.Logout);
    }

    // Trocou a senha: todas as sessões de todos os aparelhos caem
    public Task RevokeAllAsync(Guid userId, string reason)
        => RevokeAsync(x => x.UserId == userId, reason);

    // UPDATE direto no banco, só nos que ainda valem (os já revogados mantêm o motivo original)
    private Task RevokeAsync(System.Linq.Expressions.Expression<Func<RefreshToken, bool>> filter, string reason)
    {
        var now = timeProvider.GetUtcNow();
        return context.RefreshTokens
            .Where(filter)
            .Where(x => x.RevokedAt == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.RevokedAt, now)
                .SetProperty(x => x.RevokedReason, reason));
    }

    // SHA-256 basta aqui (para senha, não): o token já tem 256 bits aleatórios, não dá para
    // adivinhar por tentativa, então não precisa de um hash lento como o do Identity
    private static string Hash(string token)
        => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
