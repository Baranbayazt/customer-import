using CustomerImport.Application.Abstractions;
using CustomerImport.Application.Contracts;
using CustomerImport.Domain.Exceptions;
using CustomerImport.Domain.Interfaces;

namespace CustomerImport.Application.Services;

public sealed class AuthService(IUserRepository users, IPasswordHasher passwordHasher, ITokenService tokens)
{
    private const string InvalidCredentialsMessage = "Kullanıcı adı ya da parola hatalı.";

    public async Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var user = await users.FindByUsernameAsync(request.Username, cancellationToken);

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

    /// <summary>Checked on every request, so a deactivated account loses access before its token expires.</summary>
    public async Task<bool> IsUserActiveAsync(Guid userId, CancellationToken cancellationToken) =>
        await users.FindByIdAsync(userId, cancellationToken) is { IsActive: true };
}
