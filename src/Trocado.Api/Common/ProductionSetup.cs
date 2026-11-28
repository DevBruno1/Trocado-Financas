using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Trocado.Api.Data;

namespace Trocado.Api.Common;

// Tudo o que só importa com a Api publicada (Render, atrás de proxy), num lugar só.
public static class ProductionSetup
{
    public const string HealthPath = "/health";

    public static IServiceCollection AddTrocadoProduction(this IServiceCollection services, IConfiguration configuration)
    {
        // Health check: "a Api está viva E consegue falar com o banco?". O Render chama esta
        // rota para saber se o deploy subiu; a tarefa agendada também, para o banco não pausar.
        services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database");

        // Chaves de Data Protection NO BANCO. Elas assinam o token do link de confirmação de e-mail.
        // Num container (Render), o disco some a cada reinício, e o plano grátis reinicia sempre
        // que "acorda": com as chaves no disco, todo link já enviado viraria "link inválido".
        services.AddDataProtection()
            .SetApplicationName("Trocado")
            .PersistKeysToDbContext<AppDbContext>();

        // Atrás de proxy (o Render termina o HTTPS e repassa a requisição), a Api enxerga o IP
        // DO PROXY, não o do usuário. Sem isto, o rate limiting do login poria TODOS os usuários
        // na mesma cota (10 logins por minuto para o site inteiro) e o HTTPS pareceria HTTP.
        // Só liga com ReverseProxy:Enabled = true: confiar nesses headers SEM proxy na frente
        // deixaria qualquer um inventar o próprio IP no X-Forwarded-For.
        if (configuration.GetValue<bool>("ReverseProxy:Enabled"))
        {
            services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                // Os IPs internos do proxy (Render) mudam; a Api só recebe tráfego vindo dele.
                options.KnownIPNetworks.Clear();
                options.KnownProxies.Clear();
            });
        }

        return services;
    }

    // Migrations na subida da Api, ligadas por configuração (Database:MigrateOnStartup).
    // Por que aqui e não no pipeline: assim o deploy não precisa da senha do banco no GitHub, e o runner
    // do GitHub nem precisa enxergar o banco. Com UMA instância da Api (plano grátis do Render),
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
        => app.MapHealthChecks(HealthPath).AllowAnonymous(); // sem token: quem chama é o Render e a tarefa agendada
}
