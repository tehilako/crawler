using Crawl.Domain.Messaging;
using Crawl.Domain.Services;
using Crawl.Infrastructure.Crawling;
using Crawl.Infrastructure.Messaging;
using Crawl.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Crawl.Worker;

public interface IBfsCrawlEngine
{
    Task RunAsync(CrawlJobMessage message, CancellationToken cancellationToken = default);
}

internal sealed record BfsNode(string Url, Guid? ParentPageId, int Depth);

public sealed class BfsCrawlEngine : IBfsCrawlEngine
{
    private readonly CrawlDbContext _db;
    private readonly IPageFetcher _pageFetcher;
    private readonly ICrawlPersistenceService _persistence;
    private readonly CrawlOptions _options;
    private readonly ILogger<BfsCrawlEngine> _logger;

    public BfsCrawlEngine(
        CrawlDbContext db,
        IPageFetcher pageFetcher,
        ICrawlPersistenceService persistence,
        IOptions<CrawlOptions> options,
        ILogger<BfsCrawlEngine> logger)
    {
        _db = db;
        _pageFetcher = pageFetcher;
        _persistence = persistence;
        _options = options.Value;
        _logger = logger;
    }

    public async Task RunAsync(CrawlJobMessage message, CancellationToken cancellationToken = default)
    {
        using var logScope = _logger.BeginScope(new Dictionary<string, object>
        {
            ["jobId"] = message.JobId
        });

        var job = await _db.Jobs.FirstOrDefaultAsync(j => j.Id == message.JobId, cancellationToken)
            ?? throw new PoisonMessageException($"Job {message.JobId} was not found.");

        var seedUrl = message.Url;
        if (!UrlNormalizer.TryNormalize(seedUrl, null, out var normalizedSeed))
        {
            _logger.LogWarning("Skipping crawl job because seed URL is invalid: {Url}", seedUrl);
            return;
        }

        seedUrl = normalizedSeed;
        var seedHost = UrlNormalizer.GetHost(seedUrl);
        var maxDepth = message.MaxDepth;
        var maxPages = _options.MaxPagesDefault;

        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var existingUrl in await _persistence.GetExistingPageUrlsAsync(message.JobId, cancellationToken))
            visited.Add(existingUrl);

        var pagesProcessed = await _persistence.GetPagesProcessedAsync(message.JobId, cancellationToken);
        var queue = new Queue<BfsNode>();
        queue.Enqueue(new BfsNode(seedUrl, null, 0));

        if (!visited.Contains(seedUrl))
            visited.Add(seedUrl);

        while (queue.Count > 0 && pagesProcessed < maxPages)
        {
            var node = queue.Dequeue();

            PageFetchResult? fetchResult;
            try
            {
                fetchResult = await _pageFetcher.FetchAsync(node.Url, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Skipping page {Url} after fetch failure", node.Url);
                continue;
            }

            if (fetchResult is null)
            {
                _logger.LogWarning("Skipping page {Url} after permanent fetch failure", node.Url);
                continue;
            }

            var outgoingLinks = fetchResult?.NormalizedLinks ?? Array.Empty<string>();
            var domainLinkRatio = DomainLinkRatioCalculator.Calculate(seedHost, outgoingLinks);

            var persistResult = await _persistence.PersistPageAsync(
                message.JobId,
                node.Url,
                domainLinkRatio,
                node.ParentPageId,
                cancellationToken);

            if (persistResult.IsNew)
                pagesProcessed++;

            if (node.Depth < maxDepth)
            {
                foreach (var link in outgoingLinks)
                {
                    if (pagesProcessed + queue.Count >= maxPages)
                        break;

                    if (!visited.Add(link))
                        continue;

                    queue.Enqueue(new BfsNode(link, persistResult.PageId, node.Depth + 1));
                }
            }
        }
    }
}
