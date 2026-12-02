using Trocado.Core.Enums;

namespace Trocado.Core.Models;

// O que um usuário mandou pelo botão "Enviar feedback". Fica no banco (nunca se perde, mesmo se
// o e-mail de aviso falhar) e vai por e-mail para quem mantém o Trocado.
public class Feedback
{
    public long Id { get; set; }
    public EFeedbackType Type { get; set; }
    public string Message { get; set; } = string.Empty;

    // Em qual tela a pessoa estava: "o botão não funciona" sem saber qual botão não ajuda
    public string? Page { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public Guid UserId { get; set; }
}
