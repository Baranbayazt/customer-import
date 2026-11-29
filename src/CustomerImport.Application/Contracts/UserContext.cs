using CustomerImport.Domain.Users;

namespace CustomerImport.Application.Contracts;

/// <summary>The authenticated caller. Ownership of import jobs is decided here and nowhere else.</summary>
public sealed record UserContext(Guid UserId, UserRole Role)
{
    /// <summary>Null for admins (they see every job), otherwise the caller's own id.</summary>
    public Guid? OwnerFilter => Role == UserRole.Admin ? null : UserId;
}
