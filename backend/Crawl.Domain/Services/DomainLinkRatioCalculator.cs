namespace Crawl.Domain.Services;

public static class DomainLinkRatioCalculator
{
    public static double Calculate(string rootHost, IReadOnlyList<string> outgoingLinks)
    {
        if (outgoingLinks.Count == 0)
            return 0;

        var internalLinks = outgoingLinks.Count(l => UrlNormalizer.IsSameDomain(l, rootHost));
        return UrlNormalizer.ComputeDomainLinkRatio(internalLinks, outgoingLinks.Count);
    }
}
