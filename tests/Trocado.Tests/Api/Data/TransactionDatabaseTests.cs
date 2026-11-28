using Microsoft.EntityFrameworkCore;
using Npgsql;
using Trocado.Core.Enums;
using Trocado.Core.Models;

namespace Trocado.Tests.Api.Data;

// O teste de mapeamento confere a planta; este confere que o Postgres de verdade,
// depois da migration, obedece à planta.
[Collection("Postgres")]
public class TransactionDatabaseTests(PostgresFixture db)
{
    private static readonly Guid UserId = Guid.NewGuid();

    private async Task<Category> CreateCategoryAsync()
    {
        await using var context = db.CreateContext();
        var category = new Category { Name = $"Mercado {Guid.NewGuid():N}", Type = ETransactionType.Expense, UserId = UserId };
        context.Categories.Add(category);
        await context.SaveChangesAsync();
        return category;
    }

    [Fact]
    public async Task Transaction_IsSavedAndReadBack_WithSameValues()
    {
        var category = await CreateCategoryAsync();
        var transaction = new Transaction
        {
            Amount = 1234.56m,
            Date = new DateOnly(2026, 11, 28),
            Description = "Feira",
            CategoryId = category.Id,
            UserId = UserId,
        };

        await using (var context = db.CreateContext())
        {
            context.Transactions.Add(transaction);
            await context.SaveChangesAsync();
        }

        await using var readContext = db.CreateContext();
        var saved = await readContext.Transactions.SingleAsync(t => t.Id == transaction.Id);

        Assert.Equal(1234.56m, saved.Amount);
        Assert.Equal(new DateOnly(2026, 11, 28), saved.Date);
        Assert.Equal(category.Id, saved.CategoryId);
    }

    [Fact]
    public async Task DeletingCategoryWithTransactions_IsRefusedByTheDatabase()
    {
        var category = await CreateCategoryAsync();
        await using (var context = db.CreateContext())
        {
            context.Transactions.Add(new Transaction
            {
                Amount = 10m, Date = new DateOnly(2026, 11, 28), CategoryId = category.Id, UserId = UserId,
            });
            await context.SaveChangesAsync();
        }

        await using var deleteContext = db.CreateContext();
        deleteContext.Categories.Remove(await deleteContext.Categories.SingleAsync(c => c.Id == category.Id));

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => deleteContext.SaveChangesAsync());

        // 23503 = foreign_key_violation: quem recusou foi o Postgres (o Restrict da migration)
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, Assert.IsType<PostgresException>(error.InnerException).SqlState);

        await using var checkContext = db.CreateContext();
        Assert.True(await checkContext.Transactions.AnyAsync(t => t.CategoryId == category.Id)); // nada se perdeu
    }

    [Fact]
    public async Task Transaction_WithNonexistentCategory_IsRefusedByTheDatabase()
    {
        await using var context = db.CreateContext();
        context.Transactions.Add(new Transaction
        {
            Amount = 10m, Date = new DateOnly(2026, 11, 28), CategoryId = long.MaxValue, UserId = UserId,
        });

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, Assert.IsType<PostgresException>(error.InnerException).SqlState);
    }
}
