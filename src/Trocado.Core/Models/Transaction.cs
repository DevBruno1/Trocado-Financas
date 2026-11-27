namespace Trocado.Core.Models;

public class Transaction
{
    public long Id { get; set; }
    public decimal Amount { get; set; }
    public DateOnly Date { get; set; }
    public string? Description { get; set; }
    public long CategoryId { get; set; }
    public Category Category { get; set; } = null!;
    public Guid UserId { get; set; }
}