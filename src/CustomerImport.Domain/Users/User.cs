using CustomerImport.Domain.Common;

namespace CustomerImport.Domain.Users;

public sealed class User : BaseEntity
{
    private User()
    {
    }

    private User(string username, string passwordHash, UserRole role, DateTimeOffset now)
        : base(now)
    {
        Id = Guid.CreateVersion7(now);
        Username = username;
        PasswordHash = passwordHash;
        Role = role;
    }

    public Guid Id { get; private set; }

    public string Username { get; private set; } = string.Empty;

    public string PasswordHash { get; private set; } = string.Empty;

    public UserRole Role { get; private set; }

    public static User Create(string username, string passwordHash, UserRole role, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(username);
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);
        return new User(username, passwordHash, role, now);
    }
}
