using Trocado.Core.Requests.Account;

namespace Trocado.Tests.Requests.Account;

public class RegisterRequestTests
{
    private static RegisterRequest Valid() => new()
    {
        Email = "ana@teste.com", Password = "senha-forte-1", ConfirmPassword = "senha-forte-1",
    };

    [Fact]
    public void ValidRequest_HasNoErrors() => Assert.Empty(Validation.ErrorsOf(Valid()));

    [Theory]
    [InlineData("", "Informe o e-mail.")]
    [InlineData("nao-e-email", "Informe um e-mail válido.")]
    public void InvalidEmail_IsInvalid(string email, string message)
    {
        var request = Valid();
        request.Email = email;

        Assert.Contains(message, Validation.ErrorsOf(request));
    }

    [Theory]
    [InlineData("abc12", "A senha precisa ter pelo menos 8 caracteres.")]
    [InlineData("somenteletras", "A senha precisa ter pelo menos uma letra e um número.")]
    [InlineData("1234567890", "A senha precisa ter pelo menos uma letra e um número.")]
    public void WeakPassword_IsInvalid(string password, string message)
    {
        var request = Valid();
        request.Password = password;
        request.ConfirmPassword = password;

        Assert.Contains(message, Validation.ErrorsOf(request));
    }

    [Fact]
    public void PasswordTooLong_IsInvalid()
    {
        var request = Valid();
        request.Password = "a1" + new string('x', 127); // 129
        request.ConfirmPassword = request.Password;

        Assert.Contains("A senha pode ter no máximo 128 caracteres.", Validation.ErrorsOf(request));
    }

    [Fact]
    public void ConfirmationDifferent_IsInvalid()
    {
        var request = Valid();
        request.ConfirmPassword = "outra-senha-2";

        Assert.Contains("As senhas não conferem.", Validation.ErrorsOf(request));
    }

    [Fact]
    public void ToString_DoesNotExposeThePassword()
    {
        // Classe, e não record: um record imprimiria a senha em qualquer log do objeto
        Assert.DoesNotContain("senha-forte-1", Valid().ToString());
    }
}

public class LoginRequestTests
{
    [Fact]
    public void ShortPassword_IsStillValid()
    {
        // No login não há regra de força: quem decide se a senha está certa é o banco
        Assert.Empty(Validation.ErrorsOf(new LoginRequest { Email = "ana@teste.com", Password = "1" }));
    }

    [Fact]
    public void MissingFields_AreInvalid()
    {
        var errors = Validation.ErrorsOf(new LoginRequest());

        Assert.Contains("Informe o e-mail.", errors);
        Assert.Contains("Informe a senha.", errors);
    }
}
