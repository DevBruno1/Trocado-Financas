using System.Net;
using System.Text;
using System.Text.Json;
using Trocado.Core.Requests.Categories;
using Trocado.Core.Requests.Transactions;
using Trocado.Web.Handlers;
using Trocado.Web.Shared;

namespace Trocado.Tests.Web;

// Os handlers do Blazor só montam a chamada HTTP certa. A "Api" aqui é falsa:
// guarda o que recebeu e devolve o JSON pedido.
internal class RecordingApi(string responseJson = """{"data":null,"statusCode":200}""") : HttpMessageHandler
{
    public HttpRequestMessage? Request { get; private set; }
    public string? Body { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        Request = request;
        Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(responseJson, Encoding.UTF8, "application/json"),
        };
    }

    public ApiClient Client() => new(new HttpClient(this) { BaseAddress = new Uri("http://api/") });
}

public class WebCategoryHandlerTests
{
    [Fact]
    public async Task Update_PutsTheIdInTheRoute_AndNeverSendsUserId()
    {
        var api = new RecordingApi();

        await new CategoryHandler(api.Client()).UpdateAsync(new UpdateCategoryRequest
        {
            Id = 42, Name = "Mercado", MonthlyLimit = 800m, UserId = Guid.NewGuid(),
        });

        Assert.Equal(HttpMethod.Put, api.Request!.Method);
        Assert.Equal("/v1/categories/42", api.Request.RequestUri!.AbsolutePath);
        Assert.DoesNotContain("userId", api.Body!, StringComparison.OrdinalIgnoreCase); // [JsonIgnore]
    }

    [Fact]
    public async Task Delete_UsesTheRoute()
    {
        var api = new RecordingApi();

        await new CategoryHandler(api.Client()).DeleteAsync(new DeleteCategoryRequest { Id = 7 });

        Assert.Equal(HttpMethod.Delete, api.Request!.Method);
        Assert.Equal("/v1/categories/7", api.Request.RequestUri!.AbsolutePath);
    }
}

public class WebAccountHandlerTests
{
    [Fact]
    public async Task DeleteAccount_PostsOnlyThePassword_NeverTheUserId()
    {
        var api = new RecordingApi();

        await new AccountHandler(api.Client()).DeleteAsync(new Trocado.Core.Requests.Account.DeleteAccountRequest
        {
            Password = "minha-senha-1", UserId = Guid.NewGuid(),
        });

        Assert.Equal(HttpMethod.Post, api.Request!.Method);
        Assert.Equal("/v1/account/delete", api.Request.RequestUri!.AbsolutePath);
        Assert.Contains("minha-senha-1", api.Body!);
        Assert.DoesNotContain("userId", api.Body!, StringComparison.OrdinalIgnoreCase); // o dono vem do token
    }

    [Fact]
    public async Task UpdateProfile_PutsOnMe_NeverTheUserId()
    {
        var api = new RecordingApi();

        await new AccountHandler(api.Client()).UpdateProfileAsync(new Trocado.Core.Requests.Account.UpdateProfileRequest
        {
            FirstName = "Bruno", UserId = Guid.NewGuid(),
        });

        Assert.Equal(HttpMethod.Put, api.Request!.Method);
        Assert.Equal("/v1/account/me", api.Request.RequestUri!.AbsolutePath);
        Assert.DoesNotContain("userId", api.Body!, StringComparison.OrdinalIgnoreCase);
    }
}

public class WebTransactionHandlerTests
{
    [Fact]
    public async Task GetByPeriod_SendsDatesInIsoFormat_AndPaging()
    {
        var api = new RecordingApi("""{"data":[],"totalCount":0,"currentPage":1,"pageSize":20,"statusCode":200}""");

        await new TransactionHandler(api.Client()).GetByPeriodAsync(new GetTransactionsByPeriodRequest
        {
            StartDate = new DateOnly(2026, 11, 1), EndDate = new DateOnly(2026, 11, 30), PageNumber = 2, PageSize = 20,
        });

        var query = api.Request!.RequestUri!.Query;
        Assert.Contains("startDate=2026-11-01", query);
        Assert.Contains("endDate=2026-11-30", query);
        Assert.Contains("pageNumber=2", query);
        Assert.Contains("pageSize=20", query);
    }

    [Fact]
    public async Task GetByPeriod_ReadsThePagedEnvelope()
    {
        var api = new RecordingApi("""
            {"data":[{"id":1,"amount":42.9,"date":"2026-11-28","categoryId":3,
                      "category":{"id":3,"name":"Mercado","type":2}}],
             "totalCount":45,"currentPage":2,"pageSize":20,"statusCode":200}
            """);

        var page = await new TransactionHandler(api.Client()).GetByPeriodAsync(new GetTransactionsByPeriodRequest());

        Assert.True(page.IsSuccess);
        Assert.Equal(45, page.TotalCount);
        Assert.Equal(3, page.TotalPages);  // calculado: 45 / 20 arredondado para cima
        var transaction = Assert.Single(page.Data!);
        Assert.Equal("Mercado", transaction.Category.Name);
        Assert.Equal(new DateOnly(2026, 11, 28), transaction.Date);
    }

    [Fact]
    public async Task Create_SendsTheDateAsIso()
    {
        var api = new RecordingApi();

        await new TransactionHandler(api.Client()).CreateAsync(new CreateTransactionRequest
        {
            Amount = 10m, Date = new DateOnly(2026, 11, 5), CategoryId = 1,
        });

        using var json = JsonDocument.Parse(api.Body!);
        Assert.Equal("2026-11-05", json.RootElement.GetProperty("date").GetString());
    }
}

public class MoneyTests
{
    [Theory]
    [InlineData(1250, "R$ 1.250,00")]
    [InlineData(0.5, "R$ 0,50")]
    [InlineData(1234567.89, "R$ 1.234.567,89")]
    public void Format_IsBrazilianReal(decimal value, string expected)
    {
        //   = espaço "não quebrável" que o .NET põe depois do R$; normalizado para comparar
        Assert.Equal(expected, Money.Format(value).Replace(' ', ' '));
    }

    [Fact]
    public void Signed_ShowsPlusForIncome_AndTypographicMinusForExpense()
    {
        Assert.Equal("+ R$ 5.000,00", Money.Signed(5000m, isIncome: true).Replace(' ', ' '));
        Assert.Equal("− R$ 850,00", Money.Signed(850m, isIncome: false).Replace(' ', ' '));
    }
}

public class MonthPeriodTests
{
    private static readonly DateOnly Today = new(2026, 11, 28);

    [Fact]
    public void Parse_ReadsTheUrlValue()
    {
        var month = MonthPeriod.Parse("2027-02", Today);

        Assert.Equal(new DateOnly(2027, 2, 1), month.FirstDay);
        Assert.Equal(new DateOnly(2027, 2, 28), month.LastDay);
        Assert.Equal("2027-02", month.QueryValue);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("2026-13")]
    [InlineData("novembro")]
    public void Parse_InvalidOrMissing_FallsBackToToday(string? value)
    {
        Assert.Equal(new MonthPeriod(2026, 11), MonthPeriod.Parse(value, Today));
    }

    [Fact]
    public void PreviousAndNext_CrossTheYear()
    {
        Assert.Equal(new MonthPeriod(2026, 12), new MonthPeriod(2027, 1).Previous());
        Assert.Equal(new MonthPeriod(2027, 1), new MonthPeriod(2026, 12).Next());
    }

    [Fact]
    public void LeapYear_FebruaryEndsOnThe29th()
    {
        Assert.Equal(new DateOnly(2028, 2, 29), new MonthPeriod(2028, 2).LastDay);
    }

    [Fact]
    public void Label_IsInPortuguese()
    {
        Assert.Equal("novembro de 2026", new MonthPeriod(2026, 11).Label);
    }

    [Fact]
    public void Title_CapitalizesOnlyTheFirstLetter()
    {
        // O CSS "capitalize" daria "Novembro De 2026"
        Assert.Equal("Novembro de 2026", new MonthPeriod(2026, 11).Title);
    }
}
