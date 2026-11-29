using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CustomerImport.IntegrationTests.Fixtures;

namespace CustomerImport.IntegrationTests.Security;

public class AuthTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Seeded_operator_can_log_in()
    {
        var response = await factory.CreateClient().PostAsJsonAsync(
            "/api/v1/auth/login", new { username = "operator", password = ApiFactory.OperatorPassword });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("accessToken").GetString().ShouldNotBeNullOrWhiteSpace();
        body.GetProperty("tokenType").GetString().ShouldBe("Bearer");
        body.GetProperty("expiresIn").GetInt32().ShouldBeGreaterThan(0);
    }

    [Theory]
    [InlineData("operator", "wrong-password")]
    [InlineData("nobody", "whatever")]
    public async Task Wrong_password_and_unknown_user_get_the_same_401(string username, string password)
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new { username, password });

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("code").GetString().ShouldBe("INVALID_CREDENTIALS");
    }

    [Fact]
    public async Task Missing_fields_are_a_400_with_stable_code()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new { username = "operator" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("code").GetString().ShouldBe("INVALID_REQUEST");
    }

    [Fact]
    public async Task Seeding_is_idempotent_and_stores_hashed_passwords()
    {
        await factory.CreateAuthenticatedClientAsync();

        var users = await factory.Database.ScalarAsync<long>("SELECT count(*) FROM users");
        var plain = await factory.Database.ScalarAsync<long>(
            $"SELECT count(*) FROM users WHERE password_hash LIKE '%{ApiFactory.OperatorPassword}%'");

        users.ShouldBe(2);
        plain.ShouldBe(0);
    }
}

public class HealthTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task Health_endpoints_are_anonymous_and_healthy(string path)
    {
        var response = await factory.CreateClient().GetAsync(path);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
