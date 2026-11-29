using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Trocado.Core;
using Trocado.Core.Models;

namespace Trocado.Api.Data.Mappings;

public class RecurrenceMapping : IEntityTypeConfiguration<Recurrence>
{
    public void Configure(EntityTypeBuilder<Recurrence> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Description)
            .IsRequired()
            .HasMaxLength(Configuration.RecurrenceDescriptionMaxLength);

        builder.Property(x => x.Amount)
            .IsRequired()
            .HasPrecision(18, 2);

        builder.Property(x => x.UserId).IsRequired();
        builder.HasIndex(x => x.UserId); // toda consulta filtra por ele

        // Como nos lançamentos: categoria em uso não pode ser apagada (a regra vira 409 no handler)
        builder.HasOne(x => x.Category)
            .WithMany()
            .HasForeignKey(x => x.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        // O dia fica entre 1 e 31 também no banco, não só no request
        builder.ToTable(t => t.HasCheckConstraint("ck_recurrences_day_of_month", "day_of_month BETWEEN 1 AND 31"));
    }
}
