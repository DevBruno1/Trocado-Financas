using System.ComponentModel.DataAnnotations;
using Trocado.Core.Enums;

namespace Trocado.Core.Requests.Categories;

public class CreateCategoryRequest : Request
{
    [Required(ErrorMessage = "O nome da categoria é obrigatório.")]
    [MaxLength(75, ErrorMessage = "O nome da categoria pode ter no máximo 75 caracteres.")]
    [MinLength(3, ErrorMessage = "O nome da categoria precisa ter pelo menos 3 caracteres.")]
    public string Name { get; set; } = string.Empty;

    [EnumDataType(typeof(ETransactionType), ErrorMessage = "Selecione o tipo da categoria (receita ou despesa).")]
    public ETransactionType Type { get; set; }

    [Range(0.01, 999_999_999.99, ErrorMessage = "O limite mensal deve ser maior que zero.")]
    public decimal? MonthlyLimit { get; set; }
}
