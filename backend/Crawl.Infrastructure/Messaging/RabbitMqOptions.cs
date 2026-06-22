namespace Crawl.Infrastructure.Messaging;

public sealed class RabbitMqOptions
{
    public const string SectionName = "RabbitMQ";

    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 5672;
    public string Username { get; set; } = "guest";
    public string Password { get; set; } = "guest";

    public string JobQueueName { get; set; } = "crawler.jobs";
    public string DeadLetterExchangeName { get; set; } = "crawler.jobs.dlx";
    public string DeadLetterQueueName { get; set; } = "crawler.jobs.dlq";

    public int PrefetchCount { get; set; } = 1;
    public int MaxRetryAttempts { get; set; } = 3;
    public int StaleRunningJobTimeoutMinutes { get; set; } = 30;
}
