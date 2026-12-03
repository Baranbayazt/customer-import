using CustomerImport.IntegrationTests.Fixtures;

namespace CustomerImport.IntegrationTests.Imports;

/// <summary>Pins the results listed in test-data/README.md, in the upload order it gives.</summary>
public class TestDataTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static string TestDataPath(string fileName)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "test-data")))
        {
            directory = directory.Parent;
        }

        return Path.Combine(directory?.FullName ?? throw new DirectoryNotFoundException("test-data"), "test-data", fileName);
    }

    [Fact]
    public async Task Every_test_file_gives_the_documented_result_in_the_documented_order()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        (string File, string Status, int Total, int Success, int Invalid, int Duplicate)[] expected =
        [
            ("test1_temiz.csv", "Completed", 15, 15, 0, 0),
            ("test1_hatali.csv", "PartiallyCompleted", 16, 5, 11, 0),
            ("test2_temiz.csv", "Completed", 12, 12, 0, 0),
            ("test2_hatali.csv", "Failed", 12, 0, 12, 0),
            ("test3_temiz.csv", "Completed", 10, 10, 0, 0),
            // Three of its national IDs were imported by test1_temiz above.
            ("test3_hatali.csv", "PartiallyCompleted", 12, 5, 1, 6),
            ("test4_temiz.csv", "Completed", 1_000, 1_000, 0, 0),
            ("test4_hatali.csv", "PartiallyCompleted", 1_000, 849, 95, 56),
            ("10bin_1_hatali.csv", "PartiallyCompleted", 10_000, 9_169, 544, 287),
            ("10bin_2_hatali.csv", "PartiallyCompleted", 10_000, 7_650, 1_565, 785),
        ];

        foreach (var file in expected)
        {
            // Bytes, not text: test2_temiz's BOM and CRLF line endings are part of what it tests.
            var result = await factory.UploadAndWaitAsync(client, await File.ReadAllBytesAsync(TestDataPath(file.File)), file.File);

            (result.GetProperty("fileName").GetString(),
             result.GetProperty("status").GetString(),
             result.GetProperty("totalRows").GetInt32(),
             result.GetProperty("successRows").GetInt32(),
             result.GetProperty("invalidRows").GetInt32(),
             result.GetProperty("duplicateRows").GetInt32()).ShouldBe(file);
        }
    }
}
