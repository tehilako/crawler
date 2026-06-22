namespace Crawl.Infrastructure.Services;

public sealed record JobDto(
    Guid Id,
    string InputUrl,
    int MaxDepth,
    string CurrentStatus,
    string? FailureReason,
    DateTime CreatedAt,
    DateTime? StartedAt,
    DateTime? CompletedAt,
    int PagesProcessed);

public sealed record JobHistoryDto(
    int Page,
    int PageSize,
    int TotalItems,
    IReadOnlyList<JobDto> Items);

public sealed record CreateJobRequest
{
    public string InputUrl { get; init; } = string.Empty;
    public int MaxDepth { get; init; } = 2;
}
