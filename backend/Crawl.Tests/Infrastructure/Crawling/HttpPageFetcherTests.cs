using System.Net;
using Crawl.Infrastructure.Crawling;

namespace Crawl.Tests.Infrastructure.Crawling;

public class HttpPageFetcherTests
{
    [Fact]
    public async Task FetchAsync_RetriesServerErrors()
    {
        var handler = new SequenceHandler(
            () => new HttpResponseMessage(HttpStatusCode.InternalServerError),
            () => new HttpResponseMessage(HttpStatusCode.BadGateway),
            () => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("<html><body><a href=\"/next\">Next</a></body></html>")
            });
        handler.Responses[2].Content.Headers.ContentType =
            new System.Net.Http.Headers.MediaTypeHeaderValue("text/html");

        var fetcher = new HttpPageFetcher(new HttpClient(handler));

        var result = await fetcher.FetchAsync("https://example.com");

        Assert.NotNull(result);
        Assert.Equal(3, handler.RequestCount);
        Assert.Contains("https://example.com/next", result.NormalizedLinks);
    }

    [Fact]
    public async Task FetchAsync_StopsAfterThreeRetries()
    {
        var handler = new SequenceHandler(
            () => new HttpResponseMessage(HttpStatusCode.InternalServerError),
            () => new HttpResponseMessage(HttpStatusCode.InternalServerError),
            () => new HttpResponseMessage(HttpStatusCode.InternalServerError),
            () => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        var fetcher = new HttpPageFetcher(new HttpClient(handler));

        var result = await fetcher.FetchAsync("https://example.com");

        Assert.Null(result);
        Assert.Equal(4, handler.RequestCount);
    }

    [Fact]
    public async Task FetchAsync_InvalidUrlSkipsWithoutRequest()
    {
        var handler = new SequenceHandler(() => new HttpResponseMessage(HttpStatusCode.OK));
        var fetcher = new HttpPageFetcher(new HttpClient(handler));

        var result = await fetcher.FetchAsync("not-a-url");

        Assert.Null(result);
        Assert.Equal(0, handler.RequestCount);
    }

    private sealed class SequenceHandler : HttpMessageHandler
    {
        private readonly Queue<Func<HttpResponseMessage>> _responses;

        public SequenceHandler(params Func<HttpResponseMessage>[] responses)
        {
            Responses = responses.Select(response => response()).ToList();
            _responses = new Queue<Func<HttpResponseMessage>>(
                Responses.Select<HttpResponseMessage, Func<HttpResponseMessage>>(response => () => response));
        }

        public List<HttpResponseMessage> Responses { get; }
        public int RequestCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestCount++;
            return Task.FromResult(_responses.Dequeue());
        }
    }
}
