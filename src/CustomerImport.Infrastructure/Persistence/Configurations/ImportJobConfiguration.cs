using CustomerImport.Domain.Imports;
using CustomerImport.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CustomerImport.Infrastructure.Persistence.Configurations;

internal sealed class ImportJobConfiguration : IEntityTypeConfiguration<ImportJob>
{
    public void Configure(EntityTypeBuilder<ImportJob> builder)
    {
        builder.ToTable("import_jobs", t =>
        {
            t.HasCheckConstraint("ck_import_jobs_counters", "processed_rows = success_rows + invalid_rows + duplicate_rows");
            t.HasCheckConstraint("ck_import_jobs_status", "status IN ('Pending', 'Processing', 'Completed', 'PartiallyCompleted', 'Failed')");
            t.HasCheckConstraint("ck_import_jobs_file_size", "file_size_bytes > 0");
            t.HasCheckConstraint("ck_import_jobs_total_rows", "total_rows >= 0");
        });

        builder.HasKey(j => j.Id);
        builder.Property(j => j.Id).ValueGeneratedNever();
        builder.Property(j => j.ReferenceNo).IsRequired();
        builder.HasIndex(j => j.ReferenceNo).IsUnique();
        builder.Property(j => j.OriginalFileName).IsRequired();
        builder.Property(j => j.StoredFileName).IsRequired();
        builder.Property(j => j.Delimiter).HasColumnType("char(1)").IsRequired();
        builder.Property(j => j.Status).HasConversion<string>().IsRequired();
        builder.Property(j => j.FailureReason).IsRequired(false);

        builder.HasOne<User>().WithMany().HasForeignKey(j => j.UploadedBy).OnDelete(DeleteBehavior.Restrict);

        // Worker claim (S1): only pending rows are indexed, so the index stays tiny as history grows.
        builder.HasIndex(j => j.CreatedDate).HasFilter("status = 'Pending'").HasDatabaseName("ix_import_jobs_pending");
        // History list (FR-006): rows per uploader, newest first, straight from the index.
        builder.HasIndex(j => new { j.UploadedBy, j.CreatedDate }).IsDescending(false, true).HasDatabaseName("ix_import_jobs_uploader");

        builder.ConfigureAuditColumns();
    }
}
