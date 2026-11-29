using Trocado.Web.Shared;

namespace Trocado.Tests.Web;

// Regras do gráfico de rosca do painel: puras, sem renderizar nada
public class DonutSlicesTests
{
    [Fact]
    public void KeepsTheFiveBiggest_AndSumsTheRestIntoOthers()
    {
        var slices = DonutSlices.Build(
        [
            ("Aluguel", 1500m), ("Mercado", 900m), ("Lazer", 300m), ("Transporte", 290m),
            ("Saúde", 240m), ("Educação", 189m), ("Assinaturas", 55.90m),
        ]);

        Assert.Equal(["Aluguel", "Mercado", "Lazer", "Transporte", "Saúde", "Outras"], slices.Select(x => x.Name));
        Assert.Equal(244.90m, slices[^1].Total); // Educação + Assinaturas
    }

    [Fact]
    public void IgnoresCategoriesWithoutSpending_AndOrdersBiggestFirst()
    {
        var slices = DonutSlices.Build([("Lazer", 100m), ("Viagem", 0m), ("Aluguel", 900m)]);

        Assert.Equal(["Aluguel", "Lazer"], slices.Select(x => x.Name));
    }

    [Fact]
    public void FiveOrFewer_HasNoOthersSlice()
    {
        var slices = DonutSlices.Build([("A", 1m), ("B", 1m), ("C", 1m), ("D", 1m), ("E", 1m)]);

        Assert.DoesNotContain(slices, x => x.Name == DonutSlices.OthersName);
    }

    [Theory]
    [InlineData(new[] { 1, 1, 1 })]          // 33,3% cada: arredondar sozinho daria 99%
    [InlineData(new[] { 1, 1, 1, 1, 1, 1 })] // 16,7% cada: daria 102%
    [InlineData(new[] { 1500, 900, 300, 290, 240, 245 })]
    public void Percents_AlwaysAddUpTo100(int[] totals)
    {
        var slices = DonutSlices.Build(totals.Select((t, i) => ($"Cat{i}", (decimal)t)));

        Assert.Equal(100, slices.Sum(x => x.Percent));
    }

    [Fact]
    public void Percents_ThreeEqualSlices_GiveTheExtraPointToTheFirst()
    {
        var slices = DonutSlices.Build([("A", 10m), ("B", 10m), ("C", 10m)]);

        Assert.Equal([34, 33, 33], slices.Select(x => x.Percent));
    }

    [Fact]
    public void NoSpending_ReturnsNoSlices()
    {
        Assert.Empty(DonutSlices.Build([("Mercado", 0m)]));
    }
}

public class MoneyCompactTests
{
    [Theory]
    [InlineData(0, "R$ 0")]
    [InlineData(850, "R$ 850")]
    [InlineData(1500, "R$ 1,5 mil")]
    [InlineData(3000, "R$ 3 mil")]
    [InlineData(12400, "R$ 12 mil")]
    public void Formats_ShortForTheChartAxis(decimal value, string expected)
    {
        Assert.Equal(expected, Money.Compact(value));
    }
}
