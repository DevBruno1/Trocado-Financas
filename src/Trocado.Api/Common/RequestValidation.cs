using System.ComponentModel.DataAnnotations;

namespace Trocado.Api.Common;

// Para os raros requests que o endpoint MONTA na mão (em vez de receber prontos do binding).
// O AddValidation() só valida o que chega como parâmetro; um objeto criado dentro do endpoint
// passa batido. Aqui rodamos o MESMO validador (atributos + IValidatableObject) e devolvemos
// o MESMO formato de erro 400 que o AddValidation devolveria.
public static class RequestValidation
{
    public static bool TryValidate(object request, out IDictionary<string, string[]> errors)
    {
        var results = new List<ValidationResult>();
        var isValid = Validator.TryValidateObject(request, new ValidationContext(request), results,
            validateAllProperties: true);

        errors = results
            .SelectMany(r => (r.MemberNames.Any() ? r.MemberNames : [string.Empty])
                .Select(member => (member, message: r.ErrorMessage ?? string.Empty)))
            .GroupBy(x => x.member, x => x.message)
            .ToDictionary(g => g.Key, g => g.ToArray());

        return isValid;
    }
}
