using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace Crawl.Infrastructure.Messaging;

public interface IRabbitMqTopology
{
    void Declare(IModel channel);
}

public sealed class RabbitMqTopology : IRabbitMqTopology
{
    private readonly RabbitMqOptions _options;

    public RabbitMqTopology(IOptions<RabbitMqOptions> options)
    {
        _options = options.Value;
    }

    public void Declare(IModel channel)
    {
        channel.ExchangeDeclare(
            exchange: _options.DeadLetterExchangeName,
            type: ExchangeType.Direct,
            durable: true,
            autoDelete: false);

        channel.QueueDeclare(
            queue: _options.DeadLetterQueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null);

        channel.QueueBind(
            queue: _options.DeadLetterQueueName,
            exchange: _options.DeadLetterExchangeName,
            routingKey: _options.JobQueueName);

        var jobQueueArgs = new Dictionary<string, object?>
        {
            ["x-dead-letter-exchange"] = _options.DeadLetterExchangeName,
            ["x-dead-letter-routing-key"] = _options.JobQueueName
        };

        channel.QueueDeclare(
            queue: _options.JobQueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: jobQueueArgs);
    }
}
