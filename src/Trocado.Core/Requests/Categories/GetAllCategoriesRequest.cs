namespace Trocado.Core.Requests.Categories;

// Sem paginação de propósito: uma pessoa tem poucas categorias, e o formulário de
// lançamento precisa de TODAS no dropdown (paginado, a 26ª nunca apareceria).
public class GetAllCategoriesRequest : Request
{
}
