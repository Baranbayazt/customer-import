using CustomerImport.Application.Contracts;
using CustomerImport.Application.Mapping;
using CustomerImport.Domain.Exceptions;
using CustomerImport.Domain.Imports;
using CustomerImport.Domain.Interfaces;
using CustomerImport.Domain.Users;

namespace CustomerImport.Application.Services;

public sealed class ImportQueryService(IImportJobRepository jobs, IImportRowErrorRepository errors, IUserRepository users)
{
    public const int MaxPageSize = 100;

    /// <summary>Someone else's job looks exactly like a missing one, so its existence does not leak.</summary>
    public async Task<ImportJobResponse> GetAsync(Guid id, UserContext user, CancellationToken cancellationToken)
    {
        var job = await FindAsync(id, user, cancellationToken);
        var uploaders = await UploadersAsync([job], user, cancellationToken);
        return ImportJobMapper.ToResponse(job, uploaders.GetValueOrDefault(job.UploadedBy));
    }

    public async Task<PagedResponse<ImportJobResponse>> ListAsync(ImportListQuery query, UserContext user, CancellationToken cancellationToken)
    {
        QueryValidation.Require(query.Page >= 1, "'page' 1 ya da daha büyük olmalı.");
        QueryValidation.Require(query.PageSize is >= 1 and <= MaxPageSize, $"'pageSize' 1 ile {MaxPageSize} arasında olmalı.");
        QueryValidation.Require((long)(query.Page - 1) * query.PageSize <= int.MaxValue, "'page' çok büyük.");
        QueryValidation.Require(query.Sort is "createdAt" or "-createdAt", "'sort' createdAt ya da -createdAt olmalı.");
        QueryValidation.Require(query.From is null || query.To is null || query.From <= query.To, "'from' tarihi 'to' tarihinden sonra olamaz.");
        var status = QueryValidation.ParseEnum<ImportStatus>(query.Status, "status");

        var filter = new ImportJobFilter(user.OwnerFilter, status, query.From, query.To, query.Sort == "-createdAt", query.Page, query.PageSize);
        var result = await jobs.ListAsync(filter, cancellationToken);
        var uploaders = await UploadersAsync(result.Items, user, cancellationToken);

        return new PagedResponse<ImportJobResponse>(
            result.Items.Select(j => ImportJobMapper.ToResponse(j, uploaders.GetValueOrDefault(j.UploadedBy))).ToList(),
            query.Page,
            query.PageSize,
            result.TotalItems,
            (result.TotalItems + query.PageSize - 1) / query.PageSize);
    }

    public async Task<ImportSummaryResponse> GetSummaryAsync(Guid id, UserContext user, CancellationToken cancellationToken)
    {
        var job = await FindAsync(id, user, cancellationToken);
        if (!job.Status.IsFinal())
        {
            throw new ImportNotFinishedException();
        }

        var duration = job.StartedAt is { } started && job.CompletedAt is { } completed ? (completed - started).TotalSeconds : 0;
        var breakdown = await errors.CountByCodeAsync(job.Id, cancellationToken);

        return new ImportSummaryResponse(
            job.ReferenceNo,
            job.Status.ToString(),
            job.TotalRows,
            job.SuccessRows,
            job.InvalidRows,
            job.DuplicateRows,
            Math.Round(duration, 1),
            duration > 0 ? (int)(job.ProcessedRows / duration) : 0,
            breakdown.Select(b => new ErrorCodeCountItem(b.Code, b.Count)).ToList());
    }

    /// <summary>Only admins are told who uploaded a job; an operator only ever sees their own.</summary>
    private async Task<IReadOnlyDictionary<Guid, string>> UploadersAsync(IReadOnlyCollection<ImportJob> page, UserContext user, CancellationToken cancellationToken) =>
        user.Role == UserRole.Admin && page.Count > 0
            ? await users.GetUsernamesAsync(page.Select(j => j.UploadedBy).Distinct().ToList(), cancellationToken)
            : new Dictionary<Guid, string>();

    private async Task<ImportJob> FindAsync(Guid id, UserContext user, CancellationToken cancellationToken) =>
        await jobs.FindAsync(id, user.OwnerFilter, cancellationToken) ?? throw new NotFoundException("İşlem bulunamadı.");
}
