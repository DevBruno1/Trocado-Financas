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
}
