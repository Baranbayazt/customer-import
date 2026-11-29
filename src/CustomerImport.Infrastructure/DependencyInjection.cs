using CustomerImport.Application.Abstractions;
using CustomerImport.Domain.Interfaces;
using CustomerImport.Infrastructure.Persistence;
using CustomerImport.Infrastructure.Persistence.Repositories;
using CustomerImport.Infrastructure.Persistence.Seeding;
using CustomerImport.Infrastructure.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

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

        services.AddDbContext<AppDbContext>((sp, options) =>
            options.UseCustomerImportNpgsql(ConnectionString(sp.GetRequiredService<IConfiguration>())));

        services.AddScoped<IUserRepository, UserRepository>();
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
