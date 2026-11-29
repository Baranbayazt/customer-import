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
        result.ClaimsIdentity.FindFirst(JwtTokenService.RoleClaimType)!.Value.ShouldBe("Admin");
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

    public static TheoryData<JwtOptions> MismatchedValidation => new()
    {
        Options with { Issuer = "someone-else" },
        Options with { Audience = "someone-else" },
    };

    [Theory]
    [MemberData(nameof(MismatchedValidation))]
    public async Task Token_for_another_issuer_or_audience_is_rejected(JwtOptions validation)
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var token = new JwtTokenService(Microsoft.Extensions.Options.Options.Create(Options), clock)
            .Create(User.Create("admin", "hash", UserRole.Admin, clock.GetUtcNow()));

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token.Value, JwtTokenService.ValidationParameters(validation));

        result.IsValid.ShouldBeFalse();
    }

    [Fact]
    public async Task Expired_token_is_rejected()
    {
        var issuedAt = DateTimeOffset.UtcNow.AddHours(-2);
        var clock = new FakeTimeProvider(issuedAt);
        var token = new JwtTokenService(Microsoft.Extensions.Options.Options.Create(Options), clock)
            .Create(User.Create("admin", "hash", UserRole.Admin, issuedAt));

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token.Value, JwtTokenService.ValidationParameters(Options));

        result.IsValid.ShouldBeFalse();
        result.Exception.ShouldBeOfType<SecurityTokenExpiredException>();
    }

    [Fact]
    public async Task Unsigned_token_is_rejected()
    {
        var unsigned = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Options.Issuer,
            Audience = Options.Audience,
            Expires = DateTime.UtcNow.AddMinutes(5),
            Claims = new Dictionary<string, object> { [JwtRegisteredClaimNames.Sub] = Guid.NewGuid().ToString() },
        });

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(unsigned, JwtTokenService.ValidationParameters(Options));

        result.IsValid.ShouldBeFalse();
    }

    [Theory]
    [InlineData("short", "customer-import", "customer-import", 60)]
    [InlineData("a-signing-key-that-is-long-enough-12345", "", "customer-import", 60)]
    [InlineData("a-signing-key-that-is-long-enough-12345", "customer-import", " ", 60)]
    [InlineData("a-signing-key-that-is-long-enough-12345", "customer-import", "customer-import", 0)]
    public void Options_validation_rejects_unusable_settings(string key, string issuer, string audience, int lifetime)
    {
        var invalid = new JwtOptions { SigningKey = key, Issuer = issuer, Audience = audience, LifetimeMinutes = lifetime };

        new JwtOptionsValidator().Validate(null, invalid).Failed.ShouldBeTrue();
        new JwtOptionsValidator().Validate(null, Options).Succeeded.ShouldBeTrue();
    }
}
