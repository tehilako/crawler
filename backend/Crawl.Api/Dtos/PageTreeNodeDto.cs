namespace Crawl.Api.Dtos;

public sealed record PageTreeNodeDto(
    Guid Id,
    string Url,
    double DomainLinkRatio,
    IReadOnlyList<PageTreeNodeDto> Children);
