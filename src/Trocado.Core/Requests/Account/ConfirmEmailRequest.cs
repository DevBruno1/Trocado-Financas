using System.ComponentModel.DataAnnotations;

namespace Trocado.Core.Requests.Account;

// Os dois vêm do link do e-mail (?userId=...&token=...): o Blazor só repassa para a Api
public class ConfirmEmailRequest
{
    [Required(ErrorMessage = "Link de confirmação inválido.")]
    public string UserId { get; set; } = string.Empty;

    [Required(ErrorMessage = "Link de confirmação inválido.")]
    public string Token { get; set; } = string.Empty;
}
