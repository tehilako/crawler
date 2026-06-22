using Crawl.Domain.Enums;

namespace Crawl.Domain.Entities;

public class Job
{
    public Guid Id { get; set; }
    public required string InputUrl { get; set; }
    public int MaxDepth { get; set; }
    public JobStatus Status { get; set; } = JobStatus.Pending;
    public DateTime CreatedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string? FailureReason { get; set; }
    public int PagesProcessed { get; set; }
}
