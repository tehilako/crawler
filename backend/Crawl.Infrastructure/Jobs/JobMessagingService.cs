using Crawl.Domain.Entities;
using Crawl.Domain.Enums;
using Crawl.Infrastructure.Messaging;
using Crawl.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Crawl.Infrastructure.Jobs;

public interface IJobMessagingService
{
    Task ResetStaleRunningJobsAsync(CancellationToken cancellationToken = default);
    Task<JobClaimResult> TryClaimJobAsync(Guid jobId, CancellationToken cancellationToken = default);
    Task<Job?> GetJobAsync(Guid jobId, CancellationToken cancellationToken = default);
    Task MarkJobFailedAsync(Guid jobId, string reason, CancellationToken cancellationToken = default);
    Task<bool> TryRecoverStaleRunningJobAsync(Guid jobId, CancellationToken cancellationToken = default);
    Task ResetJobForRetryAsync(Guid jobId, CancellationToken cancellationToken = default);
    Task MarkJobCompletedAsync(Guid jobId, CancellationToken cancellationToken = default);
}

public enum JobClaimResult
{
    Claimed,
    AlreadyTerminal,
    AlreadyRunning,
    NotFound
}

public sealed class JobMessagingService : IJobMessagingService
{
    private readonly CrawlDbContext _db;
    private readonly RabbitMqOptions _options;
    private readonly ILogger<JobMessagingService> _logger;

    public JobMessagingService(
        CrawlDbContext db,
        IOptions<RabbitMqOptions> options,
        ILogger<JobMessagingService> logger)
    {
        _db = db;
        _options = options.Value;
        _logger = logger;
    }

    public async Task ResetStaleRunningJobsAsync(CancellationToken cancellationToken = default)
    {
        var cutoff = DateTime.UtcNow.AddMinutes(-_options.StaleRunningJobTimeoutMinutes);

        var staleJobs = await _db.Jobs
            .Where(j => j.Status == JobStatus.Running && j.StartedAt != null && j.StartedAt < cutoff)
            .ToListAsync(cancellationToken);

        foreach (var job in staleJobs)
        {
            job.Status = JobStatus.Pending;
            job.StartedAt = null;
            _logger.LogWarning("Reset stale running job {jobId} back to Pending", job.Id);
        }

        if (staleJobs.Count > 0)
            await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<JobClaimResult> TryClaimJobAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var rowsAffected = await _db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             UPDATE "Jobs"
             SET "Status" = {(int)JobStatus.Running},
                 "StartedAt" = {now}
             WHERE "Id" = {jobId}
               AND "Status" = {(int)JobStatus.Pending}
             """,
            cancellationToken);

        if (rowsAffected > 0)
            return JobClaimResult.Claimed;

        var job = await GetJobAsync(jobId, cancellationToken);
        if (job is null)
            return JobClaimResult.NotFound;

        return job.Status switch
        {
            JobStatus.Completed or JobStatus.Failed or JobStatus.Canceled => JobClaimResult.AlreadyTerminal,
            JobStatus.Running => JobClaimResult.AlreadyRunning,
            JobStatus.Pending => JobClaimResult.NotFound,
            _ => JobClaimResult.NotFound
        };
    }

    public async Task<bool> TryRecoverStaleRunningJobAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        var cutoff = DateTime.UtcNow.AddMinutes(-_options.StaleRunningJobTimeoutMinutes);
        var rowsAffected = await _db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             UPDATE "Jobs"
             SET "Status" = {(int)JobStatus.Pending},
                 "StartedAt" = NULL
             WHERE "Id" = {jobId}
               AND "Status" = {(int)JobStatus.Running}
               AND "StartedAt" IS NOT NULL
               AND "StartedAt" < {cutoff}
             """,
            cancellationToken);

        return rowsAffected > 0;
    }

    public async Task ResetJobForRetryAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        var rowsAffected = await _db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             UPDATE "Jobs"
             SET "Status" = {(int)JobStatus.Pending},
                 "StartedAt" = NULL
             WHERE "Id" = {jobId}
               AND "Status" = {(int)JobStatus.Running}
             """,
            cancellationToken);

        if (rowsAffected > 0)
            _logger.LogWarning("Reset job {jobId} back to Pending for retry", jobId);
    }

    public Task<Job?> GetJobAsync(Guid jobId, CancellationToken cancellationToken = default) =>
        _db.Jobs.FirstOrDefaultAsync(j => j.Id == jobId, cancellationToken);

    public async Task MarkJobFailedAsync(Guid jobId, string reason, CancellationToken cancellationToken = default)
    {
        var job = await _db.Jobs.FirstOrDefaultAsync(j => j.Id == jobId, cancellationToken)
            ?? throw new InvalidOperationException($"Job {jobId} not found");

        job.Status = JobStatus.Failed;
        job.FailureReason = reason;
        job.CompletedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task MarkJobCompletedAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        var job = await _db.Jobs.FirstOrDefaultAsync(j => j.Id == jobId, cancellationToken)
            ?? throw new InvalidOperationException($"Job {jobId} not found");

        job.Status = JobStatus.Completed;
        job.CompletedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
    }
}
