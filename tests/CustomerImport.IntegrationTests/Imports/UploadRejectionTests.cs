using System.Net;
using System.Text;
using System.Text.Json;
using CustomerImport.IntegrationTests.Fixtures;

namespace CustomerImport.IntegrationTests.Imports;

public class SmallLimitApiFactory : ApiFactory
{
    protected override IDictionary<string, string?> ExtraSettings => new Dictionary<string, string?>
    {
        ["Import:MaxFileSizeBytes"] = "2048",
        ["Import:MaxRows"] = "5",
    };
}

public class UploadRejectionTests(SmallLimitApiFactory factory) : IClassFixture<SmallLimitApiFactory>
{
    private async Task<JsonElement> AssertRejected(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        response.StatusCode.ShouldBe(status);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        body.GetProperty("code").GetString().ShouldBe(code);
        (await factory.Database.ScalarAsync<long>("SELECT count(*) FROM import_jobs")).ShouldBe(0);
        var leftovers = Directory.Exists(factory.StoragePath)
            ? Directory.GetFiles(factory.StoragePath, "*", SearchOption.AllDirectories)
            : [];
        leftovers.ShouldBeEmpty();
        return body;
    }

    [Fact]
    public async Task Wrong_extension_is_rejected()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        await AssertRejected(await ApiFactory.UploadAsync(client, new CsvBuilder().Valid().Build(), "musteri.txt"), HttpStatusCode.BadRequest, "FILE_NOT_CSV");
    }

    [Theory]
    [InlineData(new byte[] { 0x43, 0x00, 0x0A })]
    [InlineData(new byte[] { 0x43, 0xC3, 0x28, 0x0A })]
    public async Task Binary_or_invalid_utf8_content_is_rejected(byte[] content)
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        await AssertRejected(await ApiFactory.UploadAsync(client, content, "x.csv"), HttpStatusCode.BadRequest, "FILE_NOT_CSV");
    }

    [Theory]
    [InlineData("")]
    [InlineData("\uFEFF")]
    [InlineData("Customer ID,First Name,Last Name,National ID,Email,Phone,Birth Date,Created Date\n")]
    public async Task Empty_or_header_only_file_is_rejected(string csv)
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        await AssertRejected(await ApiFactory.UploadAsync(client, csv), HttpStatusCode.BadRequest, "FILE_EMPTY");
    }

    [Fact]
    public async Task Data_line_with_broken_quoting_in_place_of_the_header_is_400_not_500()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        const string firstLine = "C1,\"Ayşe,Yılmaz,10000000146,ayse@ornek.com,05321234567,1990-04-12,2024-01-15";

        await AssertRejected(await ApiFactory.UploadAsync(client, firstLine + "\nC2,A,B,1,e,p,b,c\n"), HttpStatusCode.BadRequest, "HEADER_INVALID");
    }

    [Theory]
    [InlineData(",\"Notes")]
    [InlineData(",\"Created Date")]
    public async Task Header_with_a_quote_left_open_is_400(string tail)
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var header = tail == ",\"Created Date"
            ? "Customer ID,First Name,Last Name,National ID,Email,Phone,Birth Date" + tail
            : "Customer ID,First Name,Last Name,National ID,Email,Phone,Birth Date,Created Date" + tail;

        await AssertRejected(await ApiFactory.UploadAsync(client, header + "\nC1,A,B,1,e,p,b,c,n\n"), HttpStatusCode.BadRequest, "HEADER_INVALID");
    }

    [Fact]
    public async Task Missing_columns_are_listed()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var response = await ApiFactory.UploadAsync(client, "Customer ID,First Name,Last Name,Email,Phone,Created Date\nC1,A,B,e,p,c\n");

        var body = await AssertRejected(response, HttpStatusCode.BadRequest, "HEADER_INVALID");
        body.GetProperty("missingColumns").EnumerateArray().Select(e => e.GetString()).ShouldBe(["National ID", "Birth Date"]);
    }

    [Fact]
    public async Task Too_many_rows_is_rejected()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        await AssertRejected(await ApiFactory.UploadAsync(client, new CsvBuilder().ValidRows(6).Build()), HttpStatusCode.BadRequest, "TOO_MANY_ROWS");
    }

    [Fact]
    public async Task File_over_the_size_limit_is_rejected_with_413()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var csv = new CsvBuilder().ValidRows(1).Build() + new string('x', 3000);

        await AssertRejected(await ApiFactory.UploadAsync(client, csv), HttpStatusCode.RequestEntityTooLarge, "FILE_TOO_LARGE");
    }

    [Fact]
    public async Task Missing_file_part_is_rejected()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var form = new MultipartFormDataContent { { new StringContent("x"), "other" } };

        await AssertRejected(await client.PostAsync("/api/v1/imports", form), HttpStatusCode.BadRequest, "FILE_MISSING");
    }

    [Fact]
    public async Task Multipart_without_boundary_is_415()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var content = new StringContent("--x\r\n", Encoding.UTF8);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("multipart/form-data");

        await AssertRejected(await client.PostAsync("/api/v1/imports", content), HttpStatusCode.UnsupportedMediaType, "UNSUPPORTED_MEDIA_TYPE");
    }

    [Fact]
    public async Task Truncated_multipart_body_is_400_not_500()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var content = new StringContent("--b\r\nContent-Disposition: form-data; name=\"file\"; filename=\"a.csv\"\r\n\r\nCustomer ID,", Encoding.UTF8);
        content.Headers.ContentType = System.Net.Http.Headers.MediaTypeHeaderValue.Parse("multipart/form-data; boundary=b");

        await AssertRejected(await client.PostAsync("/api/v1/imports", content), HttpStatusCode.BadRequest, "INVALID_REQUEST");
    }

    [Fact]
    public async Task Non_multipart_body_is_415()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        await AssertRejected(
            await client.PostAsync("/api/v1/imports", new StringContent("a,b", Encoding.UTF8, "text/csv")),
            HttpStatusCode.UnsupportedMediaType, "UNSUPPORTED_MEDIA_TYPE");
    }
}
