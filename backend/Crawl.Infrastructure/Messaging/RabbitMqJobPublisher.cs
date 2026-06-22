using Crawl.Domain.Messaging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using System.Text;
using System.Text.Json;

namespace Crawl.Infrastructure.Messaging;

public interface IJobMessagePublisher
{
    void Publish(CrawlJobMessage message);
}

public sealed class RabbitMqJobPublisher : IJobMessagePublisher
{
    private readonly IConnection _connection;
    private readonly IRabbitMqTopology _topology;
    private readonly RabbitMqOptions _options;
    private readonly ILogger<RabbitMqJobPublisher> _logger;

    public RabbitMqJobPublisher(
        IConnection connection,
        IRabbitMqTopology topology,
        IOptions<RabbitMqOptions> options,
        ILogger<RabbitMqJobPublisher> logger)
    {
        _options = options.Value;
        _logger = logger;
        _connection = connection;
        _topology = topology;
    }

    public void Publish(CrawlJobMessage message)
    {
        using var logScope = _logger.BeginScope(new Dictionary<string, object>
        {
            ["jobId"] = message.JobId
        });
        using var channel = _connection.CreateModel();
        _topology.Declare(channel);

        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message));
        var properties = channel.CreateBasicProperties();
        properties.Persistent = true;
        properties.ContentType = "application/json";

        channel.BasicPublish(
            exchange: string.Empty,
            routingKey: _options.JobQueueName,
            mandatory: false,
            basicProperties: properties,
            body: body);

        _logger.LogInformation("Published crawl job message");
    }
}
