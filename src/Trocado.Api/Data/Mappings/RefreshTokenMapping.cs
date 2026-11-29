using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Trocado.Api.Data.Identity;

namespace Trocado.Api.Data.Mappings;

public class RefreshTokenMapping : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.HasKey(x => x.Id);

        // SHA-256 em hexadecimal = sempre 64 caracteres. Único: a renovação busca por ele.
        builder.Property(x => x.TokenHash).IsRequired().HasMaxLength(64).IsFixedLength();
        builder.HasIndex(x => x.TokenHash).IsUnique();

        builder.Property(x => x.RevokedReason).HasMaxLength(20);

        // uint + IsRowVersion: o Npgsql mapeia para a coluna de sistema xmin (não cria coluna nova)
        builder.Property(x => x.Version).IsRowVersion();

        // Revogar a família e "sair de todos os aparelhos" filtram por estes
        builder.HasIndex(x => x.FamilyId);
        builder.HasIndex(x => x.UserId);

        // Diferente dos lançamentos (sem FK, ver bloco 4): aqui a FK para users existe.
        // Apagar o usuário apaga as sessões dele.
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
