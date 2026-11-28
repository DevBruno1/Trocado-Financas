using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Trocado.Core.Enums;

namespace Trocado.Api.Reports;

// O relatório em PDF, na mesma linguagem do app: neutros quentes, um acento (pinho),
// sem caixas pesadas, só linhas finas. QuestPDF descreve o documento em C#, como um layout.
public static class PdfReportWriter
{
    private static readonly CultureInfo PtBr = new("pt-BR");

    private const string Ink = "#1C1B19";        // texto
    private const string Muted = "#6B6862";      // texto secundário
    private const string Line = "#E7E4DC";       // linhas finas
    private const string Pine = "#1F3D36";       // acento
    private const string Brass = "#B08D57";      // rótulos
    private const string Brick = "#A33A2B";      // estourou o limite
    private const string Green = "#2F6B4F";      // receitas

    public static byte[] Write(MonthlyReport report)
    {
        var month = new DateOnly(report.Year, report.Month, 1).ToString("MMMM 'de' yyyy", PtBr);
        var title = char.ToUpper(month[0], PtBr) + month[1..];
        var summary = report.Summary;

        return Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(48);
            page.PageColor("#FFFFFF");
            page.DefaultTextStyle(style => style.FontSize(10).FontColor(Ink));

            // ---------- Cabeçalho ----------
            page.Header().PaddingBottom(24).Row(row =>
            {
                row.RelativeItem().Column(col =>
                {
                    col.Item().Text("TROCADO · RELATÓRIO MENSAL").FontSize(8).SemiBold().FontColor(Brass).LetterSpacing(0.12f);
                    col.Item().PaddingTop(4).Text(title).FontSize(24).FontColor(Pine);
                });
                row.ConstantItem(180).AlignRight().AlignBottom().Text(report.UserEmail).FontSize(9).FontColor(Muted);
            });

            page.Content().Column(col =>
            {
                col.Spacing(24);

                // ---------- Os três números ----------
                col.Item().Row(row =>
                {
                    row.Spacing(12);
                    Figure(row.RelativeItem(), "Receitas", summary.TotalIncome, Green);
                    Figure(row.RelativeItem(), "Despesas", summary.TotalExpense, Ink);
                    Figure(row.RelativeItem(), "Saldo", summary.Balance, summary.Balance < 0 ? Brick : Ink);
                });

                // ---------- Por categoria ----------
                col.Item().Column(section =>
                {
                    SectionTitle(section, "Por categoria");
                    section.Item().Table(table =>
                    {
                        table.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(3);
                            c.RelativeColumn(2);
                            c.RelativeColumn(2);
                            c.RelativeColumn(3);
                        });

                        HeaderCell(table, "Categoria");
                        HeaderCell(table, "Total", right: true);
                        HeaderCell(table, "Limite", right: true);
                        HeaderCell(table, "Situação", right: true);

                        foreach (var line in summary.Categories)
                        {
                            var isIncome = line.Type == ETransactionType.Income;
                            BodyCell(table).Text(line.Name);
                            BodyCell(table).AlignRight().Text(Money(line.Total)).FontColor(isIncome ? Green : Ink);
                            BodyCell(table).AlignRight().Text(line.MonthlyLimit is { } limit ? Money(limit) : "—").FontColor(Muted);
                            BodyCell(table).AlignRight().Text(Situation(line))
                                .FontColor(line.IsOverLimit ? Brick : Muted);
                        }
                    });
                });

                // ---------- Lançamentos ----------
                col.Item().Column(section =>
                {
                    SectionTitle(section, $"Lançamentos ({report.Transactions.Count})");

                    if (report.Transactions.Count == 0)
                    {
                        section.Item().PaddingTop(8).Text("Nenhum lançamento neste mês.").FontColor(Muted);
                        return;
                    }

                    section.Item().Table(table =>
                    {
                        table.ColumnsDefinition(c =>
                        {
                            c.ConstantColumn(52);
                            c.RelativeColumn(4);
                            c.RelativeColumn(3);
                            c.RelativeColumn(2);
                        });

                        HeaderCell(table, "Data");
                        HeaderCell(table, "Descrição");
                        HeaderCell(table, "Categoria");
                        HeaderCell(table, "Valor", right: true);

                        foreach (var line in report.Transactions)
                        {
                            var isIncome = line.Type == ETransactionType.Income;
                            BodyCell(table).Text(line.Date.ToString("dd/MM", PtBr)).FontColor(Muted);
                            BodyCell(table).Text(string.IsNullOrWhiteSpace(line.Description) ? "—" : line.Description);
                            BodyCell(table).Text(line.Category).FontColor(Muted);
                            BodyCell(table).AlignRight()
                                .Text($"{(isIncome ? "+" : "−")} {Money(line.Amount)}")
                                .FontColor(isIncome ? Green : Ink);
                        }
                    });
                });
            });

            // ---------- Rodapé ----------
            page.Footer().PaddingTop(16).Row(row =>
            {
                row.RelativeItem().Text($"Gerado em {report.GeneratedAt.ToOffset(TimeSpan.FromHours(-3)):dd/MM/yyyy 'às' HH:mm}")
                    .FontSize(8).FontColor(Muted);
                row.RelativeItem().AlignRight().Text(text =>
                {
                    text.DefaultTextStyle(s => s.FontSize(8).FontColor(Muted));
                    text.Span("Página ");
                    text.CurrentPageNumber();
                    text.Span(" de ");
                    text.TotalPages();
                });
            });
        })).GeneratePdf();
    }

    private static string Money(decimal value) => value.ToString("C", PtBr);

    private static string Situation(Trocado.Core.Responses.Summary.CategorySummary line) => line switch
    {
        { MonthlyLimit: null } => "",
        { IsOverLimit: true } => $"passou {Money(-line.RemainingLimit!.Value)}",
        _ => $"{line.LimitUsedPercent}% usado",
    };

    private static void Figure(IContainer container, string label, decimal value, string color)
        => container.BorderBottom(1).BorderColor(Line).PaddingBottom(10).Column(col =>
        {
            col.Item().Text(label).FontSize(9).FontColor(Muted);
            col.Item().PaddingTop(2).Text(Money(value)).FontSize(18).FontColor(color);
        });

    private static void SectionTitle(ColumnDescriptor section, string title)
        => section.Item().PaddingBottom(6).Text(title).FontSize(12).SemiBold();

    private static void HeaderCell(TableDescriptor table, string text, bool right = false)
    {
        var cell = table.Cell().BorderBottom(1).BorderColor(Ink).PaddingVertical(5);
        (right ? cell.AlignRight() : cell).Text(text).FontSize(8).SemiBold().FontColor(Muted);
    }

    private static IContainer BodyCell(TableDescriptor table)
        => table.Cell().BorderBottom(0.5f).BorderColor(Line).PaddingVertical(5);
}
