using CustomerImport.Application.Abstractions;
using CustomerImport.Application.Options;
using CustomerImport.Domain.Interfaces;
using CustomerImport.Infrastructure.Background;
using CustomerImport.Infrastructure.Bulk;
using CustomerImport.Infrastructure.Csv;
using CustomerImport.Infrastructure.Persistence;
using CustomerImport.Infrastructure.Persistence.Repositories;
using CustomerImport.Infrastructure.Persistence.Seeding;
using CustomerImport.Infrastructure.Queue;
using CustomerImport.Infrastructure.Security;
using CustomerImport.Infrastructure.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Npgsql;

namespace CustomerImport.Infrastructure;

public static class DependencyInjection
{
    public const string ReadinessTag = "ready";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<DatabaseOptions>().Bind(configuration.GetSection(DatabaseOptions.SectionName));
        services.AddOptions<SeedOptions>().Bind(configuration.GetSection(SeedOptions.SectionName)).ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<JwtOptions>().Bind(configuration.GetSection(JwtOptions.SectionName)).ValidateOnStart();
        services.AddSingleton<IValidateOptions<JwtOptions>, JwtOptionsValidator>();

        services.AddOptions<FileStorageOptions>().Bind(configuration.GetSection(FileStorageOptions.SectionName)).ValidateDataAnnotations();

        services.AddSingleton(sp => NpgsqlDataSource.Create(ConnectionString(sp.GetRequiredService<IConfiguration>())));
        services.AddDbContext<AppDbContext>((sp, options) =>
            options.UseCustomerImportNpgsql(ConnectionString(sp.GetRequiredService<IConfiguration>())));

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IImportJobRepository, ImportJobRepository>();
        services.AddScoped<IImportRowErrorRepository, ImportRowErrorRepository>();
        services.AddSingleton<IErrorReportWriter, CsvErrorReportWriter>();
        services.AddSingleton<IFileStorage, LocalFileStorage>();
        services.AddSingleton<ICsvHeaderInspector, CsvHeaderInspector>();
        services.AddSingleton<ICsvRowReader, CsvRowReader>();
        services.AddSingleton<ICustomerBulkWriter, NpgsqlCustomerBulkWriter>();
        services.TryAddSingleton<IImportJobQueue, PostgresImportJobQueue>();
        services.AddSingleton(sp => new ImportJobSignal(
            sp.GetRequiredService<TimeProvider>(), sp.GetRequiredService<IOptions<ImportOptions>>().Value.WorkerCount));
        services.AddSingleton<IImportJobSignal>(sp => sp.GetRequiredService<ImportJobSignal>());
        services.AddHostedService<ImportWorker>();
        services.AddScoped<UserSeeder>();
        services.AddScoped<DatabaseInitializer>();
        services.AddSingleton<IPasswordHasher, AspNetPasswordHasher>();
        services.AddSingleton<ITokenService, JwtTokenService>();

        services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database", tags: [ReadinessTag]);
        return services;
    }

    // Read lazily so values supplied by the test host are always honoured.
    internal static string ConnectionString(IConfiguration configuration) =>
        configuration.GetConnectionString("Default")
        ?? throw new InvalidOperationException("ConnectionStrings:Default is not configured.");
}
