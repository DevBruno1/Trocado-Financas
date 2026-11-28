using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Trocado.Api.Data;
using Trocado.Core;
using Trocado.Core.Enums;
using Trocado.Core.Models;

namespace Trocado.Tests.Api.Data;

// Confere a "planta" do banco sem precisar do Postgres (igual aos outros MappingTests)
public class GoalMappingTests
{
    private static IModel Model()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=nao-conecta")
            .UseSnakeCaseNamingConvention()
            .Options;

        using var context = new AppDbContext(options);
        return context.GetService<IDesignTimeModel>().Model;
    }

    private static IEntityType Goal() => Model().FindEntityType(typeof(Goal))!;
    private static IEntityType Contribution() => Model().FindEntityType(typeof(GoalContribution))!;

    [Fact]
    public void Tables_UseSnakeCaseNames()
    {
        Assert.Equal("goals", Goal().GetTableName());
        Assert.Equal("goal_contributions", Contribution().GetTableName());
    }

    [Fact]
    public void Name_IsRequiredWithSameLimitAsRequest()
    {
        var name = Goal().FindProperty(nameof(Trocado.Core.Models.Goal.Name))!;

        Assert.False(name.IsNullable);
        Assert.Equal(Configuration.GoalNameMaxLength, name.GetMaxLength());
    }

    [Fact]
    public void MoneyColumns_HaveTwoDecimalPlaces()
    {
        var target = Goal().FindProperty(nameof(Trocado.Core.Models.Goal.TargetAmount))!;
        var amount = Contribution().FindProperty(nameof(GoalContribution.Amount))!;

        Assert.Equal((18, 2), (target.GetPrecision(), target.GetScale()));
        Assert.Equal((18, 2), (amount.GetPrecision(), amount.GetScale()));
    }

    [Fact]
    public void Deadline_IsOptionalDateColumn()
    {
        var deadline = Goal().FindProperty(nameof(Trocado.Core.Models.Goal.Deadline))!;

        Assert.True(deadline.IsNullable);
        Assert.Equal("date", deadline.GetColumnType());
    }

    [Fact]
    public void CurrentAmount_IsNotAColumn()
    {
        // Calculado, nunca guardado: se um dia alguém der "set" nele, este teste avisa
        Assert.Null(Goal().FindProperty(nameof(Trocado.Core.Models.Goal.CurrentAmount)));
    }

    [Fact]
    public void Contributions_BelongToGoal_AndAreDeletedWithIt()
    {
        var foreignKey = Contribution().GetForeignKeys().Single();

        Assert.Equal(typeof(Goal), foreignKey.PrincipalEntityType.ClrType);
        Assert.Equal(nameof(GoalContribution.GoalId), foreignKey.Properties.Single().Name);
        Assert.True(foreignKey.IsRequired);
        // O contrário da categoria (Restrict): aporte não tem valor sem a meta
        Assert.Equal(DeleteBehavior.Cascade, foreignKey.DeleteBehavior);
        // Sem navegação de volta (aporte → meta): evita o ciclo no JSON
        Assert.Null(foreignKey.DependentToPrincipal);
    }

    [Fact]
    public void Goals_HaveIndexOnUserId()
    {
        Assert.Contains(Goal().GetIndexes(),
            i => i.Properties.Select(p => p.Name).SequenceEqual([nameof(Trocado.Core.Models.Goal.UserId)]));
    }

    [Fact]
    public void ContributionType_IsStoredAsInteger()
    {
        var type = Contribution().FindProperty(nameof(GoalContribution.Type))!;

        Assert.Equal(typeof(EContributionType), type.ClrType);
        Assert.Equal("integer", type.GetColumnType());
    }
}
