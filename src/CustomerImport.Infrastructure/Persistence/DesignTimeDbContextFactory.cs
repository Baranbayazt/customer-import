using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CustomerImport.Infrastructure.Persistence;

/// <summary>Used only by `dotnet ef`; keeps migrations independent of the API startup.</summary>
[ExcludeFromCodeCoverage]
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseCustomerImportNpgsql("Host=localhost;Database=customer_import;Username=postgres;Password=postgres")
            .Options);
}
