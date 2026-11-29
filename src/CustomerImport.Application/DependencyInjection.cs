using CustomerImport.Application.Options;
using CustomerImport.Application.Services;
using CustomerImport.Domain.Validation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CustomerImport.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<ImportOptions>().Bind(configuration.GetSection(ImportOptions.SectionName)).ValidateDataAnnotations().ValidateOnStart();
        services.AddSingleton<CustomerRowValidator>();
        services.AddScoped<AuthService>();
        services.AddScoped<ImportUploadService>();
        services.AddScoped<ImportProcessingService>();
        services.AddScoped<ImportQueryService>();
        services.AddScoped<ImportErrorReportService>();
        return services;
    }
}
