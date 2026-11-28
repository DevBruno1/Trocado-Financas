using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Trocado.Api.Data;

namespace Trocado.Tests.Api.Endpoints;

// O que só importa com a Api publicada: health check, migrations na subida e proxy reverso.
[Collection("Postgres")]
public class ProductionTests(PostgresFixture db)
{
    [Fact]
    public async Task Health_Returns200_WithoutToken()
    {
        // Quem chama é o Azure, que não tem login
        var response = await db.Api.CreateClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task MigrateOnStartup_CreatesTheWholeSchema_OnAnEmptyDatabase()
    {
        // Um banco NOVO, vazio, no mesmo container: como o Postgres do Azure no primeiro deploy
        var emptyDatabase = new NpgsqlConnectionStringBuilder(db.ConnectionString)
        {
            Database = $"trocado_deploy_{Guid.NewGuid():N}",
        }.ConnectionString;

        await using var factory = db.Api.WithWebHostBuilder(b => b
            .UseSetting("ConnectionStrings:DefaultConnection", emptyDatabase)
            .UseSetting("Database:MigrateOnStartup", "true"));

        // Subir a Api já aplica as migrations; o /health confirma que ela fala com o banco
        var health = await factory.CreateClient().GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);

        await using var context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(emptyDatabase).UseSnakeCaseNamingConvention().Options);
        Assert.Empty(await context.Database.GetPendingMigrationsAsync());

        // E a Api funciona de ponta a ponta nesse banco novo
        var register = await factory.CreateClient().PostAsJsonAsync("/v1/account/register",
            new { email = "primeiro@teste.com", password = "senha-forte-1", confirmPassword = "senha-forte-1" });
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);
    }

    // Login com e-mail que não existe: rápido, não cria nada, e conta para o rate limiting
    private static Task<HttpResponseMessage> LoginFromAsync(HttpClient client, string? forwardedFor)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/v1/account/login")
        {
            Content = JsonContent.Create(new { email = $"x{Guid.NewGuid():N}@teste.com", password = "x" }),
        };
        if (forwardedFor is not null)
            request.Headers.Add("X-Forwarded-For", forwardedFor);
        return client.SendAsync(request);
    }

    [Fact]
    public async Task BehindProxy_RateLimitIsPerRealUserIp()
    {
        // No Azure, todos chegam pelo IP do proxy; o IP real vem no X-Forwarded-For.
        // Com o proxy ligado, cada usuário tem a SUA cota.
        await using var factory = db.Api.WithWebHostBuilder(b => b
            .UseSetting("ReverseProxy:Enabled", "true")
            .UseSetting("RateLimiting:AuthPermitLimit", "2"));
        var client = factory.CreateClient();

        await LoginFromAsync(client, "203.0.113.10");
        await LoginFromAsync(client, "203.0.113.10");

        Assert.Equal(HttpStatusCode.TooManyRequests, (await LoginFromAsync(client, "203.0.113.10")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginFromAsync(client, "198.51.100.7")).StatusCode); // outro usuário: livre
    }

    [Fact]
    public async Task WithoutProxy_ForwardedHeaderIsIgnored_SoItCannotBeUsedToDodgeTheLimit()
    {
        // Sem proxy na frente, o header é lixo que qualquer um escreve: trocar o "IP" a cada
        // tentativa NÃO pode zerar a cota
        await using var factory = db.Api.WithWebHostBuilder(b => b
            .UseSetting("ReverseProxy:Enabled", "false")
            .UseSetting("RateLimiting:AuthPermitLimit", "2"));
        var client = factory.CreateClient();

        await LoginFromAsync(client, "203.0.113.1");
        await LoginFromAsync(client, "203.0.113.2");

        Assert.Equal(HttpStatusCode.TooManyRequests, (await LoginFromAsync(client, "203.0.113.3")).StatusCode);
    }
}
