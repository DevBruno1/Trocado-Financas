using System.ComponentModel.DataAnnotations;

namespace Trocado.Core.Requests.Goals;

public class UpdateGoalRequest : Request
{
    public long Id { get; set; }

    [Required(ErrorMessage = "O nome da meta é obrigatório.")]
    [MaxLength(Configuration.GoalNameMaxLength, ErrorMessage = "O nome da meta pode ter no máximo {1} caracteres.")]
    [MinLength(Configuration.GoalNameMinLength, ErrorMessage = "O nome da meta precisa ter pelo menos {1} caracteres.")]
    public string Name { get; set; } = string.Empty;

    [Range(0.01, Configuration.MaxAmount, ErrorMessage = "O valor da meta deve ser maior que zero.")]
    public decimal TargetAmount { get; set; }

    // Opcional. Prazo no passado NÃO é validado na v1: precisa dar para editar uma meta atrasada,
    // e o "hoje" da Api é UTC (v2: TimeProvider + fuso de São Paulo).
    public DateOnly? Deadline { get; set; }
}
