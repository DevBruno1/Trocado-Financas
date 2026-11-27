using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Trocado.Core;
using Trocado.Core.Models;

namespace Trocado.Api.Data.Mappings;

public class CategoryMapping : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        // Nome da tabela e das colunas vêm do UseSnakeCaseNamingConvention (Program.cs):
        // tabela "categories", colunas "id", "name", "monthly_limit", "user_id"...
        builder.HasKey(x => x.Id);

        // Sem HasColumnType: com HasMaxLength o Npgsql já gera varchar(50).
        builder.Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(Configuration.CategoryNameMaxLength);

        builder.Property(x => x.Type)
            .IsRequired();

        builder.Property(x => x.MonthlyLimit)
            .HasPrecision(18, 2);

        builder.Property(x => x.UserId)
            .IsRequired();

        builder.HasIndex(x => new { x.UserId, x.Name }).IsUnique();
    }
}
