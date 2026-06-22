using Crawl.Infrastructure.Crawling;
using Crawl.Infrastructure.Jobs;
using Crawl.Infrastructure.Messaging;
using Crawl.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RabbitMQ.Client;

namespace Crawl.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? "Host=localhost;Port=5432;Database=crawler;Username=postgres;Password=postgres";

        services.AddDbContext<CrawlDbContext>(options =>
            options.UseNpgsql(connectionString));

        services.Configure<RabbitMqOptions>(configuration.GetSection(RabbitMqOptions.SectionName));

        services.AddSingleton<IConnection>(sp =>
        {
            var options = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<RabbitMqOptions>>().Value;
            var factory = new ConnectionFactory
            {
                HostName = options.Host,
                Port = options.Port,
                UserName = options.Username,
                Password = options.Password,
                DispatchConsumersAsync = true
            };
            return factory.CreateConnection();
        });

        services.AddSingleton<IRabbitMqTopology, RabbitMqTopology>();
        services.AddSingleton<IJobMessagePublisher, RabbitMqJobPublisher>();
        services.AddScoped<IJobMessagingService, JobMessagingService>();
        services.AddSingleton<CrawlJobMessageParser>();
        services.AddSingleton<RabbitMqRetryPolicy>();
        services.AddScoped<ICrawlPersistenceService, CrawlPersistenceService>();
        services.AddHttpClient<IPageFetcher, HttpPageFetcher>()
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
            {
                AllowAutoRedirect = true,
                MaxAutomaticRedirections = 10
            });

        return services;
    }
}