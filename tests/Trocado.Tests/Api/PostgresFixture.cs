using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Trocado.Api.Data;

namespace Trocado.Tests.Api;

// Sobe UM Postgres de verdade no Docker para todos os testes que usam banco,
// aplica as migrations (as mesmas da produção) e derruba o container no final.
public class PostgresFixture : IAsyncLifetime
{
    // Mesma imagem do compose.yaml
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17").Build();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        await using var context = CreateContext();
        await context.Database.MigrateAsync();
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    // Configurado igual ao Program.cs
    public AppDbContext CreateContext() => new(
        new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(_container.GetConnectionString())
            .UseSnakeCaseNamingConvention()
            .Options);
}

// Todas as classes marcadas com [Collection("Postgres")] dividem o mesmo container
[CollectionDefinition("Postgres")]
public class PostgresCollection : ICollectionFixture<PostgresFixture>;
