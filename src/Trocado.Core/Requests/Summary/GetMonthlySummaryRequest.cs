using System.ComponentModel.DataAnnotations;

namespace Trocado.Core.Requests.Summary;

// Por MÊS (e não por período, como nos lançamentos): o limite da categoria é mensal,
// então "gasto vs limite" só faz sentido dentro de um mês fechado.
// Ano e mês OBRIGATÓRIOS, sem "mês atual" como padrão: o Blazor sabe a data local do
// usuário; a Api, em UTC, erraria o mês das 21h às 23h59 do último dia (horário de Brasília).
public class GetMonthlySummaryRequest : Request
{
    [Range(2000, 2100, ErrorMessage = "Informe um ano entre {1} e {2}.")]
    public int Year { get; set; }

    [Range(1, 12, ErrorMessage = "Informe um mês entre {1} e {2}.")]
    public int Month { get; set; }
}
