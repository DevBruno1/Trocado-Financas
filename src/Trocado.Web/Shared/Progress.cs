using MudBlazor;

namespace Trocado.Web.Shared;

// Contas das barras de progresso (metas e orçamento), fora da tela para poder testar.
public static class Progress
{
    // % real, pode passar de 100 ("gastou 106% do limite", "meta em 120%")
    public static decimal Percent(decimal current, decimal target)
        => target <= 0 ? 0 : Math.Round(current / target * 100, 0, MidpointRounding.AwayFromZero);

    // Para a BARRA: entre 0 e 100 (barra não passa do fim nem fica negativa)
    public static double Bar(decimal current, decimal target)
        => (double)Math.Clamp(Percent(current, target), 0, 100);

    // Cor do ORÇAMENTO: tranquilo até 80%, atenção até 100%, estourado acima
    public static Color BudgetColor(decimal spent, decimal limit) => Percent(spent, limit) switch
    {
        > 100 => Color.Error,
        > 80 => Color.Warning,
        _ => Color.Primary,
    };
}
