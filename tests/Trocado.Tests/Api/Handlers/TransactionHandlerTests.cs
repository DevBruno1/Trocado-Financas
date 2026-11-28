using Microsoft.EntityFrameworkCore;
using Trocado.Api.Handlers;
using Trocado.Core.Enums;
using Trocado.Core.Models;
using Trocado.Core.Requests.Transactions;

namespace Trocado.Tests.Api.Handlers;

// Mesmo esquema do CategoryHandlerTests: usuário novo por teste, Postgres de verdade.
[Collection("Postgres")]
public class TransactionHandlerTests(PostgresFixture db)
{
    private readonly Guid _userId = Guid.NewGuid();

    private TransactionHandler NewHandler() => new(db.CreateContext());

    private async Task<Category> SeedCategoryAsync(Guid? userId = null)
    {
        await using var context = db.CreateContext();
        var category = new Category
        {
            Name = $"Mercado {Guid.NewGuid():N}"[..20], Type = ETransactionType.Expense, UserId = userId ?? _userId,
        };
        context.Categories.Add(category);
        await context.SaveChangesAsync();
        return category;
    }

    private CreateTransactionRequest ValidCreate(long categoryId) => new()
    {
        Amount = 42.90m,
        Date = new DateOnly(2026, 11, 28),
        Description = "Feira",
        CategoryId = categoryId,
        UserId = _userId,
    };

    private async Task<Transaction?> FindInDbAsync(long id)
    {
        await using var context = db.CreateContext();
        return await context.Transactions.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
    }

    // ---------- Create ----------

    [Fact]
    public async Task Create_ValidRequest_Returns201AndSaves()
    {
        var category = await SeedCategoryAsync();

        var result = await NewHandler().CreateAsync(ValidCreate(category.Id));

        Assert.Equal(201, result.StatusCode);
        Assert.Equal("Lançamento criado com sucesso.", result.Message);
        Assert.True(result.Data!.Id > 0); // o banco gerou o Id

        var saved = await FindInDbAsync(result.Data.Id);
        Assert.NotNull(saved);
        Assert.Equal(42.90m, saved.Amount);
        Assert.Equal(new DateOnly(2026, 11, 28), saved.Date);
        Assert.Equal("Feira", saved.Description);
        Assert.Equal(category.Id, saved.CategoryId);
        Assert.Equal(_userId, saved.UserId);
    }

    [Fact]
    public async Task Create_CategoryOfAnotherUser_Returns404AndDoesNotSave()
    {
        // O ataque: mandar no corpo o CategoryId de outra pessoa
        var othersCategory = await SeedCategoryAsync(userId: Guid.NewGuid());

        var result = await NewHandler().CreateAsync(ValidCreate(othersCategory.Id));

        Assert.Equal(404, result.StatusCode);
        Assert.Equal("Categoria não encontrada.", result.Message);
        Assert.Null(result.Data);

        await using var context = db.CreateContext();
        Assert.False(await context.Transactions.AnyAsync(x => x.CategoryId == othersCategory.Id));
    }

    [Fact]
    public async Task Create_NonexistentCategory_Returns404_WithSameMessage()
    {
        // Mesma resposta de "é de outra pessoa": quem chuta Ids não aprende nada
        var result = await NewHandler().CreateAsync(ValidCreate(long.MaxValue));

        Assert.Equal(404, result.StatusCode);
        Assert.Equal("Categoria não encontrada.", result.Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Create_BlankDescription_IsSavedAsNull(string? description)
    {
        var category = await SeedCategoryAsync();
        var request = ValidCreate(category.Id);
        request.Description = description;

        var result = await NewHandler().CreateAsync(request);

        Assert.Null((await FindInDbAsync(result.Data!.Id))!.Description);
    }

    [Fact]
    public async Task Create_TrimsDescription()
    {
        var category = await SeedCategoryAsync();
        var request = ValidCreate(category.Id);
        request.Description = "  Feira  ";

        var result = await NewHandler().CreateAsync(request);

        Assert.Equal("Feira", (await FindInDbAsync(result.Data!.Id))!.Description);
    }

    [Fact]
    public async Task Create_FutureDate_IsAllowed()
    {
        // Decisão de produto: lançar hoje a conta que vence mês que vem
        var category = await SeedCategoryAsync();
        var request = ValidCreate(category.Id);
        request.Date = DateOnly.FromDateTime(DateTime.Today).AddMonths(1);

        var result = await NewHandler().CreateAsync(request);

        Assert.Equal(201, result.StatusCode);
    }

    // ---------- Apoio para os testes abaixo ----------

    // Cria lançamentos direto no banco, sem passar pelo handler
    private async Task<Transaction> SeedTransactionAsync(long categoryId, DateOnly date,
        decimal amount = 10m, Guid? userId = null)
    {
        await using var context = db.CreateContext();
        var transaction = new Transaction
        {
            Amount = amount, Date = date, CategoryId = categoryId, UserId = userId ?? _userId,
        };
        context.Transactions.Add(transaction);
        await context.SaveChangesAsync();
        return transaction;
    }

    private UpdateTransactionRequest ValidUpdate(long id, long categoryId) => new()
    {
        Id = id,
        Amount = 99.99m,
        Date = new DateOnly(2026, 11, 15),
        Description = "Corrigido",
        CategoryId = categoryId,
        UserId = _userId,
    };

    private static readonly DateOnly Nov28 = new(2026, 11, 28);

    // ---------- GetById ----------

    [Fact]
    public async Task GetById_Existing_Returns200WithCategory()
    {
        var category = await SeedCategoryAsync();
        var seeded = await SeedTransactionAsync(category.Id, Nov28);

        var result = await NewHandler().GetByIdAsync(new GetTransactionByIdRequest { Id = seeded.Id, UserId = _userId });

        Assert.Equal(200, result.StatusCode);
        Assert.Equal(seeded.Id, result.Data!.Id);
        Assert.NotNull(result.Data.Category);                // o Include trouxe a categoria
        Assert.Equal(category.Name, result.Data.Category.Name);
    }

    [Fact]
    public async Task GetById_OfAnotherUser_Returns404()
    {
        var otherUser = Guid.NewGuid();
        var category = await SeedCategoryAsync(otherUser);
        var seeded = await SeedTransactionAsync(category.Id, Nov28, userId: otherUser);

        var result = await NewHandler().GetByIdAsync(new GetTransactionByIdRequest { Id = seeded.Id, UserId = _userId });

        Assert.Equal(404, result.StatusCode);
        Assert.Equal("Lançamento não encontrado.", result.Message);
        Assert.Null(result.Data);
    }

    // ---------- GetByPeriod ----------

    [Fact]
    public async Task GetByPeriod_ReturnsOnlyTheUsersTransactionsInsideThePeriod_IncludingTheLastDay()
    {
        var category = await SeedCategoryAsync();
        var first = await SeedTransactionAsync(category.Id, new DateOnly(2026, 11, 1));
        var last = await SeedTransactionAsync(category.Id, new DateOnly(2026, 11, 30)); // último dia: tem que vir
        await SeedTransactionAsync(category.Id, new DateOnly(2026, 10, 31));            // antes: fora
        await SeedTransactionAsync(category.Id, new DateOnly(2026, 12, 1));             // depois: fora

        var otherUser = Guid.NewGuid();
        var othersCategory = await SeedCategoryAsync(otherUser);
        await SeedTransactionAsync(othersCategory.Id, new DateOnly(2026, 11, 15), userId: otherUser);

        var result = await NewHandler().GetByPeriodAsync(new GetTransactionsByPeriodRequest
        {
            StartDate = new DateOnly(2026, 11, 1), EndDate = new DateOnly(2026, 11, 30), UserId = _userId,
        });

        Assert.Equal(200, result.StatusCode);
        Assert.Equal(2, result.TotalCount);
        Assert.Equal([last.Id, first.Id], result.Data!.Select(x => x.Id)); // mais recente primeiro
        Assert.All(result.Data!, x => Assert.NotNull(x.Category));
    }

    [Fact]
    public async Task GetByPeriod_SameDay_NewestCreatedComesFirst()
    {
        var category = await SeedCategoryAsync();
        var older = await SeedTransactionAsync(category.Id, Nov28);
        var newer = await SeedTransactionAsync(category.Id, Nov28);

        var result = await NewHandler().GetByPeriodAsync(new GetTransactionsByPeriodRequest
        {
            StartDate = Nov28, EndDate = Nov28, UserId = _userId,
        });

        Assert.Equal([newer.Id, older.Id], result.Data!.Select(x => x.Id));
    }

    [Fact]
    public async Task GetByPeriod_PagesDoNotRepeatOrSkipItems_EvenOnTheSameDay()
    {
        // 25 lançamentos no MESMO dia: sem o ThenByDescending(Id), a ordem entre eles não seria garantida
        var category = await SeedCategoryAsync();
        var seededIds = new List<long>();
        for (var i = 0; i < 25; i++)
            seededIds.Add((await SeedTransactionAsync(category.Id, Nov28)).Id);

        // Limite deste teste: com poucas linhas o Postgres costuma devolver os empates numa ordem
        // que por sorte já é a certa, então ele passaria mesmo sem o ThenByDescending(Id).
        // Ele garante o contrato (sem repetir, sem pular, na ordem); quem garante o desempate é o código.
        var seen = new List<long>();
        for (var page = 1; page <= 3; page++)
        {
            var result = await NewHandler().GetByPeriodAsync(new GetTransactionsByPeriodRequest
            {
                StartDate = Nov28, EndDate = Nov28, PageNumber = page, PageSize = 10, UserId = _userId,
            });

            Assert.Equal(25, result.TotalCount);
            Assert.Equal(3, result.TotalPages);
            Assert.Equal(page == 3 ? 5 : 10, result.Data!.Count);
            seen.AddRange(result.Data.Select(x => x.Id));
        }

        Assert.Equal(25, seen.Distinct().Count());                   // nenhum repetido
        Assert.Equal(seededIds.OrderDescending(), seen);             // nenhum pulado, na ordem certa
    }

    [Fact]
    public async Task GetByPeriod_PageAfterTheLast_Returns200WithEmptyList()
    {
        var category = await SeedCategoryAsync();
        await SeedTransactionAsync(category.Id, Nov28);

        var result = await NewHandler().GetByPeriodAsync(new GetTransactionsByPeriodRequest
        {
            StartDate = Nov28, EndDate = Nov28, PageNumber = 9, UserId = _userId,
        });

        Assert.Equal(200, result.StatusCode);
        Assert.Empty(result.Data!);
        Assert.Equal(1, result.TotalCount); // o total continua certo
    }

    [Fact]
    public async Task GetByPeriod_NoDates_UsesCurrentMonth()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var firstDay = new DateOnly(today.Year, today.Month, 1);
        var category = await SeedCategoryAsync();
        var inside = await SeedTransactionAsync(category.Id, firstDay);
        await SeedTransactionAsync(category.Id, firstDay.AddDays(-1));   // último dia do mês passado
        await SeedTransactionAsync(category.Id, firstDay.AddMonths(1));  // 1º dia do mês que vem

        var result = await NewHandler().GetByPeriodAsync(new GetTransactionsByPeriodRequest { UserId = _userId });

        Assert.Equal([inside.Id], result.Data!.Select(x => x.Id));
    }

    [Fact]
    public async Task GetByPeriod_OnlyStart_EndsAtTheEndOfTheStartsMonth()
    {
        // Início em dezembro: o fim tem que ser 31/12, e não o fim do mês atual
        var category = await SeedCategoryAsync();
        var dec10 = await SeedTransactionAsync(category.Id, new DateOnly(2026, 12, 10));
        var dec31 = await SeedTransactionAsync(category.Id, new DateOnly(2026, 12, 31));
        await SeedTransactionAsync(category.Id, new DateOnly(2027, 1, 1));

        var result = await NewHandler().GetByPeriodAsync(new GetTransactionsByPeriodRequest
        {
            StartDate = new DateOnly(2026, 12, 10), UserId = _userId,
        });

        Assert.Equal([dec31.Id, dec10.Id], result.Data!.Select(x => x.Id));
    }

    [Fact]
    public async Task GetByPeriod_OnlyEnd_StartsAtTheFirstDayOfTheEndsMonth()
    {
        // Fevereiro de ano não bissexto, para conferir a conta de mês
        var category = await SeedCategoryAsync();
        var feb1 = await SeedTransactionAsync(category.Id, new DateOnly(2027, 2, 1));
        await SeedTransactionAsync(category.Id, new DateOnly(2027, 1, 31));

        var result = await NewHandler().GetByPeriodAsync(new GetTransactionsByPeriodRequest
        {
            EndDate = new DateOnly(2027, 2, 28), UserId = _userId,
        });

        Assert.Equal([feb1.Id], result.Data!.Select(x => x.Id));
    }

    // ---------- Update ----------

    [Fact]
    public async Task Update_Existing_Returns200AndSavesAllFields()
    {
        var category = await SeedCategoryAsync();
        var newCategory = await SeedCategoryAsync();
        var seeded = await SeedTransactionAsync(category.Id, Nov28);

        var result = await NewHandler().UpdateAsync(ValidUpdate(seeded.Id, newCategory.Id));

        Assert.Equal(200, result.StatusCode);
        Assert.Equal("Lançamento atualizado com sucesso.", result.Message);

        var saved = await FindInDbAsync(seeded.Id);
        Assert.Equal(99.99m, saved!.Amount);
        Assert.Equal(new DateOnly(2026, 11, 15), saved.Date);
        Assert.Equal("Corrigido", saved.Description);
        Assert.Equal(newCategory.Id, saved.CategoryId); // trocar de categoria é permitido
    }

    [Fact]
    public async Task Update_OfAnotherUser_Returns404AndDoesNotChange()
    {
        var otherUser = Guid.NewGuid();
        var category = await SeedCategoryAsync(otherUser);
        var seeded = await SeedTransactionAsync(category.Id, Nov28, amount: 10m, userId: otherUser);

        var result = await NewHandler().UpdateAsync(ValidUpdate(seeded.Id, category.Id));

        Assert.Equal(404, result.StatusCode);
        Assert.Equal("Lançamento não encontrado.", result.Message);
        Assert.Equal(10m, (await FindInDbAsync(seeded.Id))!.Amount);
    }

    [Fact]
    public async Task Update_MovingToCategoryOfAnotherUser_Returns404AndDoesNotChange()
    {
        // O IDOR mais fácil de esquecer: o lançamento é seu, mas a categoria de destino não é
        var category = await SeedCategoryAsync();
        var othersCategory = await SeedCategoryAsync(Guid.NewGuid());
        var seeded = await SeedTransactionAsync(category.Id, Nov28);

        var result = await NewHandler().UpdateAsync(ValidUpdate(seeded.Id, othersCategory.Id));

        Assert.Equal(404, result.StatusCode);
        Assert.Equal("Categoria não encontrada.", result.Message);
        Assert.Equal(category.Id, (await FindInDbAsync(seeded.Id))!.CategoryId);
    }

    [Fact]
    public async Task Update_BlankDescription_IsSavedAsNull()
    {
        var category = await SeedCategoryAsync();
        var seeded = await SeedTransactionAsync(category.Id, Nov28);
        var request = ValidUpdate(seeded.Id, category.Id);
        request.Description = "   ";

        await NewHandler().UpdateAsync(request);

        Assert.Null((await FindInDbAsync(seeded.Id))!.Description);
    }

    // ---------- Delete ----------

    [Fact]
    public async Task Delete_Existing_Returns200AndRemoves()
    {
        var category = await SeedCategoryAsync();
        var seeded = await SeedTransactionAsync(category.Id, Nov28);

        var result = await NewHandler().DeleteAsync(new DeleteTransactionRequest { Id = seeded.Id, UserId = _userId });

        Assert.Equal(200, result.StatusCode);
        Assert.Equal("Lançamento excluído com sucesso.", result.Message);
        Assert.Null(await FindInDbAsync(seeded.Id));
    }

    [Fact]
    public async Task Delete_OfAnotherUser_Returns404AndKeepsIt()
    {
        var otherUser = Guid.NewGuid();
        var category = await SeedCategoryAsync(otherUser);
        var seeded = await SeedTransactionAsync(category.Id, Nov28, userId: otherUser);

        var result = await NewHandler().DeleteAsync(new DeleteTransactionRequest { Id = seeded.Id, UserId = _userId });

        Assert.Equal(404, result.StatusCode);
        Assert.NotNull(await FindInDbAsync(seeded.Id));
    }
}
