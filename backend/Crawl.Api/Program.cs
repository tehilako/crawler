using Crawl.Infrastructure;
using Crawl.Infrastructure.Health;
using Crawl.Infrastructure.Persistence;
using Crawl.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(options =>
{
    options.IncludeScopes = true;
    options.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
    options.UseUtcTimestamp = true;
});

builder.Services.AddControllers();
builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("postgres")
    .AddCheck<RabbitMqHealthCheck>("rabbitmq");
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddScoped<IJobReadService, JobService>();
builder.Services.AddScoped<IJobWriteService, JobService>();

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<CrawlDbContext>();
    await db.Database.MigrateAsync();
}

app.UseRouting();
app.UseCors();

app.Use(async (context, next) =>
{
    var jobId = context.Request.RouteValues["jobId"]?.ToString();
    if (string.IsNullOrWhiteSpace(jobId))
    {
        await next();
        return;
    }

    using var scope = app.Logger.BeginScope(new Dictionary<string, object>
    {
        ["jobId"] = jobId
    });

    await next();
});

app.MapHealthChecks("/health");
app.MapControllers();

app.Run();

public partial class Program { }