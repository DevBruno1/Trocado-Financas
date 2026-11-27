using System.Text.Json;
using Trocado.Core;
using Trocado.Core.Responses;

namespace Trocado.Tests.Responses;

public class PagedResponseTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [Theory]
    [InlineData(0, 25, 0)]
    [InlineData(1, 25, 1)]
    [InlineData(25, 25, 1)]
    [InlineData(26, 25, 2)]
    [InlineData(53, 25, 3)]   // a armadilha: 53 / 25 em int daria 2
    [InlineData(100, 25, 4)]
    [InlineData(101, 100, 2)]
    public void TotalPages_RoundsUp(int totalCount, int pageSize, int expectedPages)
    {
        var response = new PagedResponse<List<int>>([], totalCount, pageSize: pageSize);

        Assert.Equal(expectedPages, response.TotalPages);
    }

    [Fact]
    public void Constructor_OnlyRequired_UsesDefaults()
    {
        var response = new PagedResponse<List<int>>([1, 2, 3], totalCount: 3);

        Assert.Equal(Configuration.DefaultPageNumber, response.CurrentPage);
        Assert.Equal(Configuration.DefaultPageSize, response.PageSize);
        Assert.Equal(Configuration.DefaultStatusCode, response.StatusCode);
        Assert.True(response.IsSuccess);
    }

    [Fact]
    public void Constructor_PassesStatusAndMessageToBase()
    {
        var response = new PagedResponse<List<int>>(null, 0, statusCode: 400, message: "Erro.");

        Assert.Equal(400, response.StatusCode);
        Assert.Equal("Erro.", response.Message);
        Assert.False(response.IsSuccess);
    }

    [Fact]
    public void Json_RoundTrip_KeepsAllValues()
    {
        var original = new PagedResponse<List<int>>([7, 8], totalCount: 53, currentPage: 3, pageSize: 25);

        var json = JsonSerializer.Serialize(original, Json);
        var copy = JsonSerializer.Deserialize<PagedResponse<List<int>>>(json, Json)!;

        Assert.Equal([7, 8], copy.Data);
        Assert.Equal(53, copy.TotalCount);
        Assert.Equal(3, copy.CurrentPage);
        Assert.Equal(25, copy.PageSize);
        Assert.Equal(3, copy.TotalPages);
    }
}
