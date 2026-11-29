using CustomerImport.Domain.Common;

namespace CustomerImport.Domain.Customers;

/// <summary>
/// Central customer record. Rows are inserted in bulk with SQL; national_id is the only unique key
/// and CreatedDate holds the CSV "Created Date" value.
/// </summary>
public sealed class Customer : BaseEntity
{
    private Customer()
    {
    }

    public long Id { get; private set; }

    public string ExternalCustomerId { get; private set; } = string.Empty;

    public string FirstName { get; private set; } = string.Empty;

    public string LastName { get; private set; } = string.Empty;

    public string NationalId { get; private set; } = string.Empty;

    public string Email { get; private set; } = string.Empty;

    public string Phone { get; private set; } = string.Empty;

    public DateOnly BirthDate { get; private set; }

    public Guid SourceImportJobId { get; private set; }

    public int SourceRowNumber { get; private set; }
}
