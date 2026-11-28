using System.Globalization;
using System.Text;
using Trocado.Core.Enums;

namespace Trocado.Api.Reports;

// CSV pensado para o Excel em português, que é onde ele vai ser aberto:
// - separador ";" (no pt-BR a vírgula é o separador decimal: 1250,50)
// - UTF-8 COM BOM (sem ele, o Excel mostra "SalÃ¡rio" no lugar de "Salário")
// - valor sem "R$" e sem ponto de milhar: vira número de verdade na planilha, dá para somar
public static class CsvReportWriter
{
    private static readonly CultureInfo PtBr = new("pt-BR");

    public static byte[] Write(MonthlyReport report)
    {
        var csv = new StringBuilder();
        csv.AppendLine("Data;Descrição;Categoria;Tipo;Valor");

        foreach (var line in report.Transactions)
        {
            var isIncome = line.Type == ETransactionType.Income;
            csv.AppendLine(string.Join(';',
                line.Date.ToString("dd/MM/yyyy", PtBr),
                Cell(line.Description),
                Cell(line.Category),
                isIncome ? "Receita" : "Despesa",
                (isIncome ? line.Amount : -line.Amount).ToString("0.00", PtBr))); // despesa negativa: a soma da coluna dá o saldo
        }

        var preamble = Encoding.UTF8.GetPreamble(); // o BOM
        return [.. preamble, .. Encoding.UTF8.GetBytes(csv.ToString())];
    }

    // Texto livre do usuário (descrição, nome da categoria) precisa de dois cuidados:
    private static string Cell(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        // 1. "CSV injection": uma descrição como =HYPERLINK("http://site-ruim") vira FÓRMULA ao
        //    abrir no Excel. O apóstrofo na frente faz o Excel tratar como texto.
        if (value[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
            value = "'" + value;

        // 2. Se tiver ; aspas ou quebra de linha, vai entre aspas (com aspas internas dobradas)
        return value.IndexOfAny([';', '"', '\n', '\r']) >= 0
            ? $"\"{value.Replace("\"", "\"\"")}\""
            : value;
    }
}
