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
        var foreignKey = TransactionEntity().GetForeignKeys().Single(fk => fk.PrincipalEntityType.ClrType == typeof(Category));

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

    [Fact]
    public void Recurrence_IsOptionalForeignKey_ThatKeepsTheTransactionWhenDeleted()
    {
        var foreignKey = TransactionEntity().GetForeignKeys().Single(fk => fk.PrincipalEntityType.ClrType == typeof(Recurrence));

        Assert.False(foreignKey.IsRequired); // lançamento comum não vem de recorrência
        Assert.Equal(DeleteBehavior.SetNull, foreignKey.DeleteBehavior); // excluir a conta não apaga o histórico
    }

    [Fact]
    public void RecurrenceAndMonth_AreUnique_OnlyWhenFilled()
    {
        var index = TransactionEntity().GetIndexes()
            .Single(i => i.Properties.Select(p => p.Name)
                .SequenceEqual([nameof(Transaction.RecurrenceId), nameof(Transaction.RecurrenceMonth)]));

        Assert.True(index.IsUnique); // a mesma conta não é lançada duas vezes no mesmo mês
        Assert.Equal("recurrence_id IS NOT NULL", index.GetFilter());
    }
}
