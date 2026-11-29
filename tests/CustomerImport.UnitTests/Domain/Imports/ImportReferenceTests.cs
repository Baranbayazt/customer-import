using CustomerImport.Domain.Imports;

namespace CustomerImport.UnitTests.Domain.Imports;

public class ImportReferenceTests
{
    [Fact]
    public void Reference_uses_the_istanbul_date_and_a_padded_sequence()
    {
        var utc = new DateTimeOffset(2026, 11, 28, 20, 15, 0, TimeSpan.Zero);

        ImportReference.Create(utc, 42).ShouldBe("IMP-20261128-000042");
    }

    [Fact]
    public void Late_evening_utc_already_belongs_to_the_next_istanbul_day()
    {
        var utc = new DateTimeOffset(2026, 11, 28, 21, 30, 0, TimeSpan.Zero);

        ImportReference.Create(utc, 7).ShouldBe("IMP-20261129-000007");
    }
}
