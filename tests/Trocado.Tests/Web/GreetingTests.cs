using Trocado.Web.Shared;

namespace Trocado.Tests.Web;

// A saudação do painel e a letra do avatar: conta pura, sem navegador
public class GreetingTests
{
    [Theory]
    [InlineData(5, 0, "Bom dia")]
    [InlineData(11, 59, "Bom dia")]
    [InlineData(12, 0, "Boa tarde")]
    [InlineData(17, 59, "Boa tarde")]
    [InlineData(18, 0, "Boa noite")]
    [InlineData(23, 59, "Boa noite")]
    [InlineData(0, 30, "Boa noite")] // madrugada: "bom dia" às 0h30 soaria estranho
    [InlineData(4, 59, "Boa noite")]
    public void ChangesWithTheTimeOfDay_IncludingTheEdges(int hour, int minute, string expected)
        => Assert.Equal(expected, Greeting.For(new TimeOnly(hour, minute)));

    [Fact]
    public void WithAName_AddsIt()
        => Assert.Equal("Boa noite, Bruno", Greeting.For(new TimeOnly(20, 0), " Bruno "));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void WithoutAName_IsJustTheGreeting(string? name)
        => Assert.Equal("Bom dia", Greeting.For(new TimeOnly(9, 0), name)); // sem ", " sobrando

    [Theory]
    [InlineData("bruno", "b@x.com", "B")]
    [InlineData(" ana", "b@x.com", "A")]
    [InlineData(null, "carla@x.com", "C")]  // sem nome: a inicial do e-mail
    [InlineData("  ", "dani@x.com", "D")]
    [InlineData(null, null, "?")]           // perfil ainda carregando e sem e-mail: nunca quebra
    [InlineData("élio", null, "É")]         // acento: ToUpperInvariant mantém
    public void Initial_ComesFromTheName_OrTheEmail(string? name, string? email, string expected)
        => Assert.Equal(expected, Greeting.Initial(name, email));
}
