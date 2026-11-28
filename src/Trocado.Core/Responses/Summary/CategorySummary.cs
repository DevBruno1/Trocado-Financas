using Trocado.Core.Enums;

namespace Trocado.Core.Responses.Summary;

// Uma linha do resumo: quanto saiu (ou entrou) numa categoria no mês, e como isso fica
// em relação ao limite. Os campos calculados ficam aqui para o Blazor só exibir, sem refazer conta.
public class CategorySummary
{
    public long CategoryId { get; set; }
    public string Name { get; set; } = string.Empty;
    public ETransactionType Type { get; set; }
    public decimal Total { get; set; }
    public decimal? MonthlyLimit { get; set; }

    // null = sem limite. Pode ficar negativo: "estourou R$ 50" = −50.
    public decimal? RemainingLimit => MonthlyLimit - Total;

    // % do limite já usado, com 1 casa (ex.: 87.5). null quando não há limite.
    // AwayFromZero: o padrão do Math.Round é o arredondamento BANCÁRIO (no meio exato, vai para o
    // par), que daria 106,25 → 106,2. Na tela, o usuário espera o "da escola": 106,3.
    public decimal? LimitUsedPercent => MonthlyLimit is > 0
        ? Math.Round(Total / MonthlyLimit.Value * 100, 1, MidpointRounding.AwayFromZero)
        : null;

    // Estourou quando PASSA do limite; gastar exatamente o limite ainda está dentro.
    public bool IsOverLimit => MonthlyLimit is not null && Total > MonthlyLimit;
}
