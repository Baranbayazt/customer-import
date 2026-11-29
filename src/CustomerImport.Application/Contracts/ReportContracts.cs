using CustomerImport.Domain.Imports;

namespace CustomerImport.Application.Contracts;

public sealed record ImportListQuery(
    int Page = 1,
    int PageSize = 20,
    string? Status = null,
    DateTimeOffset? From = null,
    DateTimeOffset? To = null,
    string Sort = "-createdAt");

public sealed record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalItems, int TotalPages);

public sealed record ErrorListQuery(int AfterRow = 0, int Limit = 100, string? ErrorType = null);

public sealed record ImportRowErrorItem(int RowNumber, string ErrorType, IReadOnlyList<string> ErrorCodes, string ErrorMessage, string RawLine);

public sealed record ErrorPageResponse(IReadOnlyList<ImportRowErrorItem> Items, int? NextAfterRow, bool HasMore);

public sealed record ErrorCodeCountItem(string Code, int Count);

public sealed record ImportSummaryResponse(
    string ReferenceNo,
    string Status,
    int TotalRows,
    int SuccessRows,
    int InvalidRows,
    int DuplicateRows,
    double DurationSeconds,
    int RowsPerSecond,
    IReadOnlyList<ErrorCodeCountItem> ErrorBreakdown);

public sealed record ErrorReportExport(string FileName, IAsyncEnumerable<ImportRowError> Rows);
