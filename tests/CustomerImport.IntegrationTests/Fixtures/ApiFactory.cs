using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CustomerImport.Application.Abstractions;
using CustomerImport.Infrastructure.Queue;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CustomerImport.IntegrationTests.Fixtures;

/// <summary>The real API host over a dedicated test database, one per test class.</summary>
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string OperatorPassword = "operator-test-password";
    public const string AdminPassword = "admin-test-password";
    public const string Operator2Password = "operator2-test-password";
    public const string InactivePassword = "inactive-test-password";
    public const string SigningKey = "integration-test-signing-key-0123456789abcdef";

    public TestDatabase Database { get; private set; } = null!;

    public string StoragePath { get; } = Path.Combine(Path.GetTempPath(), "ci-uploads-" + Guid.NewGuid().ToString("N"));

    protected virtual IDictionary<string, string?> ExtraSettings => new Dictionary<string, string?>();

    public virtual async Task InitializeAsync() => Database = await TestDatabase.CreateAsync();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            var settings = new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = Database.ConnectionString,
                ["Database:MigrateOnStartup"] = "false",
                ["Jwt:SigningKey"] = SigningKey,
                ["Seed:OperatorPassword"] = OperatorPassword,
                ["Seed:AdminPassword"] = AdminPassword,
                ["Seed:Operator2Password"] = Operator2Password,
                ["Seed:InactivePassword"] = InactivePassword,
                ["Storage:RootPath"] = StoragePath,
                ["Import:PollInterval"] = "01:00:00",
                ["Import:BatchSize"] = "1000",
            };
            foreach (var (key, value) in ExtraSettings)
            {
                settings[key] = value;
            }

            config.AddInMemoryCollection(settings);
        });
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<PostgresImportJobQueue>();
            services.AddSingleton<ImportCompletionAwaiter>(sp => new ImportCompletionAwaiter(sp.GetRequiredService<PostgresImportJobQueue>()));
            services.AddSingleton<IImportJobQueue>(sp => sp.GetRequiredService<ImportCompletionAwaiter>());
            ConfigureServices(services);
        });
    }

    protected virtual void ConfigureServices(IServiceCollection services)
    {
    }

    /// <summary>Uploads a CSV and waits until the worker has finished the job.</summary>
    public async Task<JsonElement> UploadAndWaitAsync(HttpClient client, string csv, string fileName = "musteriler.csv")
    {
        var response = await UploadAsync(client, csv, fileName);
        response.EnsureSuccessStatusCode();
        var accepted = await response.Content.ReadFromJsonAsync<JsonElement>();
        var id = accepted.GetProperty("id").GetGuid();
        await Services.GetRequiredService<ImportCompletionAwaiter>().WaitAsync(id).WaitAsync(TimeSpan.FromSeconds(60));
        return await client.GetFromJsonAsync<JsonElement>($"/api/v1/imports/{id}");
    }

    public static Task<HttpResponseMessage> UploadAsync(HttpClient client, string csv, string fileName = "musteriler.csv") =>
        UploadAsync(client, Encoding.UTF8.GetBytes(csv), fileName);

    public static Task<HttpResponseMessage> UploadAsync(HttpClient client, byte[] content, string fileName)
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        form.Add(file, "file", fileName);
        return client.PostAsync("/api/v1/imports", form);
    }

    public async Task<HttpClient> CreateAuthenticatedClientAsync(string username = "operator")
    {
        var client = CreateClient();
        var password = username switch
        {
            "admin" => AdminPassword,
            "operator2" => Operator2Password,
            _ => OperatorPassword,
        };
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
