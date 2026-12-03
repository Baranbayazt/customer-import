using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CustomerImport.Infrastructure.Security;
using CustomerImport.IntegrationTests.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace CustomerImport.IntegrationTests.Security;

// HTTP-level port of eczanem jwt-auth.guard / jwt.strategy behaviour, plus job ownership.
public class AuthorizationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private async Task AssertUnauthorized(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("code").GetString().ShouldBe("UNAUTHORIZED");
        body.GetProperty("traceId").GetString().ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Protected_endpoint_without_token_is_401()
    {
        await AssertUnauthorized(await factory.CreateClient().GetAsync($"/api/v1/imports/{Guid.NewGuid()}"));
    }

    [Fact]
    public async Task Tampered_token_is_401()
    {
        var client = await factory.CreateAuthenticatedClientAsync();
        var token = client.DefaultRequestHeaders.Authorization!.Parameter!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token[..^4] + "AAAA");

        await AssertUnauthorized(await client.GetAsync($"/api/v1/imports/{Guid.NewGuid()}"));
    }

    [Fact]
    public async Task Token_of_a_user_deactivated_after_login_is_rejected()
    {
        var client = await factory.CreateAuthenticatedClientAsync("admin");
        await factory.Database.ExecuteAsync("UPDATE users SET is_active = false WHERE username = 'admin'");
        try
        {
            await AssertUnauthorized(await client.GetAsync($"/api/v1/imports/{Guid.NewGuid()}"));

            var login = await factory.CreateClient().PostAsJsonAsync(
                "/api/v1/auth/login", new { username = "admin", password = ApiFactory.AdminPassword });
            (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().ShouldBe("ACCOUNT_DISABLED");
        }
        finally
        {
            await factory.Database.ExecuteAsync("UPDATE users SET is_active = true WHERE username = 'admin'");
        }
    }

    [Fact]
    public async Task Operator_cannot_see_someone_elses_job_but_admin_can()
    {
        var admin = await factory.CreateAuthenticatedClientAsync("admin");
        var job = await factory.UploadAndWaitAsync(admin, new CsvBuilder().Valid().Build());
        var id = job.GetProperty("id").GetGuid();

        var asOperator = await (await factory.CreateAuthenticatedClientAsync()).GetAsync($"/api/v1/imports/{id}");
        var asAdmin = await admin.GetAsync($"/api/v1/imports/{id}");

        asOperator.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await asOperator.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().ShouldBe("NOT_FOUND");
        asAdmin.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Unknown_job_is_404()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        (await client.GetAsync($"/api/v1/imports/{Guid.NewGuid()}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("Root")]
    [InlineData("admin")]
    [InlineData("1")]
    [InlineData(null)]
    public async Task Correctly_signed_token_with_an_unknown_role_is_401(string? role)
    {
        await AssertUnauthorized(await ClientWithForgedRole(role));
    }

    [Fact]
    public async Task Operator_token_re_signed_as_admin_is_401()
    {
        // Whoever holds the signing key (e.g. the published .env.example default) must not be able to
        // promote themselves: the stored role decides, not the claim.
        await AssertUnauthorized(await ClientWithForgedRole("Admin"));
    }

    [Fact]
    public async Task Correctly_signed_token_with_two_roles_is_401()
    {
        await AssertUnauthorized(await ClientWithForgedRole(new[] { "Operator", "Admin" }));
    }

    private async Task<HttpResponseMessage> ClientWithForgedRole(object? role)
    {
        var real = await factory.CreateAuthenticatedClientAsync();
        var subject = new JsonWebToken(real.DefaultRequestHeaders.Authorization!.Parameter).Subject;
        var claims = new Dictionary<string, object> { ["sub"] = subject };
        if (role is not null)
        {
            claims["role"] = role;
        }

        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = factory.Services.GetRequiredService<IOptions<JwtOptions>>().Value.Issuer,
            Audience = factory.Services.GetRequiredService<IOptions<JwtOptions>>().Value.Audience,
            Expires = DateTime.UtcNow.AddMinutes(5),
            Claims = claims,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(ApiFactory.SigningKey)), SecurityAlgorithms.HmacSha256),
        });
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.GetAsync("/api/v1/imports");
    }

    [Fact]
    public async Task Missing_token_challenge_names_the_bearer_scheme()
    {
        var response = await factory.CreateClient().GetAsync("/api/v1/imports");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.ToString().ShouldStartWith("Bearer");
    }

    [Theory]
    [InlineData("GET", "/api/v1/nope", HttpStatusCode.NotFound, "NOT_FOUND")]
    [InlineData("DELETE", "/api/v1/imports", HttpStatusCode.MethodNotAllowed, "METHOD_NOT_ALLOWED")]
    public async Task Framework_errors_are_full_problem_details(string method, string path, HttpStatusCode status, string code)
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), path));

        response.StatusCode.ShouldBe(status);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("code").GetString().ShouldBe(code);
        body.GetProperty("detail").GetString().ShouldNotBeNullOrWhiteSpace();
        body.GetProperty("traceId").GetString().ShouldNotBeNullOrWhiteSpace();
    }
}
