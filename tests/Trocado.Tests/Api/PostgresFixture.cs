using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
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

    // A Api inteira rodando em memória, apontando para este Postgres (testes de endpoint)
    public ApiFactory Api { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        Api = new ApiFactory(_container.GetConnectionString());
    }

    public async Task DisposeAsync()
    {
        await Api.DisposeAsync();
        await _container.DisposeAsync();
    }

    // Configurado igual ao Program.cs
    public AppDbContext CreateContext() => new(
        new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(_container.GetConnectionString())
            .UseSnakeCaseNamingConvention()
            .Options);
}

// Roda o Program.cs de verdade, só trocando a connection string pela do container
public class ApiFactory(string connectionString) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
        => builder.UseSetting("ConnectionStrings:DefaultConnection", connectionString);
}

// Todas as classes marcadas com [Collection("Postgres")] dividem o mesmo container
[CollectionDefinition("Postgres")]
public class PostgresCollection : ICollectionFixture<PostgresFixture>;
