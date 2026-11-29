using Trocado.Core.Enums;
using Trocado.Core.Requests.Recurrences;
using Trocado.Core.Responses.Recurrences;
using Trocado.Web.Shared;

namespace Trocado.Tests.Web;

// As regras do checklist que só o Blazor sabe: dependem do "hoje" do usuário
public class MonthBillsTests
{
    private static readonly DateOnly Today = new(2026, 11, 15);

    private static RecurrenceOccurrence Bill(int day, decimal expected, decimal? paid = null,
        ETransactionType type = ETransactionType.Expense)
        => new()
        {
            Description = $"Conta {day}", Type = type, ExpectedAmount = expected,
            DueDate = new DateOnly(2026, 11, day),
            TransactionId = paid is null ? null : 1, PaidAmount = paid,
        };

    [Theory]
    [InlineData(10, null, BillStatus.Overdue)]   // venceu ontem ou antes e não foi lançada
    [InlineData(15, null, BillStatus.DueToday)]
    [InlineData(20, null, BillStatus.Upcoming)]
    [InlineData(10, 100.0, BillStatus.Paid)]     // paga, mesmo vencida: não está atrasada
    public void Status_DependsOnTodayAndOnBeingPaid(int day, double? paid, BillStatus expected)
    {
        var bill = Bill(day, 100m, (decimal?)paid);

        Assert.Equal(expected, new MonthBills([bill], Today).StatusOf(bill));
    }

    [Fact]
    public void Totals_UseTheExpectedAmountForPending_AndThePaidAmountForPaid()
    {
        var bills = new MonthBills(
        [
            Bill(5, 180m, paid: 213.47m),  // luz: veio mais cara
            Bill(10, 1500m),               // aluguel: atrasado
            Bill(20, 120m),                // internet: a vencer
            Bill(5, 4200m, type: ETransactionType.Income), // salário: ainda não recebido
        ], Today);

        Assert.Equal(1620m, bills.PendingAmount);
        Assert.Equal(2, bills.PendingCount);
        Assert.Equal(1, bills.OverdueCount);
        Assert.Equal(213.47m, bills.PaidAmount);
        Assert.Equal(4200m, bills.PendingIncomeAmount); // receita não entra no "falta pagar"
    }

    [Theory]
    [InlineData(ETransactionType.Expense, 30.0, "Paga")]
    [InlineData(ETransactionType.Income, 30.0, "Recebida")]
    [InlineData(ETransactionType.Expense, null, "Vence dia 20")]
    public void Label_SpeaksTheLanguageOfTheType(ETransactionType type, double? paid, string expected)
    {
        var bill = Bill(20, 30m, (decimal?)paid, type);

        Assert.Equal(expected, new MonthBills([bill], Today).LabelOf(bill));
    }
}

public class WebRecurrenceHandlerTests
{
    [Fact]
    public async Task Month_SendsYearAndMonth_AndPay_PostsToTheRecurrenceRoute()
    {
        var api = new RecordingApi("""{"data":[],"statusCode":200}""");
        var handler = new Trocado.Web.Handlers.RecurrenceHandler(api.Client());

        await handler.GetByMonthAsync(new GetRecurrencesByMonthRequest { Year = 2026, Month = 11 });
        Assert.Equal("?year=2026&month=11", api.Request!.RequestUri!.Query);

        await handler.PayAsync(new PayRecurrenceRequest
        {
            RecurrenceId = 7, Year = 2026, Month = 11, Amount = 120m, Date = new DateOnly(2026, 11, 10),
        });
        Assert.EndsWith("/v1/recurrences/7/pay", api.Request.RequestUri!.AbsolutePath);
        Assert.Contains("\"amount\":120", api.Body);
    }
}
