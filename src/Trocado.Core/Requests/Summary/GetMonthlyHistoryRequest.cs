using System.ComponentModel.DataAnnotations;

namespace Trocado.Core.Requests.Summary;

// Receitas e despesas dos últimos N meses, TERMINANDO no mês informado (ele incluso).
// Mesmo motivo do resumo: ano e mês vêm do Blazor (data local), nunca do relógio UTC da Api.
public class GetMonthlyHistoryRequest : Request
{
    [Range(2000, 2100, ErrorMessage = "Informe um ano entre {1} e {2}.")]
    public int Year { get; set; }

    [Range(1, 12, ErrorMessage = "Informe um mês entre {1} e {2}.")]
    public int Month { get; set; }

    // Teto de 12: o gráfico do painel usa 6, e um limite evita alguém pedir 10 anos numa chamada só
    [Range(1, 12, ErrorMessage = "Informe de {1} a {2} meses.")]
    public int Months { get; set; } = 6;
}
