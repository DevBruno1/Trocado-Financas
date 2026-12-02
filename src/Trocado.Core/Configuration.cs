namespace Trocado.Core;

public static class Configuration
{
    public const int DefaultStatusCode = 200;
    public const int DefaultPageNumber = 1;
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 100;

    // Usados no request (DataAnnotations) E no mapeamento do banco: um lugar só para mudar.
    public const int CategoryNameMinLength = 2;
    public const int CategoryNameMaxLength = 50;

    public const int TransactionDescriptionMaxLength = 150;
    public const double MaxAmount = 999_999_999.99;

    public const int GoalNameMinLength = 2;
    public const int GoalNameMaxLength = 50;

    // A descrição da recorrência vira a descrição do lançamento: cabe no limite dele (150)
    public const int RecurrenceDescriptionMinLength = 2;
    public const int RecurrenceDescriptionMaxLength = 80;

    // As MESMAS regras de senha ficam no request (para o Blazor mostrar o erro no formulário)
    // e nas opções do Identity, no Program.cs (a última barreira). Um lugar só para mudar.
    public const int PasswordMinLength = 8;
    public const int PasswordMaxLength = 128;
    public const int EmailMaxLength = 256; // tamanho da coluna de e-mail do Identity

    public const int FeedbackMessageMinLength = 5;
    public const int FeedbackMessageMaxLength = 2000;
    public const int FeedbackPageMaxLength = 200;

    // Só o primeiro nome, para a saudação ("Boa noite, Bruno"): opcional
    public const int FirstNameMaxLength = 40;
}
