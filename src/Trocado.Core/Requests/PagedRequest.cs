using System.ComponentModel.DataAnnotations;

namespace Trocado.Core.Requests;

public abstract class PagedRequest : Request
{
    [Range(1, int.MaxValue, ErrorMessage = "A página deve ser maior que zero.")]
    public int PageNumber { get; set; } = Configuration.DefaultPageNumber;

    [Range(1, Configuration.MaxPageSize, ErrorMessage = "A página deve ter entre 1 e {2} itens.")]
    public int PageSize { get; set; } = Configuration.DefaultPageSize;
}
