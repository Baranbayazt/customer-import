using System.Security.Claims;
using CustomerImport.Domain.Users;
using CustomerImport.Infrastructure.Security;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace CustomerImport.UnitTests.Infrastructure.Security;

public class JwtTokenServiceTests
{
    private static readonly JwtOptions Options = new()
    {
        Issuer = "customer-import",
        Audience = "customer-import",
        SigningKey = "unit-test-signing-key-that-is-long-enough-123",
        LifetimeMinutes = 60,
    };

    [Fact]
    public async Task Token_carries_user_id_name_and_role_and_validates_with_the_signing_key()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var user = User.Create("admin", "hash", UserRole.Admin, clock.GetUtcNow());
        var sut = new JwtTokenService(Microsoft.Extensions.Options.Options.Create(Options), clock);

        var token = sut.Create(user);

        token.ExpiresInSeconds.ShouldBe(3600);
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token.Value, JwtTokenService.ValidationParameters(Options));
        result.IsValid.ShouldBeTrue();
        result.ClaimsIdentity.FindFirst(JwtRegisteredClaimNames.Sub)!.Value.ShouldBe(user.Id.ToString());
        result.ClaimsIdentity.FindFirst(ClaimTypes.Role)!.Value.ShouldBe("Admin");
        result.ClaimsIdentity.FindFirst(JwtRegisteredClaimNames.UniqueName)!.Value.ShouldBe("admin");
    }

    [Fact]
    public async Task Token_signed_with_another_key_is_rejected()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var user = User.Create("admin", "hash", UserRole.Admin, clock.GetUtcNow());
        var token = new JwtTokenService(Microsoft.Extensions.Options.Options.Create(Options), clock).Create(user);
        var other = Options with { SigningKey = "another-signing-key-that-is-also-long-enough" };

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token.Value, JwtTokenService.ValidationParameters(other));

        result.IsValid.ShouldBeFalse();
    }

    [Fact]
    public void Options_validation_rejects_short_keys()
    {
        var invalid = Options with { SigningKey = "short" };

        new JwtOptionsValidator().Validate(null, invalid).Failed.ShouldBeTrue();
        new JwtOptionsValidator().Validate(null, Options).Succeeded.ShouldBeTrue();
    }
}
