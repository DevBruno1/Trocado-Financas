using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Trocado.Core;
using Trocado.Core.Models;

namespace Trocado.Api.Data.Mappings;

public class GoalMapping : IEntityTypeConfiguration<Goal>
{
    public void Configure(EntityTypeBuilder<Goal> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(Configuration.GoalNameMaxLength);

        builder.Property(x => x.TargetAmount)
            .IsRequired()
            .HasPrecision(18, 2);

        // Deadline: nada a configurar, o DateOnly? já a deixa opcional (coluna date nullable)

        builder.Property(x => x.UserId)
            .IsRequired();

        builder.HasIndex(x => x.UserId); // toda listagem filtra por ele

        // O CONTRÁRIO da categoria: aporte não tem valor sem a meta, então apagar a meta
        // apaga os aportes. (Lançamento tem valor sem a categoria → lá é Restrict.)
        // Cascade já é o padrão do EF para FK obrigatória; escrito para mostrar que foi decisão.
        builder.HasMany(x => x.Contributions)
            .WithOne()
            .HasForeignKey(x => x.GoalId)
            .OnDelete(DeleteBehavior.Cascade);

        // CurrentAmount: sem Ignore. Propriedade só com get o EF já não mapeia.
    }
}
