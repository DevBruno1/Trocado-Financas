using Microsoft.AspNetCore.Identity;

namespace Trocado.Api.Data.Identity;

// Fica na Api, e não no Core: o Core (e o Blazor, que referencia o Core) não precisa
// conhecer o Identity. Para o resto do sistema, o usuário é só um Guid (o UserId dos models).
// IdentityUser<Guid>: o Id é Guid, o mesmo tipo dos UserId que já usamos desde o bloco 1.
public class User : IdentityUser<Guid>
{
    // Só o primeiro nome, opcional: para a saudação ("Boa noite, Bruno") e o avatar com a inicial
    public string? FirstName { get; set; }
}
