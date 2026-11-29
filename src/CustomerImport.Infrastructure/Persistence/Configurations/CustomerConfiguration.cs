using CustomerImport.Domain.Customers;
using CustomerImport.Domain.Imports;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CustomerImport.Infrastructure.Persistence.Configurations;

internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("customers");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).UseIdentityAlwaysColumn();
        builder.Property(c => c.ExternalCustomerId).IsRequired();
        builder.Property(c => c.FirstName).IsRequired();
        builder.Property(c => c.LastName).IsRequired();
        builder.Property(c => c.NationalId).HasColumnType("char(11)").IsRequired();
        // The only uniqueness rule for customers, and the single source of truth for duplicates.
        builder.HasIndex(c => c.NationalId).IsUnique().HasDatabaseName("ux_customers_national_id");
        builder.Property(c => c.Email).IsRequired();
        builder.Property(c => c.Phone).IsRequired();
        builder.Property(c => c.BirthDate).IsRequired();
        builder.HasOne<ImportJob>().WithMany().HasForeignKey(c => c.SourceImportJobId).OnDelete(DeleteBehavior.Restrict);
        builder.ConfigureAuditColumns();
    }
}
