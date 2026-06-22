using System.Text;
using System.Text.Json;
using Crawl.Domain.Messaging;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Crawl.Infrastructure.Messaging;

public sealed class CrawlJobMessageParser
{
    public CrawlJobMessage Parse(ReadOnlySpan<byte> body)
    {
        CrawlJobMessage? message;
        try
        {
            message = JsonSerializer.Deserialize<CrawlJobMessage>(body);
        }
        catch (JsonException ex)
        {
            throw new PoisonMessageException("Message body is not valid JSON.", ex);
        }

        if (message is null)
            throw new PoisonMessageException("Message body deserialized to null.");

        if (message.JobId == Guid.Empty)
            throw new PoisonMessageException("Message jobId is required.");

        if (string.IsNullOrWhiteSpace(message.Url))
            throw new PoisonMessageException("Message url is required.");

        if (!Uri.TryCreate(message.Url, UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("http" or "https"))
        {
            throw new PoisonMessageException("Message url must be a valid http or https URL.");
        }

        if (message.MaxDepth < 0)
            throw new PoisonMessageException("Message maxDepth must be zero or greater.");

        return message with { Url = message.Url.Trim() };
    }
}

public sealed class RabbitMqRetryPolicy
{
    private readonly RabbitMqOptions _options;

    public RabbitMqRetryPolicy(Microsoft.Extensions.Options.IOptions<RabbitMqOptions> options)
    {
        _options = options.Value;
    }

    public bool ShouldSendToDeadLetter(IReadOnlyBasicProperties? properties)
    {
        return GetRetryCount(properties) >= _options.MaxRetryAttempts;
    }

    public int GetRetryCount(IReadOnlyBasicProperties? properties)
    {
        if (properties?.Headers is null || !properties.Headers.TryGetValue("x-retry-count", out var retryCount))
            return 0;

        return retryCount switch
        {
            byte[] bytes when int.TryParse(Encoding.UTF8.GetString(bytes), out var parsed) => parsed,
            int value => value,
            long value => (int)value,
            _ => 0
        };
    }
}
