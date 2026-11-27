using Trocado.Core.Enums;
using Trocado.Core.Requests.Categories;

namespace Trocado.Tests.Requests.Categories;

public class CreateCategoryRequestTests
{
    // Um request válido; cada teste estraga só o campo que está testando.
    private static CreateCategoryRequest Valid() => new()
    {
        Name = "Mercado",
        Type = ETransactionType.Expense,
        MonthlyLimit = 800m,
    };

    [Fact]
    public void ValidRequest_HasNoErrors()
    {
        Assert.Empty(Validation.ErrorsOf(Valid()));
    }

    [Fact]
    public void WithoutLimit_IsValid()
    {
        // null = "sem limite": o [Range] ignora null de propósito
        var request = Valid();
        request.MonthlyLimit = null;

        Assert.Empty(Validation.ErrorsOf(request));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void EmptyName_IsInvalid(string name)
    {
        var request = Valid();
        request.Name = name;

        Assert.Contains("O nome da categoria é obrigatório.", Validation.ErrorsOf(request));
    }

    [Fact]
    public void NameTooShort_IsInvalid()
    {
        var request = Valid();
        request.Name = "Ab";

        Assert.Contains("O nome da categoria precisa ter pelo menos 3 caracteres.", Validation.ErrorsOf(request));
    }

    [Fact]
    public void NameWithExactlyMaxLength_IsValid()
    {
        var request = Valid();
        request.Name = new string('a', 75);

        Assert.Empty(Validation.ErrorsOf(request));
    }

    [Fact]
    public void NameTooLong_IsInvalid()
    {
        var request = Valid();
        request.Name = new string('a', 76);

        Assert.Contains("O nome da categoria pode ter no máximo 75 caracteres.", Validation.ErrorsOf(request));
    }

    [Theory]
    [InlineData(0)]   // ninguém escolheu o tipo
    [InlineData(99)]  // valor que não existe no enum
    public void InvalidType_IsInvalid(int type)
    {
        var request = Valid();
        request.Type = (ETransactionType)type;

        Assert.Contains("Selecione o tipo da categoria (receita ou despesa).", Validation.ErrorsOf(request));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-50)]
    public void ZeroOrNegativeLimit_IsInvalid(double limit)
    {
        var request = Valid();
        request.MonthlyLimit = (decimal)limit;

        Assert.Contains("O limite mensal deve ser maior que zero.", Validation.ErrorsOf(request));
    }

    [Fact]
    public void SmallestLimit_IsValid()
    {
        var request = Valid();
        request.MonthlyLimit = 0.01m;

        Assert.Empty(Validation.ErrorsOf(request));
    }
}
