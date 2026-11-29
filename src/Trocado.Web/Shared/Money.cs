using System.Globalization;

namespace Trocado.Web.Shared;

public static class Money
{
    private static readonly CultureInfo PtBr = new("pt-BR");

    // R$ 1.250,00 — sempre em pt-BR, independentemente da cultura da thread
    public static string Format(decimal value) => value.ToString("C", PtBr);

    // Com sinal explícito, para extratos: "+ R$ 5.000,00" / "− R$ 850,00" (sinal de menos tipográfico)
    public static string Signed(decimal value, bool isIncome)
        => $"{(isIncome ? "+" : "−")} {Format(Math.Abs(value))}";

    // Curto, para o eixo dos gráficos: "R$ 850", "R$ 1,5 mil", "R$ 12 mil"
    public static string Compact(decimal value) => Math.Abs(value) switch
    {
        < 1000 => $"R$ {value.ToString("0", PtBr)}",
        < 10000 => $"R$ {(value / 1000).ToString("0.#", PtBr)} mil",
        _ => $"R$ {(value / 1000).ToString("0", PtBr)} mil",
    };
}
