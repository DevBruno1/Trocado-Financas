using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Trocado.Api.Data.Identity;
using Trocado.Api.Data.Mappings;
using Trocado.Core.Models;

namespace Trocado.Api.Data;

// IdentityUserContext (e não IdentityDbContext): só as tabelas de usuário. Sem perfis/roles,
// que a v1 não usa (o IdentityDbContext criaria mais 2 tabelas vazias).
// IDataProtectionKeyContext: as chaves que assinam os links de confirmação ficam no BANCO
// (ver Common/ProductionSetup.cs), para sobreviverem ao reinício do container.
public class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityUserContext<User, Guid>(options), IDataProtectionKeyContext
{
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Transaction> Transactions => Set<Transaction>();
    public DbSet<Goal> Goals => Set<Goal>();
    public DbSet<GoalContribution> GoalContributions => Set<GoalContribution>();
    public DbSet<Recurrence> Recurrences => Set<Recurrence>();
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Feedback> Feedbacks => Set<Feedback>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // ⚠️ Obrigatório: é o base que configura as tabelas do Identity (chaves, índices).
        // Sem esta linha, a migration sai quebrada.
        base.OnModelCreating(modelBuilder);

        modelBuilder.RenameIdentityTables();
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
