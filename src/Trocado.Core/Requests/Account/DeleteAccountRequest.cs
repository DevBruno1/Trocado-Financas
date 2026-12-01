using System.ComponentModel.DataAnnotations;

namespace Trocado.Core.Requests.Account;

// Excluir a conta pede a senha de novo, mesmo com o token válido: o token prova que o aparelho
// está logado, não que é o dono quem está na frente dele (celular desbloqueado, computador
// emprestado). É a mesma ideia do GitHub e do Google antes de uma ação sem volta.
// O UserId (herdado de Request) vem do token, nunca do corpo.
public class DeleteAccountRequest : Request
{
    [Required(ErrorMessage = "Informe a sua senha.")]
    public string Password { get; set; } = string.Empty;
}
