using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace CustomerImport.IntegrationTests.Fixtures;

/// <summary>The real API host over a dedicated test database, one per test class.</summary>
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string OperatorPassword = "operator-test-password";
    public const string AdminPassword = "admin-test-password";

    public TestDatabase Database { get; private set; } = null!;

    public string StoragePath { get; } = Path.Combine(Path.GetTempPath(), "ci-uploads-" + Guid.NewGuid().ToString("N"));

    protected virtual IDictionary<string, string?> ExtraSettings => new Dictionary<string, string?>();

    public async Task InitializeAsync() => Database = await TestDatabase.CreateAsync();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            var settings = new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = Database.ConnectionString,
                ["Database:MigrateOnStartup"] = "false",
                ["Jwt:SigningKey"] = "integration-test-signing-key-0123456789abcdef",
                ["Seed:OperatorPassword"] = OperatorPassword,
                ["Seed:AdminPassword"] = AdminPassword,
                ["Import:StoragePath"] = StoragePath,
            };
            foreach (var (key, value) in ExtraSettings)
            {
                settings[key] = value;
            }

            config.AddInMemoryCollection(settings);
        });
    }

    public async Task<HttpClient> CreateAuthenticatedClientAsync(string username = "operator")
    {
        var client = CreateClient();
        var password = username == "admin" ? AdminPassword : OperatorPassword;
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { username, password });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<LoginBody>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body!.AccessToken);
        return client;
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await Database.DisposeAsync();
        if (Directory.Exists(StoragePath))
        {
            Directory.Delete(StoragePath, recursive: true);
        }
    }

    private sealed record LoginBody(string AccessToken);
}
