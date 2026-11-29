using System.Globalization;
using CustomerImport.Application.Abstractions;
using CustomerImport.Application.Contracts;
using CustomerImport.Application.Logging;
using CustomerImport.Application.Mapping;
using CustomerImport.Application.Options;
using CustomerImport.Application.Uploads;
using CustomerImport.Domain.Exceptions;
using CustomerImport.Domain.Imports;
using CustomerImport.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CustomerImport.Application.Services;

/// <summary>
/// Accepts a file: streams it to disk while checking size and content, validates the header,
/// records a Pending job and wakes a worker. Processing never happens on the request thread.
/// </summary>
public sealed class ImportUploadService(
    IFileStorage storage,
    ICsvHeaderInspector headerInspector,
    IImportJobRepository jobs,
    IImportJobSignal signal,
    IOptions<ImportOptions> options,
    TimeProvider clock,
    ILogger<ImportUploadService> logger)
{
    private readonly ImportOptions _options = options.Value;

    public async Task<ImportAcceptedResponse> UploadAsync(ImportUpload upload, UserContext user, CancellationToken cancellationToken)
    {
        var fileName = CleanFileName(upload.FileName);
        if (!fileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
        {
            throw new ValidationFailedException(ErrorCodes.FileNotCsv, "Yalnız .csv uzantılı dosyalar kabul edilir.");
        }

        fileName = CapLength(fileName);

        var inspection = new UploadInspectionStream(upload.Content, _options.MaxFileSizeBytes);
        var tempName = await storage.SaveTempAsync(inspection, cancellationToken);
        var promoted = false;
        var storedName = string.Empty;
        try
        {
            var delimiter = await ValidateAsync(inspection, tempName, cancellationToken);

            var now = clock.GetUtcNow();
            var referenceNo = ImportReference.Create(now, await jobs.NextReferenceSequenceAsync(cancellationToken));
            storedName = $"{Guid.CreateVersion7(now):N}.csv";
            var job = ImportJob.Create(referenceNo, fileName, storedName, inspection.BytesRead, delimiter, inspection.DataRowCount, user.UserId, now);

            // The file is in place before the job row exists, so a worker can never claim a job without its file.
            await storage.PromoteAsync(tempName, storedName, cancellationToken);
            promoted = true;
            await jobs.AddAsync(job, cancellationToken);
            signal.Notify();

            ImportLog.Accepted(logger, job.ReferenceNo, job.Id, job.TotalRows);
            return ImportJobMapper.ToAccepted(job);
        }
        catch
        {
            await DeleteQuietlyAsync(promoted ? storedName : tempName);
            throw;
        }
    }

    // A failed cleanup must not replace the error the client needs to see.
    private async Task DeleteQuietlyAsync(string name)
    {
        try
        {
            await storage.DeleteAsync(name, CancellationToken.None);
        }
        catch (Exception exception)
        {
            ImportLog.CleanupFailed(logger, exception);
        }
    }

    public const int MaxFileNameLength = 255;

    // The name is only shown back to people: no path, and no invisible format characters such as a
    // right-to-left override that would make "x\u202Evsc.exe" display as something else.
    private static string CleanFileName(string name) =>
        string.Concat(Path.GetFileName(name.Replace('\\', '/')).Where(c => char.GetUnicodeCategory(c) != UnicodeCategory.Format));

    private static string CapLength(string name)
    {
        if (name.Length <= MaxFileNameLength)
        {
            return name;
        }

        var cut = MaxFileNameLength - 4;
        if (char.IsHighSurrogate(name[cut - 1]))
        {
            cut--;
        }

        return name[..cut] + name[^4..];
    }

    private async Task<char> ValidateAsync(UploadInspectionStream inspection, string tempName, CancellationToken cancellationToken)
    {
        if (!inspection.LooksLikeText)
        {
            throw new ValidationFailedException(ErrorCodes.FileNotCsv, "Dosya UTF-8 metin içeriğinde bir CSV değil.");
        }

        if (inspection.HasOverlongLine)
        {
            throw new ValidationFailedException(ErrorCodes.FileNotCsv, $"Dosyada {UploadInspectionStream.MaxLineBytes / 1024} KB'tan uzun bir satır var; müşteri CSV'si gibi görünmüyor.");
        }

        if (inspection.HasBareCarriageReturn)
        {
            throw new ValidationFailedException(ErrorCodes.FileNotCsv, "Satır sonları \\n ya da \\r\\n olmalı.");
        }

        if (inspection.BytesRead == 0)
        {
            throw new ValidationFailedException(ErrorCodes.FileEmpty, "Dosya boş.");
        }

        HeaderInspection header;
        await using (var content = storage.OpenRead(tempName))
        {
            header = await headerInspector.InspectAsync(content, cancellationToken);
        }

        if (header.HasOpenQuote)
        {
            throw new ValidationFailedException(ErrorCodes.HeaderInvalid, "Başlık satırında kapanmayan bir tırnak var.");
        }

        if (header.MissingColumns.Count > 0)
        {
            throw new ValidationFailedException(
                ErrorCodes.HeaderInvalid,
                "Zorunlu sütunlar eksik: " + string.Join(", ", header.MissingColumns),
                new Dictionary<string, object?> { ["missingColumns"] = header.MissingColumns.ToArray() });
        }

        if (inspection.DataRowCount == 0)
        {
            throw new ValidationFailedException(ErrorCodes.FileEmpty, "Dosyada başlık satırından başka satır yok.");
        }

        if (inspection.DataRowCount > _options.MaxRows)
        {
            throw new ValidationFailedException(ErrorCodes.TooManyRows, $"Dosya en fazla {_options.MaxRows:N0} veri satırı içerebilir.");
        }

        return header.Delimiter;
    }
}
