using CustomerImport.Application.Abstractions;
using CustomerImport.Application.Contracts;
using CustomerImport.Domain.Exceptions;
using CustomerImport.Domain.Interfaces;
using CustomerImport.Domain.Users;

namespace CustomerImport.Application.Services;

public sealed class AuthService(IUserRepository users, IPasswordHasher passwordHasher, ITokenService tokens)
{
    private const string InvalidCredentialsMessage = "Kullanıcı adı ya da parola hatalı.";

    public async Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        // A NUL byte cannot be sent to PostgreSQL; no stored username contains one, so it is simply unknown.
        var user = request.Username.Contains('\0')
            ? null
            : await users.FindByUsernameAsync(request.Username, cancellationToken);

        if (user is null)
        {
            passwordHasher.VerifyAgainstDummy(request.Password);
            throw new AuthenticationFailedException(ErrorCodes.InvalidCredentials, InvalidCredentialsMessage);
        }

        if (!user.IsActive)
        {
            passwordHasher.VerifyAgainstDummy(request.Password);
            throw new AuthenticationFailedException(ErrorCodes.AccountDisabled, "Hesap pasif durumda.");
        }

        if (!passwordHasher.Verify(user.PasswordHash, request.Password))
        {
            throw new AuthenticationFailedException(ErrorCodes.InvalidCredentials, InvalidCredentialsMessage);
        }

        var token = tokens.Create(user);
        return new LoginResponse(token.Value, "Bearer", token.ExpiresInSeconds);
    }

    /// <summary>
    /// Checked on every request, so a deactivated account loses access before its token expires and a
    /// token whose role differs from the stored one (re-signed, or issued before a role change) is refused.
    /// </summary>
    public async Task<bool> HasActiveRoleAsync(Guid userId, UserRole role, CancellationToken cancellationToken) =>
        await users.FindActiveRoleAsync(userId, cancellationToken) == role;
}
