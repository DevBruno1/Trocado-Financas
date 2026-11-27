using System.Text.Json;
using Trocado.Core;
using Trocado.Core.Responses;

namespace Trocado.Tests.Responses;

public class ResponseTests
{
    // As mesmas opções que o Blazor e a Api usam (nomes em camelCase: "statusCode")
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [Fact]
    public void Constructor_OnlyData_IsSuccessWith200()
    {
        var response = new Response<string>("ok");

        Assert.Equal("ok", response.Data);
        Assert.Equal(Configuration.DefaultStatusCode, response.StatusCode);
        Assert.Null(response.Message);
        Assert.True(response.IsSuccess);
    }

    [Theory]
    [InlineData(200, true)]
    [InlineData(201, true)]
    [InlineData(299, true)]
    [InlineData(199, false)]
    [InlineData(300, false)]
    [InlineData(400, false)]
    [InlineData(404, false)]
    [InlineData(500, false)]
    public void IsSuccess_DependsOnStatusCode(int statusCode, bool expected)
    {
        var response = new Response<string>(null, statusCode);

        Assert.Equal(expected, response.IsSuccess);
    }

    [Fact]
    public void Json_RoundTrip_KeepsAllValues()
    {
        // Simula a viagem Api → JSON → Blazor
        var original = new Response<string>(null, 404, "Categoria não encontrada.");

        var json = JsonSerializer.Serialize(original, Json);
        var copy = JsonSerializer.Deserialize<Response<string>>(json, Json)!;

        Assert.Null(copy.Data);
        Assert.Equal(404, copy.StatusCode);
        Assert.Equal("Categoria não encontrada.", copy.Message);
        Assert.False(copy.IsSuccess);
    }
}
