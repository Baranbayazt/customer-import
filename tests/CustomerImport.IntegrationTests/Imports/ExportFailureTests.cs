using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CustomerImport.IntegrationTests.Fixtures;

namespace CustomerImport.IntegrationTests.Imports;

public class ExportFailureTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Export_that_fails_before_the_first_row_is_a_500_problem_not_a_broken_download()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var job = await factory.UploadAndWaitAsync(client, new CsvBuilder().Valid().Raw("C,A,B,1,e,p,b,c").Build());
        await factory.Database.ExecuteAsync("ALTER TABLE import_row_errors RENAME TO import_row_errors_gone");
        try
        {
            var response = await client.GetAsync($"/api/v1/imports/{job.GetProperty("id").GetGuid()}/errors/export");

            response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
            response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
            response.Content.Headers.ContentDisposition.ShouldBeNull();
            (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().ShouldBe("INTERNAL_ERROR");
        }
        finally
        {
            await factory.Database.ExecuteAsync("ALTER TABLE import_row_errors_gone RENAME TO import_row_errors");
        }
    }
}
