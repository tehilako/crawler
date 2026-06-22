namespace Crawl.Domain.Services;

public static class UrlNormalizer
{
    public static bool TryNormalize(string rawUrl, Uri? baseUri, out string normalized)
    {
        normalized = string.Empty;

        if (string.IsNullOrWhiteSpace(rawUrl))
            return false;

        rawUrl = rawUrl.Trim();

        if (!Uri.TryCreate(rawUrl, UriKind.Absolute, out var absoluteUri))
        {
            if (baseUri is null || !Uri.TryCreate(baseUri, rawUrl, out absoluteUri))
                return false;
        }

        if (absoluteUri.Scheme is not ("http" or "https"))
            return false;

        var builder = new UriBuilder(absoluteUri)
        {
            Host = absoluteUri.Host.ToLowerInvariant(),
            Fragment = string.Empty
        };

        normalized = builder.Uri.GetLeftPart(UriPartial.Path);
        if (absoluteUri.Query.Length > 0)
            normalized += absoluteUri.Query;

        return true;
    }

    public static string GetHost(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return string.Empty;

        return uri.Host.ToLowerInvariant();
    }

    public static bool IsSameDomain(string url, string seedHost)
    {
        var host = GetHost(url);
        return !string.IsNullOrEmpty(host) &&
               host.Equals(seedHost, StringComparison.OrdinalIgnoreCase);
    }

    public static double ComputeDomainLinkRatio(int sameDomainLinks, int totalLinks)
    {
        if (totalLinks <= 0)
            return 0;

        return (double)sameDomainLinks / totalLinks;
    }
}
