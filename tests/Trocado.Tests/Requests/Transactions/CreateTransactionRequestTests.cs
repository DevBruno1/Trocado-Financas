using Trocado.Core;
using Trocado.Core.Requests.Transactions;

namespace Trocado.Tests.Requests.Transactions;

public class CreateTransactionRequestTests
{
    // Um request válido; cada teste estraga só o campo que está testando.
    private static CreateTransactionRequest Valid() => new()
    {
        Amount = 42.90m,
        Date = new DateOnly(2026, 11, 28),
        Description = "Feira da semana",
        CategoryId = 1,
    };

    [Fact]
    public void ValidRequest_HasNoErrors()
    {
        Assert.Empty(Validation.ErrorsOf(Valid()));
    }

    [Fact]
    public void WithoutDescription_IsValid()
    {
        var request = Valid();
        request.Description = null;

        Assert.Empty(Validation.ErrorsOf(request));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public void ZeroOrNegativeAmount_IsInvalid(decimal amount)
    {
        // O sinal não vem do valor: quem diz se é entrada ou saída é a categoria
        var request = Valid();
        request.Amount = amount;

        Assert.Contains("O valor deve ser maior que zero.", Validation.ErrorsOf(request));
    }

    [Fact]
    public void SmallestAmount_IsValid()
    {
        var request = Valid();
        request.Amount = 0.01m;

        Assert.Empty(Validation.ErrorsOf(request));
    }

    [Fact]
    public void AmountAboveMax_IsInvalid()
    {
        var request = Valid();
        request.Amount = 1_000_000_000m;

        Assert.NotEmpty(Validation.ErrorsOf(request));
    }

    [Fact]
    public void MissingDate_IsInvalid()
    {
        // A armadilha do DateOnly: só porque é DateOnly? o [Required] enxerga a ausência
        var request = Valid();
        request.Date = null;

        Assert.Contains("Informe a data do lançamento.", Validation.ErrorsOf(request));
    }

    [Fact]
    public void MissingCategory_IsInvalid()
    {
        // "Nenhuma categoria escolhida" chega como 0
        var request = Valid();
        request.CategoryId = 0;

        Assert.Contains("Selecione uma categoria.", Validation.ErrorsOf(request));
    }

    [Fact]
    public void DescriptionWithExactlyMaxLength_IsValid()
    {
        var request = Valid();
        request.Description = new string('a', Configuration.TransactionDescriptionMaxLength);

        Assert.Empty(Validation.ErrorsOf(request));
    }

    [Fact]
    public void DescriptionTooLong_IsInvalid_AndMessageShowsTheLimit()
    {
        var request = Valid();
        request.Description = new string('a', Configuration.TransactionDescriptionMaxLength + 1);

        Assert.Contains("A descrição pode ter no máximo 150 caracteres.", Validation.ErrorsOf(request));
    }

    [Fact]
    public void UserId_IsNotReadFromJson()
    {
        // Proteção contra IDOR: o cliente não consegue escolher o dono do lançamento
        var json = """{"amount":10,"date":"2026-11-28","categoryId":1,"userId":"11111111-1111-1111-1111-111111111111"}""";

        var request = System.Text.Json.JsonSerializer.Deserialize<CreateTransactionRequest>(json,
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;

        Assert.Equal(Guid.Empty, request.UserId);
        Assert.Equal(new DateOnly(2026, 11, 28), request.Date); // e a data em "yyyy-MM-dd" é lida certo
    }
}
