using Trocado.Core.Enums;

namespace Trocado.Core.Models;

public class Category
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public ETransactionType Type { get; set; }
    public decimal? MonthlyLimit { get; set; }
    public Guid UserId { get; set; }
}