using CustomerImport.Api.Http;
using CustomerImport.Application;
using CustomerImport.Infrastructure;
using CustomerImport.Infrastructure.Persistence;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Net.Http.Headers;
using Serilog;
using Serilog.Formatting.Compact;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSerilog((services, logger) => logger
    .ReadFrom.Configuration(builder.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .WriteTo.Console(new RenderedCompactJsonFormatter()),
    // No global Log.Logger: each host (and each parallel test host) keeps its own pipeline.
    preserveStaticLogger: true);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddApplication(builder.Configuration);
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddJwtAuthentication();
builder.Services.AddApiProblemDetails();
builder.Services.AddControllers();
builder.Services.AddOpenApi(options => options.AddDocumentTransformer<BearerSecuritySchemeTransformer>());

var app = builder.Build();

// About a minute for the database to come up before the process gives up (and a supervisor restarts it).
await StartupRetry.RunAsync(
    async () =>
    {
        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<DatabaseInitializer>().InitializeAsync(CancellationToken.None);
    },
    attempts: 30,
    delay: TimeSpan.FromSeconds(2),
    TimeProvider.System,
    app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Startup"),
    CancellationToken.None);

app.UseExceptionHandler();
app.UseStatusCodePages();
// The middleware would otherwise write to the static Log.Logger, which preserveStaticLogger leaves silent.
app.UseSerilogRequestLogging(options => options.Logger = app.Services.GetRequiredService<Serilog.ILogger>());
// Swagger UI is middleware, not an endpoint; after UseAuthorization the fallback policy would apply to it.
app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "Customer Import API v1"));
// API responses carry tokens, file names and customer data: no browser or proxy may keep a copy.
app.Use((context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api"))
    {
        context.Response.OnStarting(() =>
        {
            if (!context.Response.Headers.ContainsKey(HeaderNames.CacheControl))
            {
                context.Response.Headers.CacheControl = "no-store";
            }

            return Task.CompletedTask;
        });
    }

    return next(context);
});
app.UseAuthentication();
app.UseAuthorization();

app.MapOpenApi().AllowAnonymous();
app.MapControllers();
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains(CustomerImport.Infrastructure.DependencyInjection.ReadinessTag) }).AllowAnonymous();

await app.RunAsync();

public partial class Program;
