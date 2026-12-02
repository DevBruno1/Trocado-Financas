using System.ComponentModel.DataAnnotations;
using Trocado.Core.Enums;

namespace Trocado.Core.Requests.Feedbacks;

public class CreateFeedbackRequest : Request
{
    [EnumDataType(typeof(EFeedbackType), ErrorMessage = "Escolha o tipo: ideia, problema ou elogio.")]
    public EFeedbackType Type { get; set; } = EFeedbackType.Idea;

    [Required(ErrorMessage = "Escreva a sua mensagem.")]
    [MinLength(Configuration.FeedbackMessageMinLength, ErrorMessage = "Escreva pelo menos {1} caracteres.")]
    [MaxLength(Configuration.FeedbackMessageMaxLength, ErrorMessage = "A mensagem pode ter no máximo {1} caracteres.")]
    public string Message { get; set; } = string.Empty;

    // Preenchida pelo Blazor (a tela atual), não pela pessoa
    [MaxLength(Configuration.FeedbackPageMaxLength)]
    public string? Page { get; set; }
}
