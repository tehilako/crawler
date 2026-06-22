namespace Crawl.Infrastructure.Services;

public sealed record PageTreeNodeDto(
    Guid Id,
    string Url,
    double DomainLinkRatio,
    IReadOnlyList<PageTreeNodeDto> Children);
