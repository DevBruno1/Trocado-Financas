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
}
