using Microsoft.EntityFrameworkCore;
using Trocado.Api.Data;
using Trocado.Core.Enums;
using Trocado.Core.Handlers;
using Trocado.Core.Models;
using Trocado.Core.Requests.Categories;
using Trocado.Core.Responses;

namespace Trocado.Api.Handlers;

// Sem try/catch de propósito: erro esperado (400/404/409) é RETORNO;
// erro inesperado (banco fora do ar, bug) sobe e o handler global (3d) responde 500 e registra no log.
public class CategoryHandler(AppDbContext context) : ICategoryHandler
{
    public async Task<Response<Category?>> CreateAsync(CreateCategoryRequest request)
    {
        var name = request.Name.Trim();

        if (request.Type == ETransactionType.Income && request.MonthlyLimit is not null)
            return new Response<Category?>(null, 400, "Categorias de receita não têm limite mensal.");

        if (await NameInUseAsync(request.UserId, name))
            return new Response<Category?>(null, 409, "Você já tem uma categoria com esse nome.");

        var category = new Category
        {
            Name = name,
            Type = request.Type,
            MonthlyLimit = request.MonthlyLimit,
            UserId = request.UserId,
        };

        context.Categories.Add(category);
        await context.SaveChangesAsync();

        return new Response<Category?>(category, 201, "Categoria criada com sucesso.");
    }

    public async Task<Response<Category?>> GetByIdAsync(GetCategoryByIdRequest request)
    {
        var category = await context.Categories
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == request.Id && x.UserId == request.UserId);

        return category is null
            ? new Response<Category?>(null, 404, "Categoria não encontrada.")
            : new Response<Category?>(category);
    }

    public async Task<Response<List<Category>>> GetAllAsync(GetAllCategoriesRequest request)
    {
        var categories = await context.Categories
            .AsNoTracking()
            .Where(x => x.UserId == request.UserId)
            .OrderBy(x => x.Name)
            .ToListAsync();

        return new Response<List<Category>>(categories);
    }

    public async Task<Response<Category?>> UpdateAsync(UpdateCategoryRequest request)
    {
        var category = await context.Categories
            .FirstOrDefaultAsync(x => x.Id == request.Id && x.UserId == request.UserId);

        if (category is null)
            return new Response<Category?>(null, 404, "Categoria não encontrada.");

        // O tipo vem da categoria SALVA: o request de update não tem Type
        if (category.Type == ETransactionType.Income && request.MonthlyLimit is not null)
            return new Response<Category?>(null, 400, "Categorias de receita não têm limite mensal.");

        var name = request.Name.Trim();

        // ignoreId: sem ele, salvar sem trocar o nome daria 409 contra ela mesma
        if (await NameInUseAsync(request.UserId, name, ignoreId: category.Id))
            return new Response<Category?>(null, 409, "Você já tem uma categoria com esse nome.");

        category.Name = name;
        category.MonthlyLimit = request.MonthlyLimit;

        // Sem context.Update(): a categoria veio com tracking, o EF já sabe o que mudou
        await context.SaveChangesAsync();

        return new Response<Category?>(category, 200, "Categoria atualizada com sucesso.");
    }

    public async Task<Response<Category?>> DeleteAsync(DeleteCategoryRequest request)
    {
        var category = await context.Categories
            .FirstOrDefaultAsync(x => x.Id == request.Id && x.UserId == request.UserId);

        if (category is null)
            return new Response<Category?>(null, 404, "Categoria não encontrada.");

        // Com lançamentos, a exclusão é recusada. O banco também recusaria (FK Restrict), mas com
        // uma exceção → 500. Isto é regra de negócio, então vira 409 com mensagem clara.
        // Sem filtro de UserId: a categoria já é do usuário, e lançamentos só usam categorias do dono.
        if (await context.Transactions.AnyAsync(x => x.CategoryId == category.Id))
            return new Response<Category?>(null, StatusCodes.Status409Conflict,
                "Esta categoria tem lançamentos e não pode ser excluída.");

        // A mesma regra para as contas recorrentes (FK Restrict também)
        if (await context.Recurrences.AnyAsync(x => x.CategoryId == category.Id))
            return new Response<Category?>(null, StatusCodes.Status409Conflict,
                "Esta categoria é usada por uma conta recorrente e não pode ser excluída.");

        context.Categories.Remove(category);
        await context.SaveChangesAsync();

        return new Response<Category?>(category, 200, "Categoria excluída com sucesso.");
    }

    // Comparação sem diferenciar maiúsculas, feita NO BANCO (o EF traduz ToLower para lower()).
    // O índice único (user_id, name) diferencia maiúsculas, então é esta checagem que pega "mercado" x "Mercado".
    private Task<bool> NameInUseAsync(Guid userId, string name, long? ignoreId = null)
    {
        var lowerName = name.ToLower();

        return context.Categories.AnyAsync(x =>
            x.UserId == userId &&
            x.Name.ToLower() == lowerName &&
            x.Id != ignoreId);
    }
}
