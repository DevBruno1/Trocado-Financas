using System.Security.Claims;
using Trocado.Api.Auth;
using Trocado.Core.Handlers;
using Trocado.Core.Models;
using Trocado.Core.Requests.Categories;
using Trocado.Core.Responses;

namespace Trocado.Api.Endpoints;

public static class CategoryEndpoints
{
    public static void MapCategoryEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("v1/categories")
            .WithTags("Categories")
            .RequireAuthorization(); // sem token válido → 401

        group.MapPost("/", CreateAsync)
            .WithName("Categories: Create")
            .WithSummary("Cria uma nova categoria.")
            .WithDescription(
                "Retorna 400 se for receita com limite mensal e 409 se já existir uma categoria com o mesmo nome.")
            .Produces<Response<Category?>>(StatusCodes.Status201Created)
            .Produces<Response<Category?>>(StatusCodes.Status400BadRequest)
            .Produces<Response<Category?>>(StatusCodes.Status409Conflict);

        group.MapGet("/{id:long}", GetByIdAsync)
            .WithName("Categories: GetById")
            .WithSummary("Retorna uma categoria pelo Id.")
            .WithDescription("Retorna 404 se a categoria não existir ou for de outro usuário.")
            .Produces<Response<Category?>>(StatusCodes.Status200OK)
            .Produces<Response<Category?>>(StatusCodes.Status404NotFound);

        group.MapGet("/", GetAllAsync)
            .WithName("Categories: GetAll")
            .WithSummary("Retorna todas as categorias do usuário, em ordem alfabética.")
            .WithDescription("Sem paginação: o formulário de lançamento precisa de todas no dropdown.")
            .Produces<Response<List<Category>>>(StatusCodes.Status200OK);

        group.MapPut("/{id:long}", UpdateAsync)
            .WithName("Categories: Update")
            .WithSummary("Atualiza o nome e o limite mensal de uma categoria.")
            .WithDescription(
                "Retorna 400 se for receita com limite mensal, 404 se a categoria não existir e 409 se o nome já estiver em uso.")
            .Produces<Response<Category?>>(StatusCodes.Status200OK)
            .Produces<Response<Category?>>(StatusCodes.Status400BadRequest)
            .Produces<Response<Category?>>(StatusCodes.Status404NotFound)
            .Produces<Response<Category?>>(StatusCodes.Status409Conflict);

        group.MapDelete("/{id:long}", DeleteAsync)
            .WithName("Categories: Delete")
            .WithSummary("Remove uma categoria.")
            .WithDescription(
                "Retorna 404 se a categoria não existir ou for de outro usuário e 409 se ela tiver lançamentos.")
            .Produces<Response<Category?>>(StatusCodes.Status200OK)
            .Produces<Response<Category?>>(StatusCodes.Status404NotFound)
            .Produces<Response<Category?>>(StatusCodes.Status409Conflict);
    }

    // Em todos os endpoints: o dono vem do TOKEN assinado (user.GetUserId()), nunca do JSON ([JsonIgnore] no Request) nem da URL,
    // e o status HTTP é o que o handler decidiu — o endpoint só repassa.

    private static async Task<IResult> CreateAsync(ICategoryHandler handler, ClaimsPrincipal user, CreateCategoryRequest request)
    {
        request.UserId = user.GetUserId();

        var result = await handler.CreateAsync(request);

        return result.StatusCode == StatusCodes.Status201Created
            ? TypedResults.Created($"/v1/categories/{result.Data!.Id}", result)
            : TypedResults.Json(result, statusCode: result.StatusCode);
    }

    private static async Task<IResult> GetByIdAsync(ICategoryHandler handler, ClaimsPrincipal user, long id)
    {
        var request = new GetCategoryByIdRequest { Id = id, UserId = user.GetUserId() };

        var result = await handler.GetByIdAsync(request);

        return TypedResults.Json(result, statusCode: result.StatusCode);
    }

    private static async Task<IResult> GetAllAsync(ICategoryHandler handler, ClaimsPrincipal user)
    {
        var request = new GetAllCategoriesRequest { UserId = user.GetUserId() };

        var result = await handler.GetAllAsync(request);

        return TypedResults.Json(result, statusCode: result.StatusCode);
    }

    private static async Task<IResult> UpdateAsync(ICategoryHandler handler, ClaimsPrincipal user, long id, UpdateCategoryRequest request)
    {
        request.Id = id; // a rota manda: um "id" diferente no corpo é ignorado
        request.UserId = user.GetUserId();

        var result = await handler.UpdateAsync(request);

        return TypedResults.Json(result, statusCode: result.StatusCode);
    }

    private static async Task<IResult> DeleteAsync(ICategoryHandler handler, ClaimsPrincipal user, long id)
    {
        var request = new DeleteCategoryRequest { Id = id, UserId = user.GetUserId() };

        var result = await handler.DeleteAsync(request);

        return TypedResults.Json(result, statusCode: result.StatusCode);
    }
}
