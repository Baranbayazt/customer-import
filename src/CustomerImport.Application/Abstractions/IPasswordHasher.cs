namespace CustomerImport.Application.Abstractions;

public interface IPasswordHasher
{
    string Hash(string password);

    bool Verify(string passwordHash, string password);

    /// <summary>
    /// Runs a comparison of the same cost against a fixed hash, so that a missing or disabled
    /// account answers in the same time as a wrong password. The result must never grant access.
    /// </summary>
    bool VerifyAgainstDummy(string password);
}
