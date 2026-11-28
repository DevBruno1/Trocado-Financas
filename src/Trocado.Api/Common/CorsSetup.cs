namespace Trocado.Api.Common;

// CORS: o navegador só deixa o Blazor (em localhost:5116) chamar a Api (em localhost:5007)
// se a Api disser explicitamente "aceito essa origem". Sem isto, toda chamada é bloqueada.
//
// Origens vêm da configuração (Cors:AllowedOrigins): em dev, as portas do Blazor; no deploy,
// o domínio do site. NUNCA AllowAnyOrigin: qualquer site da internet poderia chamar a Api
// a partir do navegador de quem está logado.
public static class CorsSetup
{
    public const string BlazorPolicy = "blazor";

    public static IServiceCollection AddTrocadoCors(this IServiceCollection services, IConfiguration configuration)
    {
        var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];

        services.AddCors(options => options.AddPolicy(BlazorPolicy, policy => policy
            .WithOrigins(origins)
            .AllowAnyHeader()    // inclui o "Authorization: Bearer ..."
            .AllowAnyMethod())); // GET, POST, PUT, DELETE
        // Sem AllowCredentials: o token vai no header, não em cookie.

        return services;
    }
}
