using Crawl.Domain.Services;

namespace Crawl.Tests.Domain.Services;

public class DomainLinkRatioCalculatorTests
{
    private const string RootHost = "example.com";

    [Fact]
    public void Calculate_MixedInternalAndExternal_ReturnsCorrectFraction()
    {
        var links = new[]
        {
            "https://example.com/a",
            "https://example.com/b",
            "https://example.com/c",
            "https://other.com/d",
            "https://other.com/e"
        };

        Assert.Equal(0.6, DomainLinkRatioCalculator.Calculate(RootHost, links));
    }

    [Fact]
    public void Calculate_AllInternal_ReturnsOne()
    {
        var links = new[]
        {
            "https://example.com/a",
            "https://example.com/b"
        };

        Assert.Equal(1.0, DomainLinkRatioCalculator.Calculate(RootHost, links));
    }

    [Fact]
    public void Calculate_AllExternal_ReturnsZero()
    {
        var links = new[]
        {
            "https://other.com/a",
            "https://other.com/b"
        };

        Assert.Equal(0.0, DomainLinkRatioCalculator.Calculate(RootHost, links));
    }

    [Fact]
    public void Calculate_NoOutgoingLinks_ReturnsZero()
    {
        Assert.Equal(0.0, DomainLinkRatioCalculator.Calculate(RootHost, Array.Empty<string>()));
    }
}
