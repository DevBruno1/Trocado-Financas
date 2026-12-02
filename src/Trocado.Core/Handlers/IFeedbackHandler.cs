using Trocado.Core.Requests.Feedbacks;
using Trocado.Core.Responses;

namespace Trocado.Core.Handlers;

public interface IFeedbackHandler
{
    // Guarda e avisa por e-mail quem mantém o Trocado. Se o e-mail falhar, o feedback fica salvo
    // mesmo assim (201): a pessoa não precisa saber que o aviso não saiu.
    Task<Response<object?>> CreateAsync(CreateFeedbackRequest request);
}
