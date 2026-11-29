using System.ComponentModel.DataAnnotations;

namespace CustomerImport.Infrastructure.Persistence.Seeding;

/// <summary>Passwords of the two built-in accounts. They come from the environment, never from the repository.</summary>
public sealed class SeedOptions
{
    public const string SectionName = "Seed";

    [Required, MinLength(8)]
    public string OperatorPassword { get; init; } = string.Empty;

    [Required, MinLength(8)]
    public string AdminPassword { get; init; } = string.Empty;
}
