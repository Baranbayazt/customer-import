using CustomerImport.Application.Abstractions;
using CustomerImport.Application.Contracts;
using CustomerImport.Application.Services;
using CustomerImport.Domain.Exceptions;
using CustomerImport.Domain.Interfaces;
using CustomerImport.Domain.Users;
using NSubstitute;

namespace CustomerImport.UnitTests.Application.Services;

// Scenarios ported from eczanem: auth.service.test.ts (login) and account-lockout.service.test.ts
// (dummy-hash comparison). Lockout, refresh tokens and security stamps are intentionally not ported.
public class AuthServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 10, 0, 0, TimeSpan.Zero);

    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly IPasswordHasher _hasher = Substitute.For<IPasswordHasher>();
    private readonly ITokenService _tokens = Substitute.For<ITokenService>();
    private readonly AuthService _sut;

    public AuthServiceTests()
    {
        _tokens.Create(Arg.Any<User>()).Returns(new AccessToken("jwt-value", 3600));
        _sut = new AuthService(_users, _hasher, _tokens);
    }

    private User ActiveUser()
    {
        var user = User.Create("operator", "real-hash", UserRole.Operator, Now);
        _users.FindByUsernameAsync("operator", Arg.Any<CancellationToken>()).Returns(user);
        return user;
    }

    [Fact]
    public async Task Unknown_user_is_rejected_with_invalid_credentials()
    {
        var ex = await Should.ThrowAsync<AuthenticationFailedException>(
            () => _sut.LoginAsync(new LoginRequest("ghost", "secret"), CancellationToken.None));

        ex.Code.ShouldBe(ErrorCodes.InvalidCredentials);
    }

    [Fact]
    public async Task Unknown_user_still_runs_a_password_comparison_to_equalise_timing()
    {
        await Should.ThrowAsync<AuthenticationFailedException>(
            () => _sut.LoginAsync(new LoginRequest("ghost", "secret"), CancellationToken.None));

        _hasher.Received(1).VerifyAgainstDummy("secret");
    }

    [Fact]
    public async Task Unknown_user_is_rejected_even_if_dummy_comparison_matches()
    {
        _hasher.VerifyAgainstDummy(Arg.Any<string>()).Returns(true);

        await Should.ThrowAsync<AuthenticationFailedException>(
            () => _sut.LoginAsync(new LoginRequest("ghost", "secret"), CancellationToken.None));

        _tokens.DidNotReceive().Create(Arg.Any<User>());
    }

    [Fact]
    public async Task Wrong_password_gets_the_same_code_as_unknown_user()
    {
        ActiveUser();
        _hasher.Verify("real-hash", "wrong").Returns(false);

        var ex = await Should.ThrowAsync<AuthenticationFailedException>(
            () => _sut.LoginAsync(new LoginRequest("operator", "wrong"), CancellationToken.None));

        ex.Code.ShouldBe(ErrorCodes.InvalidCredentials);
        _tokens.DidNotReceive().Create(Arg.Any<User>());
    }

    [Fact]
    public async Task Inactive_user_is_rejected_as_disabled_without_checking_the_real_hash()
    {
        var user = ActiveUser();
        user.Deactivate(Now);

        var ex = await Should.ThrowAsync<AuthenticationFailedException>(
            () => _sut.LoginAsync(new LoginRequest("operator", "secret"), CancellationToken.None));

        ex.Code.ShouldBe(ErrorCodes.AccountDisabled);
        _hasher.Received(1).VerifyAgainstDummy("secret");
        _hasher.DidNotReceive().Verify(Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task Correct_password_returns_bearer_token()
    {
        var user = ActiveUser();
        _hasher.Verify("real-hash", "secret").Returns(true);

        var response = await _sut.LoginAsync(new LoginRequest("operator", "secret"), CancellationToken.None);

        response.AccessToken.ShouldBe("jwt-value");
        response.TokenType.ShouldBe("Bearer");
        response.ExpiresIn.ShouldBe(3600);
        _tokens.Received(1).Create(user);
    }
}

public class AuthServiceActiveUserTests
{
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();

    private AuthService Sut() => new(_users, Substitute.For<IPasswordHasher>(), Substitute.For<ITokenService>());

    [Fact]
    public async Task Missing_user_is_not_active()
    {
        (await Sut().IsUserActiveAsync(Guid.NewGuid(), CancellationToken.None)).ShouldBeFalse();
    }

    [Fact]
    public async Task Deactivated_user_is_not_active_and_active_user_is()
    {
        var now = DateTimeOffset.UtcNow;
        var active = User.Create("operator", "hash", UserRole.Operator, now);
        var inactive = User.Create("old", "hash", UserRole.Operator, now);
        inactive.Deactivate(now);
        _users.FindByIdAsync(active.Id, Arg.Any<CancellationToken>()).Returns(active);
        _users.FindByIdAsync(inactive.Id, Arg.Any<CancellationToken>()).Returns(inactive);

        (await Sut().IsUserActiveAsync(active.Id, CancellationToken.None)).ShouldBeTrue();
        (await Sut().IsUserActiveAsync(inactive.Id, CancellationToken.None)).ShouldBeFalse();
    }
}
