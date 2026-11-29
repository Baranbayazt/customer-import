using System.ComponentModel.DataAnnotations;

namespace CustomerImport.Infrastructure.Persistence.Seeding;

/// <summary>
/// Passwords of the built-in demo accounts, read from the environment. No length rule: for this demo the
/// defaults equal the user names (admin/admin) so a reviewer can log in without looking anything up.
/// </summary>
public sealed class SeedOptions
{
    public const string SectionName = "Seed";

    [Required]
    public string AdminPassword { get; init; } = string.Empty;

    [Required]
    public string User1Password { get; init; } = string.Empty;

    [Required]
    public string User2Password { get; init; } = string.Empty;
}
