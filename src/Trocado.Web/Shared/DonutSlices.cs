namespace Trocado.Web.Shared;

public record DonutSlice(string Name, decimal Total, int Percent);

// Monta as fatias do gráfico de rosca "Para onde foi" a partir dos gastos por categoria.
// Fica fora da página para ser testada sem renderizar nada.
public static class DonutSlices
{
    public const string OthersName = "Outras";

    // Até `max` fatias com nome (as maiores) e o resto somado em "Outras":
    // uma rosca com 12 fatias finas não se lê.
    public static List<DonutSlice> Build(IEnumerable<(string Name, decimal Total)> items, int max = 5)
    {
        var spent = items.Where(x => x.Total > 0).OrderByDescending(x => x.Total).ToList();
        var named = spent.Take(max).ToList();
        if (spent.Count > max)
            named.Add((OthersName, spent.Skip(max).Sum(x => x.Total)));

        var total = named.Sum(x => x.Total);
        var percents = WholePercents(named.Select(x => x.Total).ToList(), total);

        return named.Select((x, i) => new DonutSlice(x.Name, x.Total, percents[i])).ToList();
    }

    // Porcentagens inteiras que SOMAM 100 (método do maior resto). Arredondar cada uma sozinha
    // pode dar 99% ou 101% no total: três fatias iguais virariam 33 + 33 + 33.
    // Aqui, cada uma recebe a parte inteira e os pontos que faltam vão para os maiores restos.
    private static int[] WholePercents(List<decimal> values, decimal total)
    {
        if (total <= 0)
            return new int[values.Count];

        var exact = values.Select(v => v / total * 100).ToList();
        var result = exact.Select(x => (int)Math.Floor(x)).ToArray();
        var missing = 100 - result.Sum();

        foreach (var i in exact.Select((x, i) => (Remainder: x - Math.Floor(x), Index: i))
                     .OrderByDescending(x => x.Remainder).ThenBy(x => x.Index)
                     .Take(missing)
                     .Select(x => x.Index))
        {
            result[i]++;
        }

        return result;
    }
}
