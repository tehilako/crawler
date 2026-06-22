using Crawl.Domain.Entities;
using Crawl.Domain.Enums;
using Crawl.Domain.Messaging;
using Crawl.Infrastructure.Crawling;
using Crawl.Infrastructure.Persistence;
using Crawl.Worker;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace Crawl.Tests.Worker;

public class BfsCrawlEngineTests
{
    private static (CrawlDbContext db, BfsCrawlEngine engine, Mock<IPageFetcher> fetcher) CreateEngine(int maxPages = 200)
    {
        var options = new DbContextOptionsBuilder<CrawlDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new CrawlDbContext(options);
        var fetcher = new Mock<IPageFetcher>();
        var persistence = new CrawlPersistenceService(db);
        var engine = new BfsCrawlEngine(
            db,
            fetcher.Object,
            persistence,
            Options.Create(new CrawlOptions { MaxPagesDefault = maxPages }),
            NullLogger<BfsCrawlEngine>.Instance);

        return (db, engine, fetcher);
    }

    [Fact]
    public async Task RunAsync_RespectsMaxPages()
    {
        var (db, engine, fetcher) = CreateEngine(maxPages: 2);
        var jobId = Guid.NewGuid();
        db.Jobs.Add(new Job
        {
            Id = jobId,
            InputUrl = "https://example.com",
            MaxDepth = 5,
            Status = JobStatus.Running,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        fetcher.Setup(f => f.FetchAsync("https://example.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PageFetchResult("https://example.com", new[]
            {
                "https://example.com/a",
                "https://example.com/b",
                "https://example.com/c"
            }));

        fetcher.Setup(f => f.FetchAsync(It.Is<string>(u => u != "https://example.com"), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string url, CancellationToken _) =>
                new PageFetchResult(url, Array.Empty<string>()));

        await engine.RunAsync(new CrawlJobMessage(jobId, "https://example.com", 5));

        Assert.Equal(2, await db.Pages.CountAsync(p => p.JobId == jobId));
        var job = await db.Jobs.SingleAsync(j => j.Id == jobId);
        Assert.Equal(2, job.PagesProcessed);
    }

    [Fact]
    public async Task RunAsync_RespectsMaxDepth()
    {
        var (db, engine, fetcher) = CreateEngine(maxPages: 10);
        var jobId = Guid.NewGuid();
        db.Jobs.Add(new Job
        {
            Id = jobId,
            InputUrl = "https://example.com",
            MaxDepth = 1,
            Status = JobStatus.Running,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        fetcher.Setup(f => f.FetchAsync("https://example.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PageFetchResult("https://example.com", new[]
            {
                "https://example.com/depth1"
            }));

        fetcher.Setup(f => f.FetchAsync("https://example.com/depth1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PageFetchResult("https://example.com/depth1", new[]
            {
                "https://example.com/depth2"
            }));

        await engine.RunAsync(new CrawlJobMessage(jobId, "https://example.com", 1));

        Assert.Equal(2, await db.Pages.CountAsync(p => p.JobId == jobId));
        Assert.DoesNotContain(
            await db.Pages.Where(p => p.JobId == jobId).Select(p => p.Url).ToListAsync(),
            url => url == "https://example.com/depth2");
    }

    [Fact]
    public async Task RunAsync_DeduplicatesLinks()
    {
        var (db, engine, fetcher) = CreateEngine(maxPages: 10);
        var jobId = Guid.NewGuid();
        db.Jobs.Add(new Job
        {
            Id = jobId,
            InputUrl = "https://example.com",
            MaxDepth = 1,
            Status = JobStatus.Running,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        fetcher.Setup(f => f.FetchAsync("https://example.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PageFetchResult("https://example.com", new[]
            {
                "https://example.com/a",
                "https://example.com/a"
            }));

        fetcher.Setup(f => f.FetchAsync("https://example.com/a", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PageFetchResult("https://example.com/a", Array.Empty<string>()));

        await engine.RunAsync(new CrawlJobMessage(jobId, "https://example.com", 1));

        Assert.Equal(2, await db.Pages.CountAsync(p => p.JobId == jobId));
        fetcher.Verify(
            f => f.FetchAsync("https://example.com/a", It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task RunAsync_CreatesEdgeBetweenParentAndChild()
    {
        var (db, engine, fetcher) = CreateEngine(maxPages: 10);
        var jobId = Guid.NewGuid();
        db.Jobs.Add(new Job
        {
            Id = jobId,
            InputUrl = "https://example.com",
            MaxDepth = 1,
            Status = JobStatus.Running,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        fetcher.Setup(f => f.FetchAsync("https://example.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PageFetchResult("https://example.com", new[] { "https://example.com/child" }));

        fetcher.Setup(f => f.FetchAsync("https://example.com/child", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PageFetchResult("https://example.com/child", Array.Empty<string>()));

        await engine.RunAsync(new CrawlJobMessage(jobId, "https://example.com", 1));

        Assert.Equal(1, await db.Edges.CountAsync(e => e.JobId == jobId));
    }

    [Fact]
    public async Task RunAsync_HandlesCyclicLinks()
    {
        var (db, engine, fetcher) = CreateEngine(maxPages: 10);
        var jobId = Guid.NewGuid();
        db.Jobs.Add(new Job
        {
            Id = jobId,
            InputUrl = "https://example.com/a",
            MaxDepth = 5,
            Status = JobStatus.Running,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        fetcher.Setup(f => f.FetchAsync("https://example.com/a", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PageFetchResult("https://example.com/a", new[] { "https://example.com/b" }));

        fetcher.Setup(f => f.FetchAsync("https://example.com/b", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PageFetchResult("https://example.com/b", new[] { "https://example.com/a" }));

        await engine.RunAsync(new CrawlJobMessage(jobId, "https://example.com/a", 5));

        Assert.Equal(2, await db.Pages.CountAsync(p => p.JobId == jobId));
        fetcher.Verify(f => f.FetchAsync("https://example.com/a", It.IsAny<CancellationToken>()), Times.Once);
        fetcher.Verify(f => f.FetchAsync("https://example.com/b", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RunAsync_MaxDepthLeaf_DoesNotCrawlDeeperLinks()
    {
        var (db, engine, fetcher) = CreateEngine(maxPages: 10);
        var jobId = Guid.NewGuid();
        db.Jobs.Add(new Job
        {
            Id = jobId,
            InputUrl = "https://example.com",
            MaxDepth = 2,
            Status = JobStatus.Running,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        fetcher.Setup(f => f.FetchAsync("https://example.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PageFetchResult("https://example.com", new[] { "https://example.com/d1" }));

        fetcher.Setup(f => f.FetchAsync("https://example.com/d1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PageFetchResult("https://example.com/d1", new[] { "https://example.com/d2" }));

        fetcher.Setup(f => f.FetchAsync("https://example.com/d2", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PageFetchResult("https://example.com/d2", new[] { "https://example.com/d3" }));

        await engine.RunAsync(new CrawlJobMessage(jobId, "https://example.com", 2));

        var urls = await db.Pages.Where(p => p.JobId == jobId).Select(p => p.Url).ToListAsync();
        Assert.Equal(3, urls.Count);
        Assert.Contains("https://example.com/d2", urls);
        Assert.DoesNotContain(urls, url => url == "https://example.com/d3");
        fetcher.Verify(f => f.FetchAsync("https://example.com/d3", It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RunAsync_StopsWhenMaxPagesReached_DoesNotFetchRemainingQueue()
    {
        var (db, engine, fetcher) = CreateEngine(maxPages: 2);
        var jobId = Guid.NewGuid();
        db.Jobs.Add(new Job
        {
            Id = jobId,
            InputUrl = "https://example.com",
            MaxDepth = 5,
            Status = JobStatus.Running,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        fetcher.Setup(f => f.FetchAsync("https://example.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PageFetchResult("https://example.com", new[]
            {
                "https://example.com/a",
                "https://example.com/b"
            }));

        fetcher.Setup(f => f.FetchAsync("https://example.com/a", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PageFetchResult("https://example.com/a", Array.Empty<string>()));

        fetcher.Setup(f => f.FetchAsync("https://example.com/b", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PageFetchResult("https://example.com/b", Array.Empty<string>()));

        await engine.RunAsync(new CrawlJobMessage(jobId, "https://example.com", 5));

        Assert.Equal(2, await db.Pages.CountAsync(p => p.JobId == jobId));
        fetcher.Verify(f => f.FetchAsync("https://example.com/b", It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RunAsync_SkipsBrokenUrl()
    {
        var (db, engine, fetcher) = CreateEngine(maxPages: 10);
        var jobId = Guid.NewGuid();
        db.Jobs.Add(new Job
        {
            Id = jobId,
            InputUrl = "https://example.com",
            MaxDepth = 1,
            Status = JobStatus.Running,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        fetcher.Setup(f => f.FetchAsync("https://example.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PageFetchResult("https://example.com", new[] { "https://example.com/broken" }));

        fetcher.Setup(f => f.FetchAsync("https://example.com/broken", It.IsAny<CancellationToken>()))
            .ReturnsAsync((PageFetchResult?)null);

        await engine.RunAsync(new CrawlJobMessage(jobId, "https://example.com", 1));

        var urls = await db.Pages.Where(p => p.JobId == jobId).Select(p => p.Url).ToListAsync();
        Assert.Contains("https://example.com", urls);
        Assert.DoesNotContain("https://example.com/broken", urls);
    }

    [Fact]
    public async Task RunAsync_SkipsFailingPageAndContinuesRemainingPages()
    {
        var (db, engine, fetcher) = CreateEngine(maxPages: 10);
        var jobId = Guid.NewGuid();
        db.Jobs.Add(new Job
        {
            Id = jobId,
            InputUrl = "https://example.com",
            MaxDepth = 1,
            Status = JobStatus.Running,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        fetcher.Setup(f => f.FetchAsync("https://example.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PageFetchResult("https://example.com", new[]
            {
                "https://example.com/failing",
                "https://example.com/healthy"
            }));

        fetcher.Setup(f => f.FetchAsync("https://example.com/failing", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Parsing failed"));

        fetcher.Setup(f => f.FetchAsync("https://example.com/healthy", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PageFetchResult("https://example.com/healthy", Array.Empty<string>()));

        await engine.RunAsync(new CrawlJobMessage(jobId, "https://example.com", 1));

        var urls = await db.Pages.Where(p => p.JobId == jobId).Select(p => p.Url).ToListAsync();
        Assert.Contains("https://example.com", urls);
        Assert.Contains("https://example.com/healthy", urls);
        Assert.DoesNotContain("https://example.com/failing", urls);
        Assert.Equal(2, await db.Pages.CountAsync(p => p.JobId == jobId));
    }
}
