using CustomerImport.Domain.Imports;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CustomerImport.Infrastructure.Persistence.Configurations;

internal sealed class ImportRowErrorConfiguration : IEntityTypeConfiguration<ImportRowError>
{
    public void Configure(EntityTypeBuilder<ImportRowError> builder)
    {
        builder.ToTable("import_row_errors", t =>
            t.HasCheckConstraint("ck_import_row_errors_type", "error_type IN ('Validation', 'Duplicate')"));

        // The composite key also serves keyset paging of the error list (K-16) without another index.
        builder.HasKey(e => new { e.ImportJobId, e.RowNumber });
        builder.Property(e => e.ErrorType).HasConversion<string>().IsRequired();
        builder.Property(e => e.ErrorCodes).IsRequired();
        builder.Property(e => e.ErrorMessage).IsRequired();
        builder.Property(e => e.RawLine).IsRequired();
        builder.HasOne<ImportJob>().WithMany().HasForeignKey(e => e.ImportJobId).OnDelete(DeleteBehavior.Restrict);
        builder.ConfigureAuditColumns();
    }
}
