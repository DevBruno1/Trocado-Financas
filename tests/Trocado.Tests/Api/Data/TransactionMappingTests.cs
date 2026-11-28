using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Trocado.Api.Data;
using Trocado.Core;
using Trocado.Core.Models;

namespace Trocado.Tests.Api.Data;

// Igual ao CategoryMappingTests: confere a "planta" do banco, sem precisar do Postgres.
public class TransactionMappingTests
{
    private static IEntityType TransactionEntity()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=nao-conecta")
            .UseSnakeCaseNamingConvention()
            .Options;

        using var context = new AppDbContext(options);
        return context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(Transaction))!;
    }

    [Fact]
    public void Table_UsesSnakeCaseName()
    {
        Assert.Equal("transactions", TransactionEntity().GetTableName());
    }

    [Fact]
    public void Amount_IsRequiredWithTwoDecimalPlaces()
    {
        var amount = TransactionEntity().FindProperty(nameof(Transaction.Amount))!;

        Assert.False(amount.IsNullable);
        Assert.Equal(18, amount.GetPrecision());
        Assert.Equal(2, amount.GetScale());
    }

    [Fact]
    public void Date_IsRequiredDateColumn_WithoutTime()
    {
        var date = TransactionEntity().FindProperty(nameof(Transaction.Date))!;

        Assert.False(date.IsNullable);
        Assert.Equal("date", date.GetColumnType()); // e não "timestamp": sem hora, sem fuso
    }

    [Fact]
    public void Description_IsOptionalWithSameLimitAsRequest()
    {
        var description = TransactionEntity().FindProperty(nameof(Transaction.Description))!;

        Assert.True(description.IsNullable);
        Assert.Equal(Configuration.TransactionDescriptionMaxLength, description.GetMaxLength());
    }

    [Fact]
    public void Category_IsRequiredForeignKey_ThatRestrictsDelete()
    {
        var foreignKey = TransactionEntity().GetForeignKeys().Single();

        Assert.Equal(typeof(Category), foreignKey.PrincipalEntityType.ClrType);
        Assert.Equal(nameof(Transaction.CategoryId), foreignKey.Properties.Single().Name);
        Assert.True(foreignKey.IsRequired);
        // Apagar a categoria NÃO pode levar os lançamentos junto (o padrão do EF seria Cascade)
        Assert.Equal(DeleteBehavior.Restrict, foreignKey.DeleteBehavior);
    }

    [Fact]
    public void UserIdAndDate_HaveNonUniqueIndex_InThatOrder()
    {
        var index = TransactionEntity().GetIndexes()
            .Single(i => i.Properties.Select(p => p.Name)
                .SequenceEqual([nameof(Transaction.UserId), nameof(Transaction.Date)]));

        Assert.False(index.IsUnique); // dois lançamentos no mesmo dia são normais
    }
}
