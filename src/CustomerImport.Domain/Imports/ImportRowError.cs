using CustomerImport.Domain.Common;

namespace CustomerImport.Domain.Imports;

/// <summary>A row that was not imported, with every reason found for it.</summary>
public sealed class ImportRowError : BaseEntity
{
    private ImportRowError()
    {
    }

    public Guid ImportJobId { get; private set; }

    public int RowNumber { get; private set; }

    public ImportErrorType ErrorType { get; private set; }

    public string[] ErrorCodes { get; private set; } = [];

    public string ErrorMessage { get; private set; } = string.Empty;

    public string RawLine { get; private set; } = string.Empty;
}
