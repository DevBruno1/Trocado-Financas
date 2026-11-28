using Trocado.Core.Handlers;
using Trocado.Core.Models;
using Trocado.Core.Requests.Categories;
using Trocado.Core.Responses;

namespace Trocado.Web.Handlers;

// Mesmo contrato do CategoryHandler da Api, implementado com HTTP.
// O Id vai na ROTA (é o que a Api respeita); o UserId nem vai: tem [JsonIgnore] e vem do token.
public class CategoryHandler(ApiClient api) : ICategoryHandler
{
    private const string Url = "v1/categories";

    public Task<Response<Category?>> CreateAsync(CreateCategoryRequest request)
        => api.PostAsync<Category?>(Url, request);

    public Task<Response<Category?>> GetByIdAsync(GetCategoryByIdRequest request)
        => api.GetAsync<Category?>($"{Url}/{request.Id}");

    public Task<Response<List<Category>>> GetAllAsync(GetAllCategoriesRequest request)
        => api.GetAsync<List<Category>>(Url);

    public Task<Response<Category?>> UpdateAsync(UpdateCategoryRequest request)
        => api.PutAsync<Category?>($"{Url}/{request.Id}", request);

    public Task<Response<Category?>> DeleteAsync(DeleteCategoryRequest request)
        => api.DeleteAsync<Category?>($"{Url}/{request.Id}");
}
