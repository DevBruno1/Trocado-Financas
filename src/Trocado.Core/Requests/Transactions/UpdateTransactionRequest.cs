using System.ComponentModel.DataAnnotations;

namespace Trocado.Core.Requests.Transactions;

public class UpdateTransactionRequest : Request
{
    public long Id { get; set; }

    [Range(0.01, Configuration.MaxAmount, ErrorMessage = "O valor deve ser maior que zero.")]
    public decimal Amount { get; set; }

    [Required(ErrorMessage = "Informe a data do lançamento.")]
    public DateOnly? Date { get; set; }

    [MaxLength(Configuration.TransactionDescriptionMaxLength, ErrorMessage = "A descrição pode ter no máximo {1} caracteres.")]
    public string? Description { get; set; }

    [Range(1, long.MaxValue, ErrorMessage = "Selecione uma categoria.")]
    public long CategoryId { get; set; }
}