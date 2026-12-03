using CustomerImport.IntegrationTests.Fixtures;

namespace CustomerImport.IntegrationTests.Imports;

/// <summary>Pins the counts documented in samples/README.md, so the README walkthrough stays true.</summary>
public class SampleFileTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    public static string SamplePath(string fileName = "customers-10k.csv")
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "samples", fileName)))
        {
            directory = directory.Parent;
        }

        return Path.Combine(directory?.FullName ?? throw new FileNotFoundException($"samples/{fileName}"), "samples", fileName);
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

    [Fact]
    public async Task Mixed_sample_gives_the_documented_result()
    {
        // quickstart §4 uploads this file; samples/README.md lists the same counts.
        var client = await factory.CreateAuthenticatedClientAsync("user2");
        var csv = await File.ReadAllTextAsync(SamplePath("customers-mixed-1k.csv"));

        var result = await factory.UploadAndWaitAsync(client, csv, "customers-mixed-1k.csv");

        result.GetProperty("status").GetString().ShouldBe("PartiallyCompleted");
        result.GetProperty("totalRows").GetInt32().ShouldBe(1_000);
        result.GetProperty("successRows").GetInt32().ShouldBe(828);
        result.GetProperty("invalidRows").GetInt32().ShouldBe(108);
        result.GetProperty("duplicateRows").GetInt32().ShouldBe(64);
    }
}
