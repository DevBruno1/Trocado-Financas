using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Trocado.Core;
using Trocado.Core.Models;

namespace Trocado.Api.Data.Mappings;

public class TransactionMapping : IEntityTypeConfiguration<Transaction>
{
    public void Configure(EntityTypeBuilder<Transaction> builder)
    {
        builder.HasKey(t => t.Id);

        builder.Property(t => t.Amount)
            .IsRequired()
            .HasPrecision(18, 2);

        builder.Property(t => t.Date)
            .IsRequired();

        builder.Property(t => t.Description)
            .HasMaxLength(Configuration.TransactionDescriptionMaxLength);

        builder.Property(t => t.UserId)
            .IsRequired();

        builder.HasOne(t => t.Category)
            .WithMany()
            .HasForeignKey(t => t.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);
        
        builder.HasIndex(t => new { t.UserId, t.Date });

        // Lançamento vindo de conta recorrente. Apagar a recorrência NÃO apaga o histórico:
        // o lançamento fica, só perde a ligação (SetNull).
        builder.HasOne<Recurrence>()
            .WithMany()
            .HasForeignKey(t => t.RecurrenceId)
            .OnDelete(DeleteBehavior.SetNull);

        // A mesma conta, no mesmo mês, uma vez só. É o banco que garante: dois cliques rápidos em
        // "Lançar" (ou duas abas) não viram dois lançamentos. Linhas com NULL não entram na regra.
        builder.HasIndex(t => new { t.RecurrenceId, t.RecurrenceMonth })
            .IsUnique()
            .HasFilter("recurrence_id IS NOT NULL");
    }
}