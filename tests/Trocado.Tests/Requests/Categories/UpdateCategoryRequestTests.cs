using Trocado.Core.Requests.Categories;

namespace Trocado.Tests.Requests.Categories;

public class UpdateCategoryRequestTests
{
    private static UpdateCategoryRequest Valid() => new()
    {
        Id = 1,
        Name = "Mercado",
        MonthlyLimit = 500m,
    };

    [Fact]
    public void ValidRequest_HasNoErrors()
    {
        Assert.Empty(Validation.ErrorsOf(Valid()));
    }

    [Fact]
    public void WithoutLimit_IsValid()
    {
        var request = Valid();
        request.MonthlyLimit = null;

        Assert.Empty(Validation.ErrorsOf(request));
    }

    [Fact]
    public void EmptyName_IsInvalid()
    {
        var request = Valid();
        request.Name = "";

        Assert.Contains("O nome da categoria é obrigatório.", Validation.ErrorsOf(request));
    }

    [Fact]
    public void NameTooLong_IsInvalid()
    {
        var request = Valid();
        request.Name = new string('a', 76);

        Assert.Contains("O nome da categoria pode ter no máximo 75 caracteres.", Validation.ErrorsOf(request));
    }

    [Fact]
    public void ZeroLimit_IsInvalid()
    {
        var request = Valid();
        request.MonthlyLimit = 0m;

        Assert.Contains("O limite mensal deve ser maior que zero.", Validation.ErrorsOf(request));
    }
}
