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
        var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new { username, password = "x" });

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

        users.ShouldBe(4);
        hash.ShouldNotBe(ApiFactory.OperatorPassword);
        factory.Services.GetRequiredService<IPasswordHasher>().Verify(hash, ApiFactory.OperatorPassword).ShouldBeTrue();
    }
}

public class SeedAccountTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Four_demo_accounts_are_seeded_with_their_roles_and_states()
    {
        _ = factory.CreateClient();

        var accounts = await factory.Database.ScalarAsync<string>(
            "SELECT string_agg(username || ':' || role || ':' || is_active, ',' ORDER BY username) FROM users");

        accounts.ShouldBe("admin:Admin:true,operator:Operator:true,operator2:Operator:true,pasif:Operator:false");
    }

    [Fact]
    public async Task Second_operator_logs_in_and_cannot_see_the_first_operators_uploads()
    {
        var first = await factory.CreateAuthenticatedClientAsync();
        var job = await factory.UploadAndWaitAsync(first, new CsvBuilder().Valid().Build());
        var second = await factory.CreateAuthenticatedClientAsync("operator2");

        (await second.GetAsync($"/api/v1/imports/{job.GetProperty("id").GetGuid()}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var list = await second.GetFromJsonAsync<JsonElement>("/api/v1/imports");
        list.GetProperty("totalItems").GetInt32().ShouldBe(0);
    }

    [Fact]
    public async Task Inactive_demo_account_cannot_log_in()
    {
        var response = await factory.CreateClient().PostAsJsonAsync(
            "/api/v1/auth/login", new { username = "pasif", password = ApiFactory.InactivePassword });

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().ShouldBe("ACCOUNT_DISABLED");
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
