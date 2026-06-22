namespace Crawl.Worker;

public sealed class CrawlOptions
{
    public const string SectionName = "Crawl";

    public int MaxPagesDefault { get; set; } = 200;
}
