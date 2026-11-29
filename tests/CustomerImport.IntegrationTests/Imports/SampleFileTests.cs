using CustomerImport.IntegrationTests.Fixtures;

namespace CustomerImport.IntegrationTests.Imports;

/// <summary>Pins the counts documented in samples/README.md, so the README walkthrough stays true.</summary>
public class SampleFileTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    public static string SamplePath()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "samples", "customers-10k.csv")))
        {
            directory = directory.Parent;
        }

        return Path.Combine(directory?.FullName ?? throw new FileNotFoundException("samples/customers-10k.csv"), "samples", "customers-10k.csv");
    }

    [Fact]
    public async Task Sample_file_gives_the_documented_result_and_a_second_upload_imports_nothing()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var csv = await File.ReadAllTextAsync(SamplePath());

        var first = await factory.UploadAndWaitAsync(client, csv, "customers-10k.csv");
        var second = await factory.UploadAndWaitAsync(client, csv, "customers-10k.csv");

        first.GetProperty("status").GetString().ShouldBe("PartiallyCompleted");
        first.GetProperty("totalRows").GetInt32().ShouldBe(10_000);
        first.GetProperty("successRows").GetInt32().ShouldBe(9_208);
        first.GetProperty("invalidRows").GetInt32().ShouldBe(469);
        first.GetProperty("duplicateRows").GetInt32().ShouldBe(323);

        second.GetProperty("status").GetString().ShouldBe("Failed");
        second.GetProperty("successRows").GetInt32().ShouldBe(0);
        second.GetProperty("invalidRows").GetInt32().ShouldBe(469);
        second.GetProperty("duplicateRows").GetInt32().ShouldBe(9_531);
    }
}
