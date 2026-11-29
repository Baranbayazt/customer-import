using CustomerImport.Domain.Users;

namespace CustomerImport.Application.Abstractions;

public sealed record AccessToken(string Value, int ExpiresInSeconds);

public interface ITokenService
{
    AccessToken Create(User user);
}
