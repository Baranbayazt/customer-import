using System.Net;
using System.Net.Http.Json;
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
    private async Task AssertRejected(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        response.StatusCode.ShouldBe(status);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().ShouldBe(code);
        (await factory.Database.ScalarAsync<long>("SELECT count(*) FROM import_jobs")).ShouldBe(0);
        var leftovers = Directory.Exists(factory.StoragePath)
            ? Directory.GetFiles(factory.StoragePath, "*", SearchOption.AllDirectories)
            : [];
        leftovers.ShouldBeEmpty();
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
    [InlineData("Customer ID,First Name,Last Name,National ID,Email,Phone,Birth Date,Created Date\n")]
    public async Task Empty_or_header_only_file_is_rejected(string csv)
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        await AssertRejected(await ApiFactory.UploadAsync(client, csv), HttpStatusCode.BadRequest, "FILE_EMPTY");
    }

    [Fact]
    public async Task Missing_columns_are_listed()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var response = await ApiFactory.UploadAsync(client, "Customer ID,First Name,Last Name,Email,Phone,Created Date\nC1,A,B,e,p,c\n");

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("missingColumns").EnumerateArray().Select(e => e.GetString()).ShouldBe(["National ID", "Birth Date"]);
        await AssertRejected(response, HttpStatusCode.BadRequest, "HEADER_INVALID");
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
    public async Task Non_multipart_body_is_415()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        await AssertRejected(
            await client.PostAsync("/api/v1/imports", new StringContent("a,b", Encoding.UTF8, "text/csv")),
            HttpStatusCode.UnsupportedMediaType, "UNSUPPORTED_MEDIA_TYPE");
    }
}
