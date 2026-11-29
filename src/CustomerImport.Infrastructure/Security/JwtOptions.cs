using Microsoft.Extensions.Options;

namespace CustomerImport.Infrastructure.Security;

public sealed record JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; init; } = "customer-import";

    public string Audience { get; init; } = "customer-import";

    public string SigningKey { get; init; } = string.Empty;

    public int LifetimeMinutes { get; init; } = 60;
}

public sealed class JwtOptionsValidator : IValidateOptions<JwtOptions>
{
    public ValidateOptionsResult Validate(string? name, JwtOptions options)
    {
        if (options.SigningKey.Length < 32)
        {
            return ValidateOptionsResult.Fail("Jwt:SigningKey must be at least 32 characters.");
        }

        if (string.IsNullOrWhiteSpace(options.Issuer) || string.IsNullOrWhiteSpace(options.Audience))
        {
            return ValidateOptionsResult.Fail("Jwt:Issuer and Jwt:Audience are required.");
        }

        return options.LifetimeMinutes > 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail("Jwt:LifetimeMinutes must be positive.");
    }
}
