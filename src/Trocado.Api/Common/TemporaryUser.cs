namespace Trocado.Api.Common;

// TODO: remover quando o Identity chegar — o UserId passará a vir do token do usuário logado.
// Guid FIXO de propósito: se fosse Guid.NewGuid(), cada reinício da Api viraria um "usuário novo"
// e as categorias criadas antes deixariam de aparecer.
public static class TemporaryUser
{
    public static readonly Guid Id = Guid.Parse("f8a6dac4-fa88-49d2-bfff-e4879908c423");
}
