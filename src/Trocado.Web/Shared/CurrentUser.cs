using Trocado.Core.Responses.Account;

namespace Trocado.Web.Shared;

// Quem está logado (e-mail e nome), carregado UMA vez pelo MainLayout e repassado para as páginas
// com <CascadingValue>. Criado pelo próprio layout, e não registrado no DI: ao sair, o layout é
// destruído junto, e o próximo login começa do zero (sem mostrar o nome da conta anterior).
public class CurrentUser
{
    public ProfileResponse? Profile { get; private set; }

    // O avatar e a saudação escutam: trocou o nome em "Minha conta", eles se atualizam na hora
    public event Action? Changed;

    public void Set(ProfileResponse? profile)
    {
        Profile = profile;
        Changed?.Invoke();
    }
}
