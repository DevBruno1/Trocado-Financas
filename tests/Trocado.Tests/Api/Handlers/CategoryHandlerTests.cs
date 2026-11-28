using Microsoft.EntityFrameworkCore;
using Trocado.Api.Data;
using Trocado.Api.Handlers;
using Trocado.Core.Enums;
using Trocado.Core.Models;
using Trocado.Core.Requests.Categories;

namespace Trocado.Tests.Api.Handlers;

// Cada teste usa um usuário novo (Guid.NewGuid), então os testes não enxergam
// os dados uns dos outros mesmo dividindo o mesmo banco.
[Collection("Postgres")]
public class CategoryHandlerTests(PostgresFixture db)
{
    private readonly Guid _userId = Guid.NewGuid();

    private CategoryHandler NewHandler() => new(db.CreateContext());

    // Cria direto no banco, sem passar pelo handler, para o teste partir de um estado conhecido
    private async Task<Category> SeedAsync(string name, ETransactionType type = ETransactionType.Expense,
        decimal? limit = null, Guid? userId = null)
    {
        await using var context = db.CreateContext();
        var category = new Category { Name = name, Type = type, MonthlyLimit = limit, UserId = userId ?? _userId };
        context.Categories.Add(category);
        await context.SaveChangesAsync();
        return category;
    }

    private async Task<Category?> FindInDbAsync(long id)
    {
        await using var context = db.CreateContext();
        return await context.Categories.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
    }

    // ---------- Create ----------

    [Fact]
    public async Task Create_ValidRequest_Returns201AndSaves()
    {
        var request = new CreateCategoryRequest
        {
            Name = "Mercado", Type = ETransactionType.Expense, MonthlyLimit = 800m, UserId = _userId,
        };

        var response = await NewHandler().CreateAsync(request);

        Assert.Equal(201, response.StatusCode);
        Assert.True(response.Data!.Id > 0); // o banco gerou o Id

        var saved = await FindInDbAsync(response.Data.Id);
        Assert.NotNull(saved);
        Assert.Equal("Mercado", saved.Name);
        Assert.Equal(800m, saved.MonthlyLimit);
        Assert.Equal(_userId, saved.UserId);
    }

    [Fact]
    public async Task Create_TrimsName()
    {
        var request = new CreateCategoryRequest { Name = "  Lazer  ", Type = ETransactionType.Expense, UserId = _userId };

        var response = await NewHandler().CreateAsync(request);

        Assert.Equal("Lazer", (await FindInDbAsync(response.Data!.Id))!.Name);
    }

    [Fact]
    public async Task Create_IncomeWithLimit_Returns400AndDoesNotSave()
    {
        var request = new CreateCategoryRequest
        {
            Name = "Salário", Type = ETransactionType.Income, MonthlyLimit = 100m, UserId = _userId,
        };

        var response = await NewHandler().CreateAsync(request);

        Assert.Equal(400, response.StatusCode);
        Assert.Null(response.Data);
        Assert.Empty((await NewHandler().GetAllAsync(new GetAllCategoriesRequest { UserId = _userId })).Data!);
    }

    [Fact]
    public async Task Create_IncomeWithoutLimit_Returns201()
    {
        var request = new CreateCategoryRequest { Name = "Salário", Type = ETransactionType.Income, UserId = _userId };

        var response = await NewHandler().CreateAsync(request);

        Assert.Equal(201, response.StatusCode);
    }

    [Theory]
    [InlineData("Mercado")]
    [InlineData("mercado")]   // maiúsculas diferentes: o índice deixaria passar, o handler não
    [InlineData(" MERCADO ")] // espaços + maiúsculas
    public async Task Create_DuplicateName_Returns409(string name)
    {
        await SeedAsync("Mercado");
        var request = new CreateCategoryRequest { Name = name, Type = ETransactionType.Expense, UserId = _userId };

        var response = await NewHandler().CreateAsync(request);

        Assert.Equal(409, response.StatusCode);
    }

    [Fact]
    public async Task Create_SameNameAsOtherUser_Returns201()
    {
        await SeedAsync("Mercado", userId: Guid.NewGuid()); // outro usuário
        var request = new CreateCategoryRequest { Name = "Mercado", Type = ETransactionType.Expense, UserId = _userId };

        var response = await NewHandler().CreateAsync(request);

        Assert.Equal(201, response.StatusCode);
    }

    // ---------- GetById ----------

    [Fact]
    public async Task GetById_OwnCategory_Returns200()
    {
        var category = await SeedAsync("Transporte");

        var response = await NewHandler().GetByIdAsync(new GetCategoryByIdRequest { Id = category.Id, UserId = _userId });

        Assert.Equal(200, response.StatusCode);
        Assert.Equal("Transporte", response.Data!.Name);
    }

    [Fact]
    public async Task GetById_Missing_Returns404()
    {
        var response = await NewHandler().GetByIdAsync(new GetCategoryByIdRequest { Id = 999_999, UserId = _userId });

        Assert.Equal(404, response.StatusCode);
        Assert.Null(response.Data);
    }

    [Fact]
    public async Task GetById_OtherUsersCategory_Returns404()
    {
        // IDOR: o Id existe, mas é de outra pessoa → 404 (nem confirma que existe)
        var others = await SeedAsync("Secreta", userId: Guid.NewGuid());

        var response = await NewHandler().GetByIdAsync(new GetCategoryByIdRequest { Id = others.Id, UserId = _userId });

        Assert.Equal(404, response.StatusCode);
    }

    // ---------- GetAll ----------

    [Fact]
    public async Task GetAll_ReturnsOnlyOwnCategories_OrderedByName()
    {
        await SeedAsync("Mercado");
        await SeedAsync("Aluguel");
        await SeedAsync("Lazer");
        await SeedAsync("De outro", userId: Guid.NewGuid());

        var response = await NewHandler().GetAllAsync(new GetAllCategoriesRequest { UserId = _userId });

        Assert.Equal(200, response.StatusCode);
        Assert.Equal(["Aluguel", "Lazer", "Mercado"], response.Data!.Select(c => c.Name));
    }

    [Fact]
    public async Task GetAll_NoCategories_Returns200WithEmptyList()
    {
        var response = await NewHandler().GetAllAsync(new GetAllCategoriesRequest { UserId = _userId });

        Assert.Equal(200, response.StatusCode);
        Assert.Empty(response.Data!);
    }

    // ---------- Update ----------

    [Fact]
    public async Task Update_ValidRequest_Returns200AndSaves()
    {
        var category = await SeedAsync("Mercado", limit: 500m);
        var request = new UpdateCategoryRequest { Id = category.Id, Name = " Supermercado ", MonthlyLimit = 900m, UserId = _userId };

        var response = await NewHandler().UpdateAsync(request);

        Assert.Equal(200, response.StatusCode);
        var saved = await FindInDbAsync(category.Id);
        Assert.Equal("Supermercado", saved!.Name);
        Assert.Equal(900m, saved.MonthlyLimit);
    }

    [Fact]
    public async Task Update_KeepingSameName_Returns200()
    {
        // Sem o ignoreId, a categoria daria 409 contra ela mesma
        var category = await SeedAsync("Mercado", limit: 500m);
        var request = new UpdateCategoryRequest { Id = category.Id, Name = "Mercado", MonthlyLimit = 600m, UserId = _userId };

        var response = await NewHandler().UpdateAsync(request);

        Assert.Equal(200, response.StatusCode);
    }

    [Fact]
    public async Task Update_NameOfAnotherOwnCategory_Returns409()
    {
        await SeedAsync("Mercado");
        var lazer = await SeedAsync("Lazer");
        var request = new UpdateCategoryRequest { Id = lazer.Id, Name = "MERCADO", UserId = _userId };

        var response = await NewHandler().UpdateAsync(request);

        Assert.Equal(409, response.StatusCode);
        Assert.Equal("Lazer", (await FindInDbAsync(lazer.Id))!.Name); // nada mudou
    }

    [Fact]
    public async Task Update_LimitOnIncomeCategory_Returns400()
    {
        var salary = await SeedAsync("Salário", ETransactionType.Income);
        var request = new UpdateCategoryRequest { Id = salary.Id, Name = "Salário", MonthlyLimit = 100m, UserId = _userId };

        var response = await NewHandler().UpdateAsync(request);

        Assert.Equal(400, response.StatusCode);
        Assert.Null((await FindInDbAsync(salary.Id))!.MonthlyLimit);
    }

    [Fact]
    public async Task Update_OtherUsersCategory_Returns404AndDoesNotChange()
    {
        var others = await SeedAsync("Secreta", userId: Guid.NewGuid());
        var request = new UpdateCategoryRequest { Id = others.Id, Name = "Hackeada", UserId = _userId };

        var response = await NewHandler().UpdateAsync(request);

        Assert.Equal(404, response.StatusCode);
        Assert.Equal("Secreta", (await FindInDbAsync(others.Id))!.Name);
    }

    // ---------- Delete ----------

    [Fact]
    public async Task Delete_OwnCategory_Returns200AndRemoves()
    {
        var category = await SeedAsync("Lazer");

        var response = await NewHandler().DeleteAsync(new DeleteCategoryRequest { Id = category.Id, UserId = _userId });

        Assert.Equal(200, response.StatusCode);
        Assert.Equal("Lazer", response.Data!.Name); // devolve a que foi apagada
        Assert.Null(await FindInDbAsync(category.Id));
    }

    [Fact]
    public async Task Delete_OtherUsersCategory_Returns404AndKeepsIt()
    {
        var others = await SeedAsync("Secreta", userId: Guid.NewGuid());

        var response = await NewHandler().DeleteAsync(new DeleteCategoryRequest { Id = others.Id, UserId = _userId });

        Assert.Equal(404, response.StatusCode);
        Assert.NotNull(await FindInDbAsync(others.Id));
    }

    [Fact]
    public async Task Delete_CategoryWithTransactions_Returns409AndKeepsEverything()
    {
        var category = await SeedAsync("Mercado");
        await using (var context = db.CreateContext())
        {
            context.Transactions.Add(new Transaction
            {
                Amount = 50m, Date = new DateOnly(2026, 11, 28), CategoryId = category.Id, UserId = _userId,
            });
            await context.SaveChangesAsync();
        }

        var response = await NewHandler().DeleteAsync(new DeleteCategoryRequest { Id = category.Id, UserId = _userId });

        // 409 com mensagem clara, e não o 500 que a exceção do Restrict geraria
        Assert.Equal(409, response.StatusCode);
        Assert.Equal("Esta categoria tem lançamentos e não pode ser excluída.", response.Message);
        Assert.NotNull(await FindInDbAsync(category.Id));

        await using var check = db.CreateContext();
        Assert.True(await check.Transactions.AnyAsync(x => x.CategoryId == category.Id)); // nada se perdeu
    }

    [Fact]
    public async Task Delete_CategoryAfterItsTransactionsAreRemoved_Returns200()
    {
        // O 409 não é permanente: apagou os lançamentos, a categoria pode sair
        var category = await SeedAsync("Viagem");
        await using (var context = db.CreateContext())
        {
            context.Transactions.Add(new Transaction
            {
                Amount = 50m, Date = new DateOnly(2026, 11, 28), CategoryId = category.Id, UserId = _userId,
            });
            await context.SaveChangesAsync();
            await context.Transactions.Where(x => x.CategoryId == category.Id).ExecuteDeleteAsync();
        }

        var response = await NewHandler().DeleteAsync(new DeleteCategoryRequest { Id = category.Id, UserId = _userId });

        Assert.Equal(200, response.StatusCode);
        Assert.Null(await FindInDbAsync(category.Id));
    }
}
