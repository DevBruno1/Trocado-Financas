namespace Trocado.Web.Shared;

// "Boa noite, Bruno". Pela hora do NAVEGADOR: no Blazor WebAssembly, DateTime.Now já vem no fuso
// da pessoa. A Api roda em UTC e erraria a saudação de quem está no Brasil à noite.
public static class Greeting
{
    // 5h às 11h59 = manhã; 12h às 17h59 = tarde; o resto (inclusive a madrugada) = noite
    public static string For(TimeOnly time) => time.Hour switch
    {
        >= 5 and < 12 => "Bom dia",
        >= 12 and < 18 => "Boa tarde",
        _ => "Boa noite",
    };

    public static string For(TimeOnly time, string? firstName)
        => string.IsNullOrWhiteSpace(firstName) ? For(time) : $"{For(time)}, {firstName.Trim()}";

    // A letra do avatar: a inicial do nome; sem nome, a do e-mail
    public static string Initial(string? firstName, string? email)
    {
        var source = string.IsNullOrWhiteSpace(firstName) ? email : firstName;
        return string.IsNullOrWhiteSpace(source) ? "?" : source.Trim()[..1].ToUpperInvariant();
    }
}
