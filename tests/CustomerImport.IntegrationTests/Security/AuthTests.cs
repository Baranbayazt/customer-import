using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CustomerImport.Application.Abstractions;
using CustomerImport.Infrastructure.Persistence.Seeding;
using CustomerImport.IntegrationTests.Fixtures;
using Microsoft.Extensions.DependencyInjection;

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
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("code").GetString().ShouldBe("INVALID_REQUEST");
        body.GetProperty("detail").GetString().ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Broken_json_is_a_problem_that_does_not_name_internal_types()
    {
        using var content = new StringContent("{\"username\":", System.Text.Encoding.UTF8, "application/json");
        var response = await factory.CreateClient().PostAsync("/api/v1/auth/login", content);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        (await response.Content.ReadAsStringAsync()).ShouldNotContain("CustomerImport.");
    }

    [Theory]
    [InlineData("operator\u0000")]
    [InlineData("\u0000")]
    public async Task Control_characters_in_the_username_are_just_wrong_credentials(string username)
    {
        using var content = new StringContent($"{{\"username\":\"{username}\",\"password\":\"x\"}}", System.Text.Encoding.UTF8, "application/json");
        var response = await factory.CreateClient().PostAsync("/api/v1/auth/login", content);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().ShouldBe("INVALID_CREDENTIALS");
    }

    [Fact]
    public async Task Seeding_is_idempotent_and_stores_verifiable_hashes()
    {
        _ = factory.CreateClient();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var seeder = scope.ServiceProvider.GetRequiredService<UserSeeder>();
            await seeder.SeedAsync(CancellationToken.None);
            await seeder.SeedAsync(CancellationToken.None);
        }

        var users = await factory.Database.ScalarAsync<long>("SELECT count(*) FROM users");
        var hash = await factory.Database.ScalarAsync<string>("SELECT password_hash FROM users WHERE username = 'operator'");

        users.ShouldBe(2);
        hash.ShouldNotBe(ApiFactory.OperatorPassword);
        factory.Services.GetRequiredService<IPasswordHasher>().Verify(hash, ApiFactory.OperatorPassword).ShouldBeTrue();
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
