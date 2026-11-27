using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Trocado.Api.Data;
using Trocado.Core;
using Trocado.Core.Models;

namespace Trocado.Tests.Api.Data;

// Estes testes NÃO precisam do Postgres rodando: o EF monta o "modelo" (a planta do banco)
// só lendo o AppDbContext e os mappings. Conferimos a planta, não o banco.
public class CategoryMappingTests
{
    private static IEntityType CategoryEntity()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=nao-conecta") // nunca abre conexão; só define o "dialeto" Postgres
            .UseSnakeCaseNamingConvention() // igual ao Program.cs
            .Options;

        using var context = new AppDbContext(options);

        // O modelo de design-time guarda tudo que a migration vai usar (tipos, tamanhos, índices)
        var model = context.GetService<IDesignTimeModel>().Model;
        return model.FindEntityType(typeof(Category))!;
    }

    [Fact]
    public void Table_UsesSnakeCaseName()
    {
        Assert.Equal("categories", CategoryEntity().GetTableName());
    }

    [Fact]
    public void Columns_UseSnakeCaseNames()
    {
        var entity = CategoryEntity();
        var table = StoreObjectIdentifier.Table("categories");

        Assert.Equal("monthly_limit", entity.FindProperty(nameof(Category.MonthlyLimit))!.GetColumnName(table));
        Assert.Equal("user_id", entity.FindProperty(nameof(Category.UserId))!.GetColumnName(table));
    }

    [Fact]
    public void Name_IsRequiredVarcharWithSameLimitAsRequest()
    {
        var name = CategoryEntity().FindProperty(nameof(Category.Name))!;

        Assert.False(name.IsNullable);
        Assert.Equal(Configuration.CategoryNameMaxLength, name.GetMaxLength());
        Assert.Equal($"character varying({Configuration.CategoryNameMaxLength})", name.GetColumnType());
    }

    [Fact]
    public void MonthlyLimit_IsOptionalWithTwoDecimalPlaces()
    {
        var limit = CategoryEntity().FindProperty(nameof(Category.MonthlyLimit))!;

        Assert.True(limit.IsNullable);
        Assert.Equal(18, limit.GetPrecision());
        Assert.Equal(2, limit.GetScale());
    }

    [Fact]
    public void Id_IsGeneratedByTheDatabase()
    {
        var id = CategoryEntity().FindProperty(nameof(Category.Id))!;

        Assert.True(id.IsPrimaryKey());
        Assert.Equal(ValueGenerated.OnAdd, id.ValueGenerated);
    }

    [Fact]
    public void UserIdAndName_HaveUniqueIndex()
    {
        var index = CategoryEntity().GetIndexes()
            .Single(i => i.Properties.Select(p => p.Name)
                .SequenceEqual([nameof(Category.UserId), nameof(Category.Name)]));

        Assert.True(index.IsUnique);
    }
}
