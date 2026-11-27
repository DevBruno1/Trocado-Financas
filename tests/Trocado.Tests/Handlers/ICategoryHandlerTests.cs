using Trocado.Core.Handlers;
using Trocado.Core.Models;
using Trocado.Core.Requests.Categories;
using Trocado.Core.Responses;

namespace Trocado.Tests.Handlers;

// Trava o contrato: Api e Web implementam esta interface, então mudar uma assinatura
// sem querer quebraria os dois lados. Aqui usamos reflection para "ler" a interface.
public class ICategoryHandlerTests
{
    [Theory]
    [InlineData(nameof(ICategoryHandler.CreateAsync), typeof(CreateCategoryRequest), typeof(Task<Response<Category?>>))]
    [InlineData(nameof(ICategoryHandler.UpdateAsync), typeof(UpdateCategoryRequest), typeof(Task<Response<Category?>>))]
    [InlineData(nameof(ICategoryHandler.DeleteAsync), typeof(DeleteCategoryRequest), typeof(Task<Response<Category?>>))]
    [InlineData(nameof(ICategoryHandler.GetByIdAsync), typeof(GetCategoryByIdRequest), typeof(Task<Response<Category?>>))]
    // Lista completa, sem paginação: o dropdown precisa de todas as categorias
    [InlineData(nameof(ICategoryHandler.GetAllAsync), typeof(GetAllCategoriesRequest), typeof(Task<Response<List<Category>>>))]
    public void Method_HasExpectedSignature(string methodName, Type requestType, Type returnType)
    {
        var method = typeof(ICategoryHandler).GetMethod(methodName);

        Assert.NotNull(method);
        Assert.Equal(returnType, method.ReturnType);
        Assert.Equal([requestType], method.GetParameters().Select(p => p.ParameterType));
    }

    [Fact]
    public void Interface_HasExactlyFiveMethods()
    {
        Assert.Equal(5, typeof(ICategoryHandler).GetMethods().Length);
    }
}
