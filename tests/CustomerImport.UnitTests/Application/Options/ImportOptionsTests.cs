using System.ComponentModel.DataAnnotations;
using CustomerImport.Application.Options;

namespace CustomerImport.UnitTests.Application.Options;

public class ImportOptionsTests
{
    private static bool IsValid(ImportOptions options) =>
        Validator.TryValidateObject(options, new ValidationContext(options), [], validateAllProperties: true);

    [Theory]
    [InlineData("-00:00:01")]
    [InlineData("00:00:00")]
    public void Poll_interval_must_be_positive(string interval)
    {
        IsValid(new ImportOptions { PollInterval = TimeSpan.Parse(interval) }).ShouldBeFalse();
    }

    [Fact]
    public void Defaults_are_valid()
    {
        IsValid(new ImportOptions()).ShouldBeTrue();
    }

    [Fact]
    public void Batch_size_limit_in_bytes_must_be_at_least_one_kilobyte()
    {
        IsValid(new ImportOptions { MaxBatchBytes = 1_023 }).ShouldBeFalse();
    }
}
