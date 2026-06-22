using AngleSharp;
using AngleSharp.Dom;
using Crawl.Domain.Services;

namespace Crawl.Infrastructure.Crawling;

public sealed record PageFetchResult(string Url, IReadOnlyList<string> NormalizedLinks);

public interface IPageFetcher
{
    Task<PageFetchResult?> FetchAsync(string url, CancellationToken cancellationToken = default);
}

public sealed class HttpPageFetcher : IPageFetcher
{
    private const int MaxTransientRetries = 3;

    private readonly HttpClient _httpClient;
    private readonly IBrowsingContext _browsingContext;

    public HttpPageFetcher(HttpClient httpClient)
    {
        _httpClient = httpClient;
        _httpClient.Timeout = TimeSpan.FromSeconds(30);
        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("CrawlerBot/1.0");
        _browsingContext = BrowsingContext.New(Configuration.Default);
    }

    public async Task<PageFetchResult?> FetchAsync(string url, CancellationToken cancellationToken = default)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            return null;

        for (var attempt = 0; attempt <= MaxTransientRetries; attempt++)
        {
            try
            {
                using var response = await _httpClient.GetAsync(uri, cancellationToken);

                if (IsTransient(response.StatusCode) && attempt < MaxTransientRetries)
                    continue;

                if (!response.IsSuccessStatusCode)
                    return null;

                var contentType = response.Content.Headers.ContentType?.MediaType ?? string.Empty;
                if (!contentType.Contains("html", StringComparison.OrdinalIgnoreCase))
                    return null;

                var html = await response.Content.ReadAsStringAsync(cancellationToken);
                var document = await _browsingContext.OpenAsync(req => req.Content(html).Address(url), cancellationToken);
                var baseUri = document.BaseUri ?? url;
                var links = ExtractLinks(document, baseUri);

                return new PageFetchResult(url, links);
            }
            catch (Exception ex) when (IsTimeout(ex, cancellationToken) && attempt < MaxTransientRetries)
            {
                continue;
            }
            catch when (!cancellationToken.IsCancellationRequested)
            {
                return null;
            }
        }

        return null;
    }

    private static bool IsTransient(System.Net.HttpStatusCode statusCode) => (int)statusCode >= 500;

    private static bool IsTimeout(Exception ex, CancellationToken cancellationToken) =>
        !cancellationToken.IsCancellationRequested &&
        (ex is TimeoutException or TaskCanceledException ||
         ex.InnerException is not null && IsTimeout(ex.InnerException, cancellationToken));

    private static List<string> ExtractLinks(IDocument document, string baseUri)
    {
        var links = new List<string>();
        var baseUriObj = new Uri(baseUri);

        foreach (var anchor in document.QuerySelectorAll("a[href]"))
        {
            var href = anchor.GetAttribute("href");
            if (UrlNormalizer.TryNormalize(href ?? string.Empty, baseUriObj, out var normalized))
                links.Add(normalized);
        }

        return links;
    }
}
