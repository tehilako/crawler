using Crawl.Infrastructure;
using Crawl.Infrastructure.Health;
using Crawl.Infrastructure.Jobs;
using Crawl.Worker;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(options =>
{
    options.IncludeScopes = true;
    options.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
    options.UseUtcTimestamp = true;
});

builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("postgres")
    .AddCheck<RabbitMqHealthCheck>("rabbitmq");
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.Configure<CrawlOptions>(builder.Configuration.GetSection(CrawlOptions.SectionName));
builder.Services.AddScoped<IBfsCrawlEngine, BfsCrawlEngine>();
builder.Services.AddScoped<ICrawlJobExecutor, BfsCrawlJobExecutor>();
builder.Services.AddHostedService<JobConsumerService>();

var app = builder.Build();

app.MapHealthChecks("/health");

app.Run();
