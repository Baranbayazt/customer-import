using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CustomerImport.IntegrationTests.Fixtures;

namespace CustomerImport.IntegrationTests.Imports;

/// <summary>Three operator uploads and one admin upload, created once for the whole class.</summary>
public sealed class HistoryApiFactory : ApiFactory
{
    public List<string> OperatorRefs { get; } = [];

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        var operatorClient = await CreateAuthenticatedClientAsync();
        var admin = await CreateAuthenticatedClientAsync("admin");
        OperatorRefs.Add((await UploadAndWaitAsync(operatorClient, new CsvBuilder().ValidRows(2).Build(), "bir.csv")).GetProperty("referenceNo").GetString()!);
        OperatorRefs.Add((await UploadAndWaitAsync(operatorClient, new CsvBuilder().Raw("C,A,B,1,e,p,b,c").Build(), "iki.csv")).GetProperty("referenceNo").GetString()!);
        OperatorRefs.Add((await UploadAndWaitAsync(operatorClient, new CsvBuilder().Valid().Raw("C,A,B,1,e,p,b,c").Build(), "uc.csv")).GetProperty("referenceNo").GetString()!);
        await UploadAndWaitAsync(admin, new CsvBuilder().Valid().Build(), "admin.csv");
    }
}

public class HistoryTests(HistoryApiFactory factory) : IClassFixture<HistoryApiFactory>, IAsyncLifetime
{
    private HttpClient _operator = null!;
    private HttpClient _admin = null!;
    private List<string> _operatorRefs = null!;

    public async Task InitializeAsync()
    {
        _operator = await factory.CreateAuthenticatedClientAsync();
        _admin = await factory.CreateAuthenticatedClientAsync("admin");
        _operatorRefs = factory.OperatorRefs;
    }
    public Task DisposeAsync() => Task.CompletedTask;

    private static List<string> Refs(JsonElement page) =>
        page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("referenceNo").GetString()!).ToList();

    [Fact]
    public async Task Operator_sees_only_own_uploads_newest_first()
    {
        var page = await _operator.GetFromJsonAsync<JsonElement>("/api/v1/imports");

        Refs(page).ShouldBe(Enumerable.Reverse(_operatorRefs).ToList());
        page.GetProperty("totalItems").GetInt32().ShouldBe(3);
        var first = page.GetProperty("items")[0];
        first.GetProperty("fileName").GetString().ShouldBe("uc.csv");
        first.GetProperty("status").GetString().ShouldBe("PartiallyCompleted");
        first.GetProperty("successRows").GetInt32().ShouldBe(1);
        first.GetProperty("invalidRows").GetInt32().ShouldBe(1);
    }

    [Fact]
    public async Task Admin_sees_everyone()
    {
        var page = await _admin.GetFromJsonAsync<JsonElement>("/api/v1/imports?pageSize=100");

        page.GetProperty("totalItems").GetInt32().ShouldBe(4);
    }

    [Fact]
    public async Task Admin_sees_who_uploaded_each_file_in_the_list_and_the_detail()
    {
        var page = await _admin.GetFromJsonAsync<JsonElement>("/api/v1/imports?pageSize=100");
        var uploaders = page.GetProperty("items").EnumerateArray()
            .ToDictionary(i => i.GetProperty("fileName").GetString()!, i => i.GetProperty("uploadedBy").GetString());
        var id = page.GetProperty("items").EnumerateArray().First(i => i.GetProperty("fileName").GetString() == "bir.csv").GetProperty("id").GetString();
        var detail = await _admin.GetFromJsonAsync<JsonElement>($"/api/v1/imports/{id}");

        uploaders.ShouldBe(new Dictionary<string, string?> { ["bir.csv"] = "user1", ["iki.csv"] = "user1", ["uc.csv"] = "user1", ["admin.csv"] = "admin" }, ignoreOrder: true);
        detail.GetProperty("uploadedBy").GetString().ShouldBe("user1");
    }

    [Fact]
    public async Task Operator_is_not_told_the_uploader()
    {
        var page = await _operator.GetFromJsonAsync<JsonElement>("/api/v1/imports");
        var id = page.GetProperty("items")[0].GetProperty("id").GetString();
        var detail = await _operator.GetFromJsonAsync<JsonElement>($"/api/v1/imports/{id}");

        page.GetProperty("items").EnumerateArray().ShouldAllBe(i => i.GetProperty("uploadedBy").ValueKind == JsonValueKind.Null);
        detail.GetProperty("uploadedBy").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task Paging_sorting_and_status_filter()
    {
        var oldestFirst = await _operator.GetFromJsonAsync<JsonElement>("/api/v1/imports?sort=createdAt&page=2&pageSize=2");
        var failed = await _operator.GetFromJsonAsync<JsonElement>("/api/v1/imports?status=Failed");

        Refs(oldestFirst).ShouldBe([_operatorRefs[2]]);
        oldestFirst.GetProperty("totalPages").GetInt32().ShouldBe(2);
        Refs(failed).ShouldBe([_operatorRefs[1]]);
    }

    [Fact]
    public async Task Date_range_filter_uses_the_upload_date()
    {
        var future = DateTimeOffset.UtcNow.AddDays(1).ToString("O");
        var past = DateTimeOffset.UtcNow.AddDays(-1).ToString("O");

        var none = await _operator.GetFromJsonAsync<JsonElement>($"/api/v1/imports?from={Uri.EscapeDataString(future)}");
        var all = await _operator.GetFromJsonAsync<JsonElement>($"/api/v1/imports?from={Uri.EscapeDataString(past)}&to={Uri.EscapeDataString(future)}");

        none.GetProperty("totalItems").GetInt32().ShouldBe(0);
        all.GetProperty("totalItems").GetInt32().ShouldBe(3);
    }

    [Theory]
    [InlineData("+03:00")]
    [InlineData("-05:00")]
    public async Task Date_filter_accepts_any_utc_offset(string offset)
    {
        var past = DateTimeOffset.UtcNow.AddDays(-1).ToOffset(TimeSpan.Parse(offset.TrimStart('+'))).ToString("yyyy-MM-ddTHH:mm:sszzz");

        var response = await _operator.GetAsync($"/api/v1/imports?from={Uri.EscapeDataString(past)}");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("totalItems").GetInt32().ShouldBe(3);
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("pageSize=101")]
    [InlineData("status=Unknown")]
    [InlineData("sort=fileName")]
    [InlineData("page=abc")]
    public async Task Invalid_parameters_are_400(string query)
    {
        var response = await _operator.GetAsync($"/api/v1/imports?{query}");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("code").GetString().ShouldBe("INVALID_REQUEST");
        body.GetProperty("detail").GetString().ShouldNotBeNullOrWhiteSpace();
    }
}
