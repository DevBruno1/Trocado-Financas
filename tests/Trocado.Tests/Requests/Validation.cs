using System.ComponentModel.DataAnnotations;

namespace Trocado.Tests.Requests;

// Roda as DataAnnotations do mesmo jeito que o Blazor e a Api vão rodar,
// e devolve as mensagens de erro encontradas.
internal static class Validation
{
    public static List<string> ErrorsOf(object request)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);
        return results.Select(r => r.ErrorMessage!).ToList();
    }
}
