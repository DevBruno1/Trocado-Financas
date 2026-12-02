using Trocado.Core.Handlers;
using Trocado.Core.Requests.Feedbacks;
using Trocado.Core.Responses;

namespace Trocado.Web.Handlers;

public class FeedbackHandler(ApiClient api) : IFeedbackHandler
{
    public Task<Response<object?>> CreateAsync(CreateFeedbackRequest request)
        => api.PostAsync<object?>("v1/feedback", request);
}
