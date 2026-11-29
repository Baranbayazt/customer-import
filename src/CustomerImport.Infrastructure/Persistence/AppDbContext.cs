using CustomerImport.Domain.Customers;
using CustomerImport.Domain.Imports;
using CustomerImport.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;

namespace CustomerImport.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public const string ReferenceSequence = "import_reference_seq";

    public DbSet<User> Users => Set<User>();

    public DbSet<ImportJob> ImportJobs => Set<ImportJob>();

    public DbSet<Customer> Customers => Set<Customer>();

    public DbSet<ImportRowError> ImportRowErrors => Set<ImportRowError>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Every index is chosen by hand (data-model.md). The automatic FK index would add one on
        // customers.source_import_job_id, which only slows down the 1M-row insert.
        configurationBuilder.Conventions.Remove<ForeignKeyIndexConvention>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasSequence<long>(ReferenceSequence);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}

public static class AppDbContextOptions
{
    public static DbContextOptionsBuilder<AppDbContext> UseCustomerImportNpgsql(
        this DbContextOptionsBuilder<AppDbContext> builder, string connectionString)
    {
        ((DbContextOptionsBuilder)builder).UseCustomerImportNpgsql(connectionString);
        return builder;
    }

    public static DbContextOptionsBuilder UseCustomerImportNpgsql(this DbContextOptionsBuilder builder, string connectionString) =>
        builder.UseNpgsql(connectionString).UseSnakeCaseNamingConvention();
}
