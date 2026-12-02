using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Trocado.Api.Data.Identity;

namespace Trocado.Api.Data.Mappings;

// O Identity define os nomes das tabelas explicitamente ("AspNetUsers"...), e nome explícito
// passa por cima do UseSnakeCaseNamingConvention. No Postgres, maiúsculas obrigam a usar aspas
// em todo SQL ("AspNetUsers"), então renomeamos para o padrão do resto do banco.
public static class IdentityMapping
{
    public static void RenameIdentityTables(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>().ToTable("users");
        modelBuilder.Entity<User>().Property(x => x.FirstName).HasMaxLength(Trocado.Core.Configuration.FirstNameMaxLength);
        modelBuilder.Entity<IdentityUserClaim<Guid>>().ToTable("user_claims");
        modelBuilder.Entity<IdentityUserLogin<Guid>>().ToTable("user_logins");
        modelBuilder.Entity<IdentityUserToken<Guid>>().ToTable("user_tokens");
    }
}
