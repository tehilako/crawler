using Crawl.Domain.Entities;
using Crawl.Infrastructure.Services;

namespace Crawl.Tests.Infrastructure.Services;

public class CrawlTreeBuilderTests
{
    private static readonly Guid JobId = Guid.NewGuid();

    [Fact]
    public void Build_EmptyPages_ReturnsEmptyList()
    {
        var result = CrawlTreeBuilder.Build(Array.Empty<Page>(), Array.Empty<Edge>());
        Assert.Empty(result);
    }

    [Fact]
    public void Build_SingleRootWithChildren_ReturnsNestedTree()
    {
        var rootId = Guid.NewGuid();
        var childId = Guid.NewGuid();

        var pages = new[]
        {
            new Page { Id = rootId, JobId = JobId, Url = "https://example.com", DomainLinkRatio = 0.5 },
            new Page { Id = childId, JobId = JobId, Url = "https://example.com/about", DomainLinkRatio = 1.0 }
        };

        var edges = new[]
        {
            new Edge
            {
                Id = Guid.NewGuid(),
                JobId = JobId,
                ParentPageId = rootId,
                ChildPageId = childId
            }
        };

        var tree = CrawlTreeBuilder.Build(pages, edges);

        Assert.Single(tree);
        Assert.Equal(rootId, tree[0].Id);
        Assert.Single(tree[0].Children);
        Assert.Equal(childId, tree[0].Children[0].Id);
        Assert.Empty(tree[0].Children[0].Children);
    }

    [Fact]
    public void Build_MultipleRoots_ReturnsAllRoots()
    {
        var root1 = Guid.NewGuid();
        var root2 = Guid.NewGuid();

        var pages = new[]
        {
            new Page { Id = root1, JobId = JobId, Url = "https://a.com", DomainLinkRatio = 0 },
            new Page { Id = root2, JobId = JobId, Url = "https://b.com", DomainLinkRatio = 0 }
        };

        var tree = CrawlTreeBuilder.Build(pages, Array.Empty<Edge>());

        Assert.Equal(2, tree.Count);
    }

    [Fact]
    public void Build_RootlessCycle_ReturnsPagesInsteadOfEmptyTree()
    {
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var pages = new[]
        {
            new Page { Id = firstId, JobId = JobId, Url = "https://example.com/a", DomainLinkRatio = 0 },
            new Page { Id = secondId, JobId = JobId, Url = "https://example.com/b", DomainLinkRatio = 0 }
        };
        var edges = new[]
        {
            new Edge { Id = Guid.NewGuid(), JobId = JobId, ParentPageId = firstId, ChildPageId = secondId },
            new Edge { Id = Guid.NewGuid(), JobId = JobId, ParentPageId = secondId, ChildPageId = firstId }
        };

        var tree = CrawlTreeBuilder.Build(pages, edges);

        Assert.Equal(2, tree.Count);
        Assert.All(tree, node => Assert.NotEmpty(node.Children));
    }

    [Fact]
    public void Build_CycleBelowRoot_StopsRecursionAtRepeatedPage()
    {
        var rootId = Guid.NewGuid();
        var childId = Guid.NewGuid();
        var pages = new[]
        {
            new Page { Id = rootId, JobId = JobId, Url = "https://example.com", DomainLinkRatio = 0 },
            new Page { Id = childId, JobId = JobId, Url = "https://example.com/child", DomainLinkRatio = 0 }
        };
        var edges = new[]
        {
            new Edge { Id = Guid.NewGuid(), JobId = JobId, ParentPageId = rootId, ChildPageId = childId },
            new Edge { Id = Guid.NewGuid(), JobId = JobId, ParentPageId = childId, ChildPageId = rootId }
        };

        var tree = CrawlTreeBuilder.Build(pages, edges);

        Assert.NotEmpty(tree);
        Assert.Empty(tree[0].Children[0].Children[0].Children);
    }
}
