using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Trocado.Api.Data;

namespace Trocado.Api.Common;

// Tudo o que só importa com a Api publicada (Azure App Service), num lugar só.
public static class ProductionSetup
{
    public const string HealthPath = "/health";

    public static IServiceCollection AddTrocadoProduction(this IServiceCollection services, IConfiguration configuration)
    {
        // Health check: "a Api está viva E consegue falar com o banco?". O App Service chama esta
        // rota de tempos em tempos e reinicia a instância se ela parar de responder 200.
        services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database");

        // Atrás de proxy (o App Service termina o HTTPS e repassa a requisição), a Api enxerga o IP
        // DO PROXY, não o do usuário. Sem isto, o rate limiting do login poria TODOS os usuários
        // na mesma cota (10 logins por minuto para o site inteiro) e o HTTPS pareceria HTTP.
        // Só liga com ReverseProxy:Enabled = true: confiar nesses headers SEM proxy na frente
        // deixaria qualquer um inventar o próprio IP no X-Forwarded-For.
        if (configuration.GetValue<bool>("ReverseProxy:Enabled"))
        {
            services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                // Os IPs internos do proxy do Azure mudam; o App Service só aceita tráfego vindo dele.
                options.KnownIPNetworks.Clear();
                options.KnownProxies.Clear();
            });
        }

        return services;
    }

    // Migrations na subida da Api, ligadas por configuração (Database:MigrateOnStartup).
    // Por que aqui e não no pipeline: o Postgres do Azure fica fechado para a internet, e o runner
    // do GitHub (IP que muda a cada execução) não conseguiria conectar. Com UMA instância da Api,
    // aplicar na subida é seguro. (Com várias instâncias, viraria um passo separado no deploy.)
    public static async Task ApplyMigrationsIfEnabledAsync(this WebApplication app)
    {
        if (!app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
            return;

        await using var scope = app.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var pending = (await context.Database.GetPendingMigrationsAsync()).ToList();

        if (pending.Count == 0)
            return;

        app.Logger.LogInformation("Aplicando {Count} migration(s): {Migrations}", pending.Count, string.Join(", ", pending));
        await context.Database.MigrateAsync();
    }

    public static WebApplication UseTrocadoProduction(this WebApplication app)
    {
        // Primeiro de todos: os demais middlewares (rate limiting, HTTPS) já veem o IP e o esquema reais
        if (app.Configuration.GetValue<bool>("ReverseProxy:Enabled"))
            app.UseForwardedHeaders();

        if (!app.Environment.IsDevelopment())
        {
            // HSTS: o navegador passa a usar SÓ https neste domínio, mesmo se alguém digitar http://
            app.UseHsts();
            app.UseHttpsRedirection();
        }

        return app;
    }

    public static void MapTrocadoHealth(this WebApplication app)
        => app.MapHealthChecks(HealthPath).AllowAnonymous(); // sem token: quem chama é o Azure
}
