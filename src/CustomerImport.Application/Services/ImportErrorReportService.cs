using CustomerImport.Application.Contracts;
using CustomerImport.Domain.Exceptions;
using CustomerImport.Domain.Imports;
using CustomerImport.Domain.Interfaces;

namespace CustomerImport.Application.Services;

/// <summary>Error rows of a job: keyset-paged for the screen, streamed for the CSV report.</summary>
public sealed class ImportErrorReportService(IImportJobRepository jobs, IImportRowErrorRepository errors)
{
    public const int MaxLimit = 500;

    public async Task<ErrorPageResponse> ListAsync(Guid jobId, ErrorListQuery query, UserContext user, CancellationToken cancellationToken)
    {
        QueryValidation.Require(query.AfterRow >= 0, "'afterRow' 0 ya da daha büyük olmalı.");
        QueryValidation.Require(query.Limit is >= 1 and <= MaxLimit, $"'limit' 1 ile {MaxLimit} arasında olmalı.");
        var type = QueryValidation.ParseEnum<ImportErrorType>(query.ErrorType, "errorType");
        await EnsureVisibleAsync(jobId, user, cancellationToken);

        // One extra row tells whether another page exists without a COUNT over a million rows.
        var rows = await errors.ListPageAsync(jobId, query.AfterRow, query.Limit + 1, type, cancellationToken);
        var items = rows.Take(query.Limit).Select(ToItem).ToList();

        return new ErrorPageResponse(items, items.Count > 0 ? items[^1].RowNumber : null, rows.Count > query.Limit);
    }

    public async Task<ErrorReportExport> GetExportAsync(Guid jobId, UserContext user, CancellationToken cancellationToken)
    {
        var job = await EnsureVisibleAsync(jobId, user, cancellationToken);
        // A file of a running job would look complete while missing every row still to come.
        if (!job.Status.IsFinal())
        {
            throw new ImportNotFinishedException();
        }

        return new ErrorReportExport($"{job.ReferenceNo}-hatalar.csv", errors.StreamAsync(jobId, cancellationToken));
    }

    private async Task<ImportJob> EnsureVisibleAsync(Guid jobId, UserContext user, CancellationToken cancellationToken) =>
        await jobs.FindAsync(jobId, user.OwnerFilter, cancellationToken) ?? throw new NotFoundException("İşlem bulunamadı.");

    private static ImportRowErrorItem ToItem(ImportRowError error) =>
        new(error.RowNumber, error.ErrorType.ToString(), error.ErrorCodes, error.ErrorMessage, error.RawLine);
}
