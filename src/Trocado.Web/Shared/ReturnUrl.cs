namespace Trocado.Web.Shared;

public static class ReturnUrl
{
    // Proteção contra "open redirect": um link malicioso como /login?returnUrl=https://site-falso.com
    // mandaria o usuário, recém-logado, para fora do Trocado. Só aceitamos caminhos internos.
    public static string Sanitize(string? returnUrl)
    {
        if (string.IsNullOrWhiteSpace(returnUrl)
            || !returnUrl.StartsWith('/')
            || returnUrl.StartsWith("//")   // "//site-falso.com" = outro domínio
            || returnUrl.StartsWith("/\\")  // "/\site-falso.com" = outro domínio em alguns navegadores
            || returnUrl.StartsWith("/login", StringComparison.OrdinalIgnoreCase))
            return "/";

        return returnUrl;
    }
}
