using CustomerImport.Domain.Common;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CustomerImport.Infrastructure.Persistence.Configurations;

internal static class BaseEntityConfiguration
{
    // No database defaults on purpose: the application always writes all three columns, and EF
    // would silently skip an explicit `false` for a bool that has a default value.
    public static void ConfigureAuditColumns<T>(this EntityTypeBuilder<T> builder)
        where T : BaseEntity
    {
        builder.Property(e => e.CreatedDate).IsRequired();
        builder.Property(e => e.ModifiedDate).IsRequired();
        builder.Property(e => e.IsActive).IsRequired();
    }
}
