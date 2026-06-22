using Crawl.Domain.Messaging;

namespace Crawl.Infrastructure.Jobs;

public interface ICrawlJobExecutor
{
    Task ExecuteAsync(CrawlJobMessage message, CancellationToken cancellationToken = default);
}
