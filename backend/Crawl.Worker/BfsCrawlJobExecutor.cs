using Crawl.Domain.Messaging;
using Crawl.Infrastructure.Jobs;

namespace Crawl.Worker;

public sealed class BfsCrawlJobExecutor : ICrawlJobExecutor
{
    private readonly IBfsCrawlEngine _engine;

    public BfsCrawlJobExecutor(IBfsCrawlEngine engine)
    {
        _engine = engine;
    }

    public Task ExecuteAsync(CrawlJobMessage message, CancellationToken cancellationToken = default) =>
        _engine.RunAsync(message, cancellationToken);
}
