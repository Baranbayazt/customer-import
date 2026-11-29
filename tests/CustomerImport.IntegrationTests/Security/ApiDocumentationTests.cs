using System.Net;
using System.Text.Json;
using CustomerImport.IntegrationTests.Fixtures;

namespace CustomerImport.IntegrationTests.Security;

/// <summary>Deliverable 4: the API documentation is served and describes every endpoint and the bearer scheme.</summary>
public class ApiDocumentationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task OpenApi_document_lists_every_endpoint_and_the_bearer_scheme()
    {
        var response = await factory.CreateClient().GetAsync("/openapi/v1.json");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        var paths = document.GetProperty("paths").EnumerateObject().Select(p => p.Name).ToList();
        paths.ShouldContain("/api/v1/auth/login");
        paths.ShouldContain("/api/v1/imports");
        paths.ShouldContain("/api/v1/imports/{id}");
        paths.ShouldContain("/api/v1/imports/{id}/summary");
        paths.ShouldContain("/api/v1/imports/{id}/errors");
        paths.ShouldContain("/api/v1/imports/{id}/errors/export");
        document.GetProperty("paths").GetProperty("/api/v1/imports").GetProperty("post").GetProperty("summary").GetString()
            .ShouldNotBeNullOrWhiteSpace();
        document.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer").GetProperty("scheme").GetString().ShouldBe("bearer");
    }

    [Fact]
    public async Task Swagger_ui_is_served()
    {
        var response = await factory.CreateClient().GetAsync("/swagger/index.html");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldContain("swagger-ui");
    }
}
