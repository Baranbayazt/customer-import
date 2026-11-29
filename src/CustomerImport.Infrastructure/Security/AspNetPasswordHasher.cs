using CustomerImport.Application.Abstractions;
using Microsoft.AspNetCore.Identity;

namespace CustomerImport.Infrastructure.Security;

/// <summary>PBKDF2 hashing from ASP.NET Core Identity, without the rest of Identity.</summary>
public sealed class AspNetPasswordHasher : IPasswordHasher
{
    private static readonly PasswordHasher<object> Hasher = new();
    private static readonly object Subject = new();
    private static readonly string DummyHash = Hasher.HashPassword(Subject, Guid.NewGuid().ToString());

    public string Hash(string password) => Hasher.HashPassword(Subject, password);

    public bool Verify(string passwordHash, string password) =>
        Hasher.VerifyHashedPassword(Subject, passwordHash, password) != PasswordVerificationResult.Failed;

    public bool VerifyAgainstDummy(string password)
    {
        Hasher.VerifyHashedPassword(Subject, DummyHash, password);
        return false;
    }
}
