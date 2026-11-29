using CustomerImport.Application.Abstractions;
using CustomerImport.Application.Imports;
using CustomerImport.Application.Logging;
using CustomerImport.Application.Options;
using CustomerImport.Domain.Imports;
using CustomerImport.Domain.Validation;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CustomerImport.Application.Services;

/// <summary>
/// Runs one claimed job: read → validate → batch → write, then decide the final status.
/// At most one batch is in memory, and every batch commits together with its checkpoint,
/// so a restarted job continues exactly after the last committed row.
/// </summary>
public sealed class ImportProcessingService(
    IFileStorage storage,
    ICsvRowReader reader,
    CustomerRowValidator validator,
    ICustomerBulkWriter writer,
    IImportJobQueue queue,
    IOptions<ImportOptions> options,
    ILogger<ImportProcessingService> logger)
{
    private readonly int _batchSize = options.Value.BatchSize;
    private readonly long _maxBatchBytes = options.Value.MaxBatchBytes;

    public async Task ProcessAsync(ImportJob job, CancellationToken cancellationToken)
    {
        if (job.LastCommittedRow > 0)
        {
            ImportLog.Resumed(logger, job.ReferenceNo, job.LastCommittedRow);
        }
        else
        {
            ImportLog.Started(logger, job.ReferenceNo);
        }

        var totals = new Totals(job.ProcessedRows, job.SuccessRows, job.InvalidRows, job.DuplicateRows);
        try
        {
            // The size recorded at upload must still hold: a truncated or replaced file would otherwise
            // be imported as if it were the whole upload.
            if (storage.GetSize(job.StoredFileName) != job.FileSizeBytes)
            {
                await FinishAsync(job, totals, ImportOutcome.Decide(job.TotalRows, totals.Success), null, ImportFailureReasons.FileChanged);
                return;
            }

            await using var content = storage.OpenRead(job.StoredFileName);
            await ImportRowsAsync(job, content, totals, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Shutdown: the open batch rolled back; the job stays Processing and is resumed at next start.
            throw;
        }
        catch (MalformedFileException exception)
        {
            await FinishAsync(job, totals, ImportOutcome.Decide(job.TotalRows, totals.Success), null, ImportFailureReasons.MalformedFrom(exception.RowNumber));
            return;
        }
        catch (IOException) when (!cancellationToken.IsCancellationRequested)
        {
            ImportLog.FileUnreadable(logger, job.ReferenceNo);
            await FinishAsync(job, totals, ImportOutcome.Decide(job.TotalRows, totals.Success), null, ImportFailureReasons.FileUnreadable);
            return;
        }
        catch (Exception exception) when (TransientErrors.IsTransient(exception))
        {
            // A dropped connection or timeout says nothing about the file. Every committed batch has its
            // checkpoint, so the worker puts the job back in the queue instead of recording an outcome.
            throw;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            ImportLog.Failed(logger, exception, job.ReferenceNo);
            await FinishAsync(job, totals, ImportOutcome.Decide(job.TotalRows, totals.Success), null, ImportFailureReasons.Unexpected);
            return;
        }

        // The whole file was read, so the real record count replaces the upload-time estimate.
        var status = ImportOutcome.Decide(totals.Processed, totals.Success);
        await FinishAsync(job, totals, status, totals.Processed, status == ImportStatus.Failed ? ImportFailureReasons.NoRowsImported : null);
    }

    private async Task ImportRowsAsync(ImportJob job, Stream content, Totals totals, CancellationToken cancellationToken)
    {
        var valid = new List<ValidCustomerRow>(_batchSize);
        var invalid = new List<InvalidCustomerRow>();
        var lastRow = 0;
        long batchBytes = 0;

        try
        {
            await foreach (var row in reader.ReadAsync(content, job.Delimiter, cancellationToken))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (row.RowNumber <= job.LastCommittedRow)
                {
                    continue;
                }

                Classify(row, valid, invalid);
                lastRow = row.RowNumber;
                batchBytes += row.RawLine.Length * sizeof(char);

                if (valid.Count + invalid.Count >= _batchSize || batchBytes >= _maxBatchBytes)
                {
                    batchBytes = 0;
                    totals.Add(await writer.WriteBatchAsync(new ImportBatch(job.Id, valid, invalid, lastRow), cancellationToken));
                    valid = new List<ValidCustomerRow>(_batchSize);
                    invalid = [];
                }
            }
        }
        catch (MalformedFileException) when (valid.Count + invalid.Count > 0)
        {
            // Rows read before the unreadable point are still good: write them, then report the stop.
            totals.Add(await writer.WriteBatchAsync(new ImportBatch(job.Id, valid, invalid, lastRow), cancellationToken));
            throw;
        }

        if (valid.Count + invalid.Count > 0)
        {
            totals.Add(await writer.WriteBatchAsync(new ImportBatch(job.Id, valid, invalid, lastRow), cancellationToken));
        }
    }

    private void Classify(CsvRow row, List<ValidCustomerRow> valid, List<InvalidCustomerRow> invalid)
    {
        if (row.Fields is null)
        {
            invalid.Add(new InvalidCustomerRow(row.RowNumber, row.RawLine, [ImportErrorCodes.MalformedRow], ImportErrorCodes.Message(ImportErrorCodes.MalformedRow)));
            return;
        }

        var result = validator.Validate(row.Fields);
        if (result.Customer is { } customer)
        {
            valid.Add(new ValidCustomerRow(row.RowNumber, row.RawLine, customer));
        }
        else
        {
            invalid.Add(new InvalidCustomerRow(row.RowNumber, row.RawLine, result.ErrorCodes, ImportErrorCodes.ComposeMessage(result.ErrorCodes)));
        }
    }

    private async Task FinishAsync(ImportJob job, Totals totals, ImportStatus status, int? actualTotalRows, string? failureReason)
    {
        // Not cancellable: once the work is done, recording the outcome must not be skipped by shutdown.
        await queue.CompleteAsync(job.Id, status, actualTotalRows, failureReason, CancellationToken.None);
        ImportLog.Finished(logger, job.ReferenceNo, status.ToString(), totals.Success, totals.Invalid, totals.Duplicate);
    }

    private sealed class Totals(int processed, int success, int invalid, int duplicate)
    {
        public int Processed { get; private set; } = processed;

        public int Success { get; private set; } = success;

        public int Invalid { get; private set; } = invalid;

        public int Duplicate { get; private set; } = duplicate;

        public void Add(BatchResult result)
        {
            Processed += result.Processed;
            Success += result.Inserted;
            Invalid += result.Invalid;
            Duplicate += result.Duplicate;
        }
    }
}
