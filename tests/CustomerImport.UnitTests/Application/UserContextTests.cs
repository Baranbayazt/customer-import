using CustomerImport.Application.Contracts;
using CustomerImport.Domain.Users;

namespace CustomerImport.UnitTests.Application;

public class UserContextTests
{
    [Fact]
    public void Operator_is_restricted_to_own_jobs_and_admin_is_not()
    {
        var id = Guid.NewGuid();

        new UserContext(id, UserRole.Operator).OwnerFilter.ShouldBe(id);
        new UserContext(id, UserRole.Admin).OwnerFilter.ShouldBeNull();
    }
}
