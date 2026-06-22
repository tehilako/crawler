using Crawl.Domain.Entities;
using Crawl.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Crawl.Infrastructure.Crawling;

public sealed record PersistPageResult(Guid PageId, bool IsNew);

public interface ICrawlPersistenceService
{
    Task<IReadOnlyCollection<string>> GetExistingPageUrlsAsync(Guid jobId, CancellationToken cancellationToken = default);
    Task<int> GetPagesProcessedAsync(Guid jobId, CancellationToken cancellationToken = default);
    Task<PersistPageResult> PersistPageAsync(
        Guid jobId,
        string url,
        double domainLinkRatio,
        Guid? parentPageId,
        CancellationToken cancellationToken = default);
}

public sealed class CrawlPersistenceService : ICrawlPersistenceService
{
    private readonly CrawlDbContext _db;

    public CrawlPersistenceService(CrawlDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyCollection<string>> GetExistingPageUrlsAsync(
        Guid jobId,
        CancellationToken cancellationToken = default) =>
        await _db.Pages
            .Where(p => p.JobId == jobId)
            .Select(p => p.Url)
            .ToListAsync(cancellationToken);

    public async Task<int> GetPagesProcessedAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        var job = await _db.Jobs.AsNoTracking().FirstOrDefaultAsync(j => j.Id == jobId, cancellationToken);
        return job?.PagesProcessed ?? 0;
    }

    public async Task<PersistPageResult> PersistPageAsync(
        Guid jobId,
        string url,
        double domainLinkRatio,
        Guid? parentPageId,
        CancellationToken cancellationToken = default)
    {
        var existing = await _db.Pages
            .FirstOrDefaultAsync(p => p.JobId == jobId && p.Url == url, cancellationToken);

        if (existing is not null)
        {
            if (parentPageId.HasValue)
            {
                await TryAddEdgeAsync(jobId, parentPageId.Value, existing.Id, cancellationToken);
                await _db.SaveChangesAsync(cancellationToken);
            }

            return new PersistPageResult(existing.Id, IsNew: false);
        }

        var page = new Page
        {
            Id = Guid.NewGuid(),
            JobId = jobId,
            Url = url,
            DomainLinkRatio = domainLinkRatio
        };

        _db.Pages.Add(page);

        if (parentPageId.HasValue)
            await TryAddEdgeAsync(jobId, parentPageId.Value, page.Id, cancellationToken);

        var job = await _db.Jobs.FirstAsync(j => j.Id == jobId, cancellationToken);
        job.PagesProcessed++;

        await _db.SaveChangesAsync(cancellationToken);

        return new PersistPageResult(page.Id, IsNew: true);
    }

    private async Task TryAddEdgeAsync(
        Guid jobId,
        Guid parentPageId,
        Guid childPageId,
        CancellationToken cancellationToken)
    {
        var exists = await _db.Edges.AnyAsync(
            e => e.JobId == jobId && e.ParentPageId == parentPageId && e.ChildPageId == childPageId,
            cancellationToken);

        if (exists)
            return;

        _db.Edges.Add(new Edge
        {
            Id = Guid.NewGuid(),
            JobId = jobId,
            ParentPageId = parentPageId,
            ChildPageId = childPageId
        });
    }
}
