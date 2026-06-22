using Crawl.Domain.Services;

namespace Crawl.Tests.Domain.Services;

public class UrlNormalizerTests
{
    [Theory]
    [InlineData("https://Example.com/path#frag", "https://example.com/path")]
    [InlineData("http://EXAMPLE.COM/", "http://example.com/")]
    public void TryNormalize_StripsFragmentAndLowercasesHost(string input, string expected)
    {
        var result = UrlNormalizer.TryNormalize(input, null, out var normalized);
        Assert.True(result);
        Assert.Equal(expected, normalized);
    }

    [Theory]
    [InlineData("/about", "https://example.com/page", "https://example.com/about")]
    public void TryNormalize_ResolvesRelativeUrl(string href, string baseUrl, string expected)
    {
        var baseUri = new Uri(baseUrl);
        var result = UrlNormalizer.TryNormalize(href, baseUri, out var normalized);
        Assert.True(result);
        Assert.Equal(expected, normalized);
    }

    [Fact]
    public void TryNormalize_RejectsNonHttpSchemes()
    {
        Assert.False(UrlNormalizer.TryNormalize("mailto:test@example.com", null, out _));
        Assert.False(UrlNormalizer.TryNormalize("tel:+1234567890", null, out _));
        Assert.False(UrlNormalizer.TryNormalize("javascript:void(0)", null, out _));
    }

    [Theory]
    [InlineData("https://example.com/page", "example.com", true)]
    [InlineData("https://other.com/page", "example.com", false)]
    public void IsSameDomain_ComparesHosts(string url, string seedHost, bool expected)
    {
        Assert.Equal(expected, UrlNormalizer.IsSameDomain(url, seedHost));
    }

    [Theory]
    [InlineData(3, 10, 0.3)]
    [InlineData(0, 0, 0)]
    [InlineData(5, 5, 1.0)]
    public void ComputeDomainLinkRatio_ReturnsExpectedRatio(int sameDomain, int total, double expected)
    {
        Assert.Equal(expected, UrlNormalizer.ComputeDomainLinkRatio(sameDomain, total));
    }
}
