namespace Crawl.Domain.Entities;

public class Page
{
    public Guid Id { get; set; }
    public Guid JobId { get; set; }
    public required string Url { get; set; }
    public double DomainLinkRatio { get; set; }
}
