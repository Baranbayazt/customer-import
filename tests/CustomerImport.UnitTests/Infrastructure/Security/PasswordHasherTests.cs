using CustomerImport.Infrastructure.Security;

namespace CustomerImport.UnitTests.Infrastructure.Security;

public class PasswordHasherTests
{
    private readonly AspNetPasswordHasher _sut = new();

    [Fact]
    public void Hash_round_trips_and_does_not_store_the_plain_password()
    {
        var hash = _sut.Hash("s3cret!");

        hash.ShouldNotContain("s3cret!");
        _sut.Verify(hash, "s3cret!").ShouldBeTrue();
        _sut.Verify(hash, "wrong").ShouldBeFalse();
    }

    [Fact]
    public void Dummy_comparison_never_succeeds()
    {
        _sut.VerifyAgainstDummy("anything").ShouldBeFalse();
    }
}
