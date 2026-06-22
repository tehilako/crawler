namespace Crawl.Domain.Entities;

public class Edge
{
    public Guid Id { get; set; }
    public Guid JobId { get; set; }
    public Guid ParentPageId { get; set; }
    public Guid ChildPageId { get; set; }
}
