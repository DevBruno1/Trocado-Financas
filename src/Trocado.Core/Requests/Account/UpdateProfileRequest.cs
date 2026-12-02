using System.ComponentModel.DataAnnotations;

namespace Trocado.Core.Requests.Account;

// "Minha conta": como a pessoa quer ser chamada. Vazio = sem nome (a saudação fica só "Boa noite").
// O UserId (herdado de Request) vem do token, nunca do corpo.
public class UpdateProfileRequest : Request
{
    [MaxLength(Configuration.FirstNameMaxLength, ErrorMessage = "O nome pode ter no máximo {1} caracteres.")]
    public string? FirstName { get; set; }
}
