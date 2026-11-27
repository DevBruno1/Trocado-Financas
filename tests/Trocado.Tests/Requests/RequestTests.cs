using System.Text.Json;
using Trocado.Core;
using Trocado.Core.Requests;

namespace Trocado.Tests.Requests;

public class RequestTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    // Request e PagedRequest são abstratos: para testar, criamos um "filho" só aqui
    private class SampleRequest : PagedRequest;

    [Fact]
    public void PagedRequest_StartsWithDefaults()
    {
        var request = new SampleRequest();

        Assert.Equal(Configuration.DefaultPageNumber, request.PageNumber);
        Assert.Equal(Configuration.DefaultPageSize, request.PageSize);
    }

    [Fact]
    public void PagedRequest_Defaults_AreValid()
    {
        Assert.Empty(Validation.ErrorsOf(new SampleRequest()));
    }

    [Theory]
    [InlineData(0, 25, "A página deve ser maior que zero.")]
    [InlineData(1, 0, "A página deve ter entre 1 e 100 itens.")]
    [InlineData(1, 101, "A página deve ter entre 1 e 100 itens.")]
    public void PagedRequest_InvalidPaging_IsInvalid(int pageNumber, int pageSize, string expectedError)
    {
        var request = new SampleRequest { PageNumber = pageNumber, PageSize = pageSize };

        Assert.Contains(expectedError, Validation.ErrorsOf(request));
    }

    [Fact]
    public void UserId_IsNotWrittenToJson()
    {
        var request = new SampleRequest { UserId = Guid.NewGuid() };

        var json = JsonSerializer.Serialize(request, Json);

        Assert.DoesNotContain("userId", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void UserId_IsNotReadFromJson()
    {
        // Simula alguém tentando mandar o Id de OUTRA pessoa no JSON (IDOR)
        var json = """{ "userId": "3f2504e0-4f89-11d3-9a0c-0305e82c3301", "pageNumber": 2 }""";

        var request = JsonSerializer.Deserialize<SampleRequest>(json, Json)!;

        Assert.Equal(Guid.Empty, request.UserId);
        Assert.Equal(2, request.PageNumber);
    }
}
