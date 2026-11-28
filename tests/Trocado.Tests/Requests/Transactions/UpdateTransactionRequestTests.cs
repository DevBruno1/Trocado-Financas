using Trocado.Core;
using Trocado.Core.Requests.Transactions;

namespace Trocado.Tests.Requests.Transactions;

// O Update tem as mesmas regras do Create. Aqui garantimos que ninguém esqueceu
// de copiar um atributo de um para o outro.
public class UpdateTransactionRequestTests
{
    private static UpdateTransactionRequest Valid() => new()
    {
        Id = 1,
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
    public void ZeroAmount_IsInvalid()
    {
        var request = Valid();
        request.Amount = 0;

        Assert.Contains("O valor deve ser maior que zero.", Validation.ErrorsOf(request));
    }

    [Fact]
    public void MissingDate_IsInvalid()
    {
        var request = Valid();
        request.Date = null;

        Assert.Contains("Informe a data do lançamento.", Validation.ErrorsOf(request));
    }

    [Fact]
    public void MissingCategory_IsInvalid()
    {
        var request = Valid();
        request.CategoryId = 0;

        Assert.Contains("Selecione uma categoria.", Validation.ErrorsOf(request));
    }

    [Fact]
    public void DescriptionTooLong_IsInvalid()
    {
        var request = Valid();
        request.Description = new string('a', Configuration.TransactionDescriptionMaxLength + 1);

        Assert.Contains("A descrição pode ter no máximo 150 caracteres.", Validation.ErrorsOf(request));
    }
}
