using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CustomerImport.IntegrationTests.Fixtures;

namespace CustomerImport.IntegrationTests.Imports;

public class ErrorReportTests(ApiFactory factory) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private HttpClient _client = null!;
    private Guid _jobId;

    public async Task InitializeAsync()
    {
        _client = await factory.CreateAuthenticatedClientAsync();
        var duplicate = CsvBuilder.NextNationalId();
        var builder = new CsvBuilder().Valid(duplicate);
        for (var row = 3; row <= 252; row++)
        {
            if (row % 5 == 0)
            {
                builder.Raw($"=C{row},A,B,123,bad,05321234567,1990-04-12,2024-01-15"); // invalid, formula-like first cell
            }
            else if (row % 7 == 0)
            {
                builder.Valid(duplicate);
            }
            else
            {
                builder.Valid();
            }
        }

        _jobId = (await factory.UploadAndWaitAsync(_client, builder.Build())).GetProperty("id").GetGuid();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<(int Invalid, int Duplicate)> Counters()
    {
        var job = await _client.GetFromJsonAsync<JsonElement>($"/api/v1/imports/{_jobId}");
        return (job.GetProperty("invalidRows").GetInt32(), job.GetProperty("duplicateRows").GetInt32());
    }

    [Fact]
    public async Task Keyset_paging_walks_every_error_once_in_row_order()
    {
        var (invalid, duplicate) = await Counters();
        var rows = new List<int>();
        var after = 0;
        while (true)
        {
            var page = await _client.GetFromJsonAsync<JsonElement>($"/api/v1/imports/{_jobId}/errors?afterRow={after}&limit=7");
            rows.AddRange(page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("rowNumber").GetInt32()));
            if (!page.GetProperty("hasMore").GetBoolean())
            {
                break;
            }

            after = page.GetProperty("nextAfterRow").GetInt32();
        }

        rows.Count.ShouldBe(invalid + duplicate);
        rows.ShouldBe(rows.Order().Distinct().ToList());
    }

    [Theory]
    [InlineData("Validation")]
    [InlineData("Duplicate")]
    public async Task Error_type_filter_returns_only_that_type(string type)
    {
        var response = await _client.GetAsync($"/api/v1/imports/{_jobId}/errors?errorType={type}&limit=500");
        response.Headers.CacheControl!.NoStore.ShouldBeTrue(); // rows carry personal data
        var page = await response.Content.ReadFromJsonAsync<JsonElement>();

        var items = page.GetProperty("items").EnumerateArray().ToList();
        items.ShouldNotBeEmpty();
        items.ShouldAllBe(i => i.GetProperty("errorType").GetString() == type);
        items[0].GetProperty("errorMessage").GetString().ShouldNotBeNullOrWhiteSpace();
        items[0].GetProperty("rawLine").GetString().ShouldNotBeNullOrWhiteSpace();
    }

    [Theory]
    [InlineData("limit=0")]
    [InlineData("limit=501")]
    [InlineData("afterRow=-1")]
    [InlineData("errorType=Nope")]
    [InlineData("limit=abc")]
    public async Task Out_of_range_parameters_are_400(string query)
    {
        var response = await _client.GetAsync($"/api/v1/imports/{_jobId}/errors?{query}");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().ShouldBe("INVALID_REQUEST");
    }

    [Fact]
    public async Task Export_is_a_streamed_csv_attachment_safe_to_open_in_excel()
    {
        var (invalid, duplicate) = await Counters();

        var response = await _client.GetAsync($"/api/v1/imports/{_jobId}/errors/export");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        response.Content.Headers.ContentType!.ToString().ShouldBe("text/csv; charset=utf-8");
        response.Content.Headers.ContentDisposition!.DispositionType.ShouldBe("attachment");
        response.Content.Headers.ContentDisposition.FileName!.Trim('"').ShouldMatch(@"^IMP-\d{8}-\d{6}-hatalar\.csv$");
        var bytes = await response.Content.ReadAsByteArrayAsync();
        bytes[..3].ShouldBe(new byte[] { 0xEF, 0xBB, 0xBF });
        var lines = Encoding.UTF8.GetString(bytes[3..]).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        lines[0].ShouldBe("Row Number,Error Type,Error Codes,Error Message,Raw Line");
        lines.Length.ShouldBe(invalid + duplicate + 1);
        lines.ShouldContain(l => l.Contains(",'=C5,", StringComparison.Ordinal) || l.Contains("\"'=C5,", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Summary_counts_each_code_and_reports_timing()
    {
        var summary = await _client.GetFromJsonAsync<JsonElement>($"/api/v1/imports/{_jobId}/summary");

        summary.GetProperty("status").GetString().ShouldBe("PartiallyCompleted");
        summary.GetProperty("durationSeconds").GetDouble().ShouldBeGreaterThanOrEqualTo(0);
        var breakdown = summary.GetProperty("errorBreakdown").EnumerateArray()
            .ToDictionary(e => e.GetProperty("code").GetString()!, e => e.GetProperty("count").GetInt32());
        breakdown["INVALID_NATIONAL_ID_FORMAT"].ShouldBe(50);
        breakdown["INVALID_EMAIL"].ShouldBe(50);
        breakdown["DUPLICATE_NATIONAL_ID_IN_FILE"].ShouldBe(summary.GetProperty("duplicateRows").GetInt32());
    }

    [Fact]
    public async Task Summary_of_a_job_still_running_is_409()
    {
        var operatorId = await factory.Database.ScalarAsync<Guid>("SELECT id FROM users WHERE username = 'user1'");
        var running = await JobSeed.JobAsync(factory.Database, CustomerImport.Domain.Imports.ImportStatus.Processing, owner: operatorId);

        var response = await _client.GetAsync($"/api/v1/imports/{running.Id}/summary");

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().ShouldBe("IMPORT_NOT_FINISHED");
    }

    [Fact]
    public async Task Export_of_a_job_still_running_is_409_instead_of_a_partial_file()
    {
        var operatorId = await factory.Database.ScalarAsync<Guid>("SELECT id FROM users WHERE username = 'user1'");
        var running = await JobSeed.JobAsync(factory.Database, CustomerImport.Domain.Imports.ImportStatus.Processing, owner: operatorId);

        var response = await _client.GetAsync($"/api/v1/imports/{running.Id}/errors/export");

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        response.Content.Headers.ContentDisposition.ShouldBeNull();
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().ShouldBe("IMPORT_NOT_FINISHED");
    }

    [Theory]
    [InlineData("errors")]
    [InlineData("errors/export")]
    [InlineData("summary")]
    public async Task Another_operators_job_is_404_on_every_sub_resource(string path)
    {
        var admin = await factory.CreateAuthenticatedClientAsync("admin");
        var adminJob = (await factory.UploadAndWaitAsync(admin, new CsvBuilder().Valid().Build())).GetProperty("id").GetGuid();

        (await _client.GetAsync($"/api/v1/imports/{adminJob}/{path}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await admin.GetAsync($"/api/v1/imports/{_jobId}/{path}")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
