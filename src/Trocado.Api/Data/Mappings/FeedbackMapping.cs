using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Trocado.Core;
using Trocado.Core.Models;

namespace Trocado.Api.Data.Mappings;

public class FeedbackMapping : IEntityTypeConfiguration<Feedback>
{
    public void Configure(EntityTypeBuilder<Feedback> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Type).IsRequired();

        builder.Property(x => x.Message)
            .IsRequired()
            .HasMaxLength(Configuration.FeedbackMessageMaxLength);

        builder.Property(x => x.Page)
            .HasMaxLength(Configuration.FeedbackPageMaxLength);

        builder.Property(x => x.CreatedAt).IsRequired();

        builder.Property(x => x.UserId).IsRequired();
        builder.HasIndex(x => x.UserId); // excluir a conta apaga por ele
    }
}
