using System.ComponentModel.DataAnnotations;

namespace Trocado.Core.Requests.Categories;

// Sem Type de propósito: mudar o tipo mudaria junto o tipo de todos os lançamentos da categoria.
public class UpdateCategoryRequest : Request
{
    public long Id { get; set; }

    [Required(ErrorMessage = "O nome da categoria é obrigatório.")]
    [MaxLength(Configuration.CategoryNameMaxLength, ErrorMessage = "O nome da categoria pode ter no máximo {1} caracteres.")]
    [MinLength(Configuration.CategoryNameMinLength, ErrorMessage = "O nome da categoria precisa ter pelo menos {1} caracteres.")]
    public string Name { get; set; } = string.Empty;

    [Range(0.01, 999_999_999.99, ErrorMessage = "O limite mensal deve ser maior que zero.")]
    public decimal? MonthlyLimit { get; set; }
}
