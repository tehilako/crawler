using Crawl.Domain.Entities;
using Crawl.Domain.Enums;
using Crawl.Domain.Messaging;
using Crawl.Domain.Services;
using Crawl.Infrastructure.Messaging;
using Crawl.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Crawl.Infrastructure.Services;

public interface IJobReadService
{
    Task<JobDto?> GetByIdAsync(Guid jobId, CancellationToken cancellationToken = default);
    Task<JobHistoryDto> GetHistoryAsync(int page, int pageSize, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PageTreeNodeDto>> GetTreeAsync(Guid jobId, CancellationToken cancellationToken = default);
    Task<bool> ExistsAsync(Guid jobId, CancellationToken cancellationToken = default);
}

public interface IJobWriteService
{
    Task<JobDto> CreateAsync(CreateJobRequest request, CancellationToken cancellationToken = default);
}

public sealed class JobService : IJobReadService, IJobWriteService
{
    private readonly CrawlDbContext _db;
    private readonly IJobMessagePublisher _publisher;

    public JobService(CrawlDbContext db, IJobMessagePublisher publisher)
    {
        _db = db;
        _publisher = publisher;
    }

    public Task<bool> ExistsAsync(Guid jobId, CancellationToken cancellationToken = default) =>
        _db.Jobs.AnyAsync(j => j.Id == jobId, cancellationToken);

    public async Task<JobDto?> GetByIdAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        var job = await _db.Jobs.AsNoTracking().FirstOrDefaultAsync(j => j.Id == jobId, cancellationToken);
        return job is null ? null : ToDto(job);
    }

    public async Task<JobHistoryDto> GetHistoryAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var totalItems = await _db.Jobs.AsNoTracking().CountAsync(cancellationToken);
        var jobs = await _db.Jobs
            .AsNoTracking()
            .OrderByDescending(j => j.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new JobHistoryDto(page, pageSize, totalItems, jobs.Select(ToDto).ToList());
    }

    public async Task<IReadOnlyList<PageTreeNodeDto>> GetTreeAsync(
        Guid jobId,
        CancellationToken cancellationToken = default)
    {
        var pages = await _db.Pages
            .AsNoTracking()
            .Where(p => p.JobId == jobId)
            .ToListAsync(cancellationToken);

        var edges = await _db.Edges
            .AsNoTracking()
            .Where(e => e.JobId == jobId)
            .ToListAsync(cancellationToken);

        return CrawlTreeBuilder.Build(pages, edges);
    }

    public async Task<JobDto> CreateAsync(CreateJobRequest request, CancellationToken cancellationToken = default)
    {
        if (!UrlNormalizer.TryNormalize(request.InputUrl.Trim(), null, out var normalizedUrl))
            throw new ArgumentException("InputUrl must be a valid http or https URL.");

        var job = new Job
        {
            Id = Guid.NewGuid(),
            InputUrl = normalizedUrl,
            MaxDepth = request.MaxDepth,
            Status = JobStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

        _db.Jobs.Add(job);
        await _db.SaveChangesAsync(cancellationToken);

        try
        {
            _publisher.Publish(new CrawlJobMessage(job.Id, job.InputUrl, job.MaxDepth));
        }
        catch (Exception ex)
        {
            job.Status = JobStatus.Failed;
            job.FailureReason = "Failed to enqueue crawl job.";
            job.CompletedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            throw new InvalidOperationException("Failed to enqueue crawl job.", ex);
        }

        return ToDto(job);
    }

    private static JobDto ToDto(Job job) =>
        new(
            job.Id,
            job.InputUrl,
            job.MaxDepth,
            job.Status.ToString(),
            job.FailureReason,
            job.CreatedAt,
            job.StartedAt,
            job.CompletedAt,
            job.PagesProcessed);
}
