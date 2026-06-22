using Crawl.Api.Dtos;
using Crawl.Domain.Entities;

namespace Crawl.Api.Services;

public static class CrawlTreeBuilder
{
    public static IReadOnlyList<PageTreeNodeDto> Build(
        IReadOnlyList<Page> pages,
        IReadOnlyList<Edge> edges)
    {
        if (pages.Count == 0)
            return Array.Empty<PageTreeNodeDto>();

        var pagesById = pages.ToDictionary(p => p.Id);
        var childIds = edges.Select(e => e.ChildPageId).ToHashSet();

        var childrenByParent = new Dictionary<Guid, List<Guid>>();
        foreach (var edge in edges)
        {
            if (!childrenByParent.ContainsKey(edge.ParentPageId))
                childrenByParent[edge.ParentPageId] = new List<Guid>();

            childrenByParent[edge.ParentPageId].Add(edge.ChildPageId);
        }

        var roots = pages
            .Where(p => !childIds.Contains(p.Id))
            .OrderBy(p => p.Url)
            .ToList();

        if (roots.Count == 0)
            roots = pages.OrderBy(p => p.Url).ToList();

        return roots
            .Select(root => BuildNode(root, pagesById, childrenByParent, new HashSet<Guid>()))
            .ToList();
    }

    private static PageTreeNodeDto BuildNode(
        Page page,
        IReadOnlyDictionary<Guid, Page> pagesById,
        IReadOnlyDictionary<Guid, List<Guid>> childrenByParent,
        ISet<Guid> path)
    {
        if (!path.Add(page.Id))
        {
            return new PageTreeNodeDto(
                page.Id,
                page.Url,
                page.DomainLinkRatio,
                Array.Empty<PageTreeNodeDto>());
        }

        if (!childrenByParent.TryGetValue(page.Id, out var childIds))
        {
            path.Remove(page.Id);
            return new PageTreeNodeDto(
                page.Id,
                page.Url,
                page.DomainLinkRatio,
                Array.Empty<PageTreeNodeDto>());
        }

        var children = childIds
            .Where(pagesById.ContainsKey)
            .Select(id => BuildNode(pagesById[id], pagesById, childrenByParent, path))
            .OrderBy(n => n.Url)
            .ToList();

        path.Remove(page.Id);
        return new PageTreeNodeDto(page.Id, page.Url, page.DomainLinkRatio, children);
    }
}
