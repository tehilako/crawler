using Crawl.Domain.Enums;
using Crawl.Domain.Messaging;
using Crawl.Infrastructure.Jobs;
using Crawl.Infrastructure.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Crawl.Worker;

public sealed class JobConsumerService : BackgroundService
{
    private readonly IConnection _connection;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IRabbitMqTopology _topology;
    private readonly CrawlJobMessageParser _parser;
    private readonly RabbitMqRetryPolicy _retryPolicy;
    private readonly RabbitMqOptions _options;
    private readonly ILogger<JobConsumerService> _logger;
    private IModel? _channel;

    public JobConsumerService(
        IConnection connection,
        IServiceScopeFactory scopeFactory,
        IRabbitMqTopology topology,
        CrawlJobMessageParser parser,
        RabbitMqRetryPolicy retryPolicy,
        IOptions<RabbitMqOptions> options,
        ILogger<JobConsumerService> logger)
    {
        _connection = connection;
        _scopeFactory = scopeFactory;
        _topology = topology;
        _parser = parser;
        _retryPolicy = retryPolicy;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var jobMessaging = scope.ServiceProvider.GetRequiredService<IJobMessagingService>();
        await jobMessaging.ResetStaleRunningJobsAsync(stoppingToken);

        _channel = _connection.CreateModel();
        _topology.Declare(_channel);
        _channel.BasicQos(prefetchSize: 0, prefetchCount: (ushort)_options.PrefetchCount, global: false);

        var consumer = new AsyncEventingBasicConsumer(_channel);
        consumer.Received += async (_, args) =>
        {
            if (stoppingToken.IsCancellationRequested)
                return;

            await HandleDeliveryAsync(args, stoppingToken);
        };

        _channel.BasicConsume(
            queue: _options.JobQueueName,
            autoAck: false,
            consumer: consumer);

        _logger.LogInformation("Listening on queue {QueueName} ({jobId})", _options.JobQueueName, "none");

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Expected on shutdown.
        }
    }

    public override void Dispose()
    {
        _channel?.Dispose();
        base.Dispose();
    }

    private async Task HandleDeliveryAsync(BasicDeliverEventArgs args, CancellationToken cancellationToken)
    {
        if (_channel is null)
            return;

        CrawlJobMessage? message = null;
        IDisposable? logScope = null;
        try
        {
            message = _parser.Parse(args.Body.Span);
            logScope = _logger.BeginScope(new Dictionary<string, object>
            {
                ["jobId"] = message.JobId
            });

            await ProcessJobMessageAsync(message, cancellationToken);
            _channel.BasicAck(args.DeliveryTag, multiple: false);
        }
        catch (PoisonMessageException ex)
        {
            _logger.LogError(ex, "Poison message received on {QueueName}", _options.JobQueueName);
            _channel.BasicReject(args.DeliveryTag, requeue: false);
        }
        catch (TransientMessageException ex)
        {
            _logger.LogWarning(ex, "Transient failure while processing job message");

            if (_retryPolicy.ShouldSendToDeadLetter(args.BasicProperties))
            {
                if (message is not null)
                    await MarkJobFailedAfterRetryBudgetAsync(message.JobId, cancellationToken);

                _logger.LogError("Retry budget exceeded; sending message to DLQ");
                _channel.BasicReject(args.DeliveryTag, requeue: false);
            }
            else
            {
                RepublishForRetry(args);
                _channel.BasicAck(args.DeliveryTag, multiple: false);
            }
        }
        catch (Exception ex) when (IsTransient(ex))
        {
            _logger.LogWarning(ex, "Transient infrastructure failure while processing job message");

            if (_retryPolicy.ShouldSendToDeadLetter(args.BasicProperties))
            {
                if (message is not null)
                    await MarkJobFailedAfterRetryBudgetAsync(message.JobId, cancellationToken);

                _logger.LogError("Retry budget exceeded; sending message to DLQ");
                _channel.BasicReject(args.DeliveryTag, requeue: false);
            }
            else
            {
                RepublishForRetry(args);
                _channel.BasicAck(args.DeliveryTag, multiple: false);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected non-transient failure; sending message to DLQ");
            _channel.BasicReject(args.DeliveryTag, requeue: false);
        }
        finally
        {
            logScope?.Dispose();
        }
    }

    private async Task MarkJobFailedAfterRetryBudgetAsync(Guid jobId, CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var jobMessaging = scope.ServiceProvider.GetRequiredService<IJobMessagingService>();
        await jobMessaging.MarkJobFailedAsync(jobId, "Retry budget exceeded.", cancellationToken);
    }

    private void RepublishForRetry(BasicDeliverEventArgs args)
    {
        if (_channel is null)
            return;

        var retryCount = _retryPolicy.GetRetryCount(args.BasicProperties) + 1;
        var properties = _channel.CreateBasicProperties();
        properties.Persistent = true;
        properties.ContentType = args.BasicProperties?.ContentType ?? "application/json";
        properties.Headers = new Dictionary<string, object>
        {
            ["x-retry-count"] = retryCount
        };

        _channel.BasicPublish(
            exchange: string.Empty,
            routingKey: _options.JobQueueName,
            mandatory: false,
            basicProperties: properties,
            body: args.Body);

        _logger.LogWarning("Republished crawl job message for retry {RetryCount}", retryCount);
    }

    private async Task ProcessJobMessageAsync(CrawlJobMessage message, CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var jobMessaging = scope.ServiceProvider.GetRequiredService<IJobMessagingService>();
        var executor = scope.ServiceProvider.GetRequiredService<ICrawlJobExecutor>();

        var claimResult = await jobMessaging.TryClaimJobAsync(message.JobId, cancellationToken);

        switch (claimResult)
        {
            case JobClaimResult.AlreadyTerminal:
                _logger.LogInformation(
                    "Ignoring duplicate crawl job message ({Result})",
                    claimResult);
                return;

            case JobClaimResult.AlreadyRunning:
                if (await jobMessaging.TryRecoverStaleRunningJobAsync(message.JobId, cancellationToken))
                {
                    claimResult = await jobMessaging.TryClaimJobAsync(message.JobId, cancellationToken);
                    if (claimResult == JobClaimResult.Claimed)
                        break;
                }

                _logger.LogInformation(
                    "Ignoring duplicate crawl job message ({Result})",
                    claimResult);
                return;

            case JobClaimResult.NotFound:
                throw new PoisonMessageException($"Job {message.JobId} was not found.");

            case JobClaimResult.Claimed:
                break;

            default:
                throw new InvalidOperationException($"Unsupported claim result {claimResult}.");
        }

        try
        {
            await executor.ExecuteAsync(message, cancellationToken);

            var job = await jobMessaging.GetJobAsync(message.JobId, cancellationToken);
            if (job is not null &&
                job.Status is JobStatus.Completed or JobStatus.Failed or JobStatus.Canceled)
            {
                return;
            }

            await jobMessaging.MarkJobCompletedAsync(message.JobId, cancellationToken);
        }
        catch (PoisonMessageException)
        {
            throw;
        }
        catch (Exception ex) when (IsTransient(ex))
        {
            await jobMessaging.ResetJobForRetryAsync(message.JobId, cancellationToken);
            throw new TransientMessageException("Transient failure during crawl execution.", ex);
        }
        catch (Exception ex)
        {
            await jobMessaging.MarkJobFailedAsync(message.JobId, ex.Message, cancellationToken);
        }
    }

    private static bool IsTransient(Exception ex) =>
        ex is TimeoutException or OperationCanceledException ||
        ex.InnerException is not null && IsTransient(ex.InnerException);
}
