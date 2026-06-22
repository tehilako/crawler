namespace Crawl.Domain.Messaging;

public sealed record CrawlJobMessage(Guid JobId, string Url, int MaxDepth);
