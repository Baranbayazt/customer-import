using System.Text.Json;
using CustomerImport.IntegrationTests.Fixtures;

namespace CustomerImport.IntegrationTests.Imports;

public class ValidationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Bad_rows_are_kept_with_every_reason_while_good_rows_are_imported()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var builder = new CsvBuilder();
        var expectedErrors = new Dictionary<int, string>();
        for (var row = 2; row <= 1001; row++)
        {
            if (row % 20 == 0)
            {
                var id = CsvBuilder.NextNationalId();
                builder.Raw($"C{row},,Yılmaz,{id[..10]}{(id[10] - '0' + 1) % 10},bad@@mail,05321234567,1990-04-12,2024-01-15");
                expectedErrors[row] = "REQUIRED_FIRST_NAME,INVALID_NATIONAL_ID_CHECKSUM,INVALID_EMAIL";
            }
            else
            {
                builder.Valid();
            }
        }

        var job = await factory.UploadAndWaitAsync(client, builder.Build());

        job.GetProperty("status").GetString().ShouldBe("PartiallyCompleted");
        job.GetProperty("successRows").GetInt32().ShouldBe(950);
        job.GetProperty("invalidRows").GetInt32().ShouldBe(50);
        job.GetProperty("duplicateRows").GetInt32().ShouldBe(0);
        job.GetProperty("processedRows").GetInt32().ShouldBe(1000);
        var stored = await factory.Database.ScalarAsync<string>($"""
            SELECT string_agg(row_number || '=' || array_to_string(error_codes, ','), ';' ORDER BY row_number)
            FROM import_row_errors WHERE import_job_id = '{job.GetProperty("id").GetGuid()}' AND error_type = 'Validation'
            """);
        stored.ShouldBe(string.Join(';', expectedErrors.Select(e => $"{e.Key}={e.Value}")));
    }

    [Fact]
    public async Task Broken_quotes_and_short_rows_do_not_stop_the_file()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var csv = new CsvBuilder()
            .Valid()
            .Raw("C2,Al\"i,B,1,e,p,b,c")
            .Raw("C3,only,three")
            .Valid()
            .Build();

        var job = await factory.UploadAndWaitAsync(client, csv);

        job.GetProperty("successRows").GetInt32().ShouldBe(2);
        job.GetProperty("invalidRows").GetInt32().ShouldBe(2);
        (await factory.Database.ScalarAsync<string>($"""
            SELECT string_agg(row_number || ':' || error_codes[1] || ':' || raw_line, '|' ORDER BY row_number)
            FROM import_row_errors WHERE import_job_id = '{job.GetProperty("id").GetGuid()}'
            """)).ShouldBe("3:MALFORMED_ROW:C2,Al\"i,B,1,e,p,b,c|4:MALFORMED_ROW:C3,only,three");
    }

    [Fact]
    public async Task File_where_every_row_is_invalid_fails_with_a_reason()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var csv = new CsvBuilder().Raw("C1,A,B,123,e,p,b,c").Raw("C2,A,B,456,e,p,b,c").Build();

        var job = await factory.UploadAndWaitAsync(client, csv);

        job.GetProperty("status").GetString().ShouldBe("Failed");
        job.GetProperty("invalidRows").GetInt32().ShouldBe(2);
        job.GetProperty("failureReason").GetString().ShouldNotBeNullOrWhiteSpace();
        job.GetProperty("completedAt").ValueKind.ShouldBe(JsonValueKind.String);
    }
}
