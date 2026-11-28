using Trocado.Core.Enums;

namespace Trocado.Core.Models;

public class Goal
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal TargetAmount { get; set; }
    public DateOnly? Deadline { get; set; }
    public Guid UserId { get; set; }
    public List<GoalContribution> Contributions { get; set; } = [];

    // Calculado, nunca guardado: o saldo vem dos próprios aportes, então nunca fica desatualizado.
    // Só get → o EF não cria coluna; o JSON inclui na resposta.
    // ⚠️ Só enxerga os aportes CARREGADOS: sem .Include(x => x.Contributions), mostra 0.
    public decimal CurrentAmount => Contributions.Sum(c =>
        c.Type == EContributionType.Deposit ? c.Amount : -c.Amount);
}
