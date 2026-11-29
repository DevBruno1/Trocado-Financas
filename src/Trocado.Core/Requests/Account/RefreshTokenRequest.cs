using System.ComponentModel.DataAnnotations;

namespace Trocado.Core.Requests.Account;

// Usado na renovação (refresh) e na saída (logout): nos dois, o refresh token identifica a sessão.
// Vai no CORPO, nunca na URL: URLs ficam em logs de servidor e no histórico do navegador.
public class RefreshTokenRequest
{
    [Required(ErrorMessage = "Sessão inválida.")]
    public string RefreshToken { get; set; } = string.Empty;
}
