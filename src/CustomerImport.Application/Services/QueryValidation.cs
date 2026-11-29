using CustomerImport.Domain.Exceptions;

namespace CustomerImport.Application.Services;

internal static class QueryValidation
{
    public static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new ValidationFailedException(ErrorCodes.InvalidRequest, message);
        }
    }

    /// <summary>Enum names only; numeric strings such as "1" are not accepted.</summary>
    public static TEnum? ParseEnum<TEnum>(string? value, string parameter)
        where TEnum : struct, Enum
    {
        if (value is null)
        {
            return null;
        }

        // Exact names only: Enum.TryParse would also accept "1", " Completed" or "A,B" (flags syntax).
        var name = Enum.GetNames<TEnum>().FirstOrDefault(n => n.Equals(value, StringComparison.OrdinalIgnoreCase));
        Require(name is not null, $"'{parameter}' şunlardan biri olmalı: {string.Join(", ", Enum.GetNames<TEnum>())}.");
        return Enum.Parse<TEnum>(name!);
    }
}
