using System.Net;
using System.Net.Http.Json;
using System.Text;
using Trocado.Api.Reports;
using Trocado.Core.Enums;
using Trocado.Core.Models;
using Trocado.Core.Responses;
using Trocado.Core.Responses.Summary;

namespace Trocado.Tests.Api.Reports;

public class CsvReportWriterTests
{
    private static MonthlyReport Report(params ReportLine[] lines) => new(
        2026, 11, "ana@teste.com", new MonthlySummary { Year = 2026, Month = 11 }, lines, DateTimeOffset.UtcNow);

    private static string Text(byte[] bytes) => Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);

    [Fact]
    public void StartsWithBom_SoExcelShowsTheAccents()
    {
        var bytes = CsvReportWriter.Write(Report());

        Assert.Equal(Encoding.UTF8.GetPreamble(), bytes[..3]);
        Assert.StartsWith("Data;Descrição;Categoria;Tipo;Valor", Text(bytes));
    }

    [Fact]
    public void Lines_UseBrazilianFormat_AndExpensesAreNegative()
    {
        var csv = Text(CsvReportWriter.Write(Report(
            new ReportLine(new DateOnly(2026, 11, 5), "Salário de novembro", "Salário", ETransactionType.Income, 5000m),
            new ReportLine(new DateOnly(2026, 11, 20), "Feira", "Mercado", ETransactionType.Expense, 1250.5m))));

        // Vírgula decimal e sem "R$"/ponto de milhar: vira número na planilha; despesa negativa = a soma dá o saldo
        Assert.Contains("05/11/2026;Salário de novembro;Salário;Receita;5000,00", csv);
        Assert.Contains("20/11/2026;Feira;Mercado;Despesa;-1250,50", csv);
    }

    [Theory]
    [InlineData("=HYPERLINK(\"http://site-ruim\")")]
    [InlineData("+5511999999999")]
    [InlineData("-2+3")]
    [InlineData("@SUM(A1)")]
    public void FormulaLikeText_IsNeutralized(string description)
    {
        // CSV injection: ao abrir no Excel, isto viraria FÓRMULA. O apóstrofo força texto.
        var csv = Text(CsvReportWriter.Write(Report(
            new ReportLine(new DateOnly(2026, 11, 1), description, "Mercado", ETransactionType.Expense, 1m))));

        Assert.Contains("'" + description[0], csv);
    }

    [Fact]
    public void Separator_QuotesAndLineBreaks_AreEscaped()
    {
        var csv = Text(CsvReportWriter.Write(Report(
            new ReportLine(new DateOnly(2026, 11, 1), "Pão; leite e \"queijo\"", "Mercado", ETransactionType.Expense, 1m))));

        Assert.Contains("\"Pão; leite e \"\"queijo\"\"\"", csv);
    }

    [Fact]
    public void EmptyDescription_IsAnEmptyCell()
    {
        var csv = Text(CsvReportWriter.Write(Report(
            new ReportLine(new DateOnly(2026, 11, 1), null, "Mercado", ETransactionType.Expense, 1m))));

        Assert.Contains("01/11/2026;;Mercado;Despesa;-1,00", csv);
    }
}

public class PdfReportWriterTests
{
    [Fact]
    public void GeneratesAValidPdf_EvenForAnEmptyMonth()
    {
        QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
        var report = new MonthlyReport(2026, 11, "ana@teste.com", new MonthlySummary { Year = 2026, Month = 11 }, [], DateTimeOffset.UtcNow);

        var pdf = PdfReportWriter.Write(report);

        Assert.Equal("%PDF", Encoding.ASCII.GetString(pdf, 0, 4)); // assinatura de todo arquivo PDF
    }

    [Fact]
    public void GeneratesAValidPdf_WithCategoriesOverTheLimit()
    {
        QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
        var summary = new MonthlySummary
        {
            Year = 2026, Month = 11, TotalIncome = 5000m, TotalExpense = 850m,
            Categories =
            [
                new CategorySummary { Name = "Mercado", Type = ETransactionType.Expense, Total = 850m, MonthlyLimit = 800m },
                new CategorySummary { Name = "Salário", Type = ETransactionType.Income, Total = 5000m },
            ],
        };
        var lines = Enumerable.Range(1, 80) // força mais de uma página
            .Select(i => new ReportLine(new DateOnly(2026, 11, 1 + i % 28), $"Compra {i}", "Mercado", ETransactionType.Expense, i))
            .ToList();

        var pdf = PdfReportWriter.Write(new MonthlyReport(2026, 11, "ana@teste.com", summary, lines, DateTimeOffset.UtcNow));

        Assert.Equal("%PDF", Encoding.ASCII.GetString(pdf, 0, 4));
        Assert.True(pdf.Length > 2_000);
    }
}

[Collection("Postgres")]
public class ReportEndpointsTests(PostgresFixture db) : IAsyncLifetime
{
    private HttpClient _client = null!;

    public async Task InitializeAsync() => _client = await db.Api.CreateAuthenticatedClientAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private async Task SeedAsync(HttpClient client)
    {
        var created = await client.PostAsJsonAsync("/v1/categories", new { name = "Mercado", type = ETransactionType.Expense, monthlyLimit = 800m });
        var category = (await created.Content.ReadFromJsonAsync<Response<Category?>>())!.Data!;
        (await client.PostAsJsonAsync("/v1/transactions", new { amount = 850m, date = "2026-11-20", description = "Feira", categoryId = category.Id }))
            .EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync("/v1/transactions", new { amount = 99m, date = "2026-12-01", description = "Outro mês", categoryId = category.Id }))
            .EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Pdf_ReturnsAFile_WithNameAndType()
    {
        await SeedAsync(_client);

        var response = await _client.GetAsync("/v1/reports/monthly?year=2026&month=11&format=pdf");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("trocado-2026-11.pdf", response.Content.Headers.ContentDisposition!.FileNameStar
                                            ?? response.Content.Headers.ContentDisposition.FileName);
        Assert.Equal("%PDF", Encoding.ASCII.GetString((await response.Content.ReadAsByteArrayAsync())[..4]));
    }

    [Fact]
    public async Task Csv_HasOnlyTheMonth_AndOnlyTheUsersData()
    {
        await SeedAsync(_client);
        var other = await db.Api.CreateAuthenticatedClientAsync();
        await SeedAsync(other); // outro usuário com dados no mesmo mês

        var response = await _client.GetAsync("/v1/reports/monthly?year=2026&month=11&format=csv");
        var csv = Encoding.UTF8.GetString(await response.Content.ReadAsByteArrayAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv", response.Content.Headers.ContentType!.MediaType);
        var lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, lines.Length);                       // cabeçalho + 1 lançamento (o de dezembro e o do outro usuário ficam fora)
        Assert.Contains("20/11/2026;Feira;Mercado;Despesa;-850,00", csv);
    }

    [Theory]
    [InlineData("/v1/reports/monthly?year=2026&month=11&format=xlsx")] // formato que não existe
    [InlineData("/v1/reports/monthly?year=2026&month=13&format=pdf")]  // mês inválido
    [InlineData("/v1/reports/monthly?year=2026&month=11")]             // sem formato
    public async Task Invalid_Returns400(string url)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task WithoutToken_Returns401()
    {
        var response = await db.Api.CreateClient().GetAsync("/v1/reports/monthly?year=2026&month=11&format=pdf");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
