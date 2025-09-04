using AgentHub.Cron.Worker.Services;
using AgentHub.Core.Contracts;
using AgentHub.Db.Contracts;
using AgentHub.Db.Repositories;
using AgentHub.Db.Services;
using AgentHub.Messaging;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using StackExchange.Redis;
using Prometheus;
using OpenTelemetry.Trace;
using OpenTelemetry.Resources;

var builder = WebApplication.CreateBuilder(args);

var redisConnectionString = builder.Configuration.GetConnectionString("Redis") ?? "localhost:6379";

builder.Services.AddSingleton<IConnectionMultiplexer>(ConnectionMultiplexer.Connect(redisConnectionString));
builder.Services.AddSingleton<DistributedLockService>();

builder.Services.AddSingleton<NATS.Client.IConnectionFactory, NATS.Client.ConnectionFactory>();

builder.Services.AddSingleton(sp =>
{
    var mongoConnStr = builder.Configuration.GetConnectionString("MongoDb") ?? "mongodb://localhost:27017";
    return new MongoDB.Driver.MongoClient(mongoConnStr);
});

builder.Services.AddSingleton(sp =>
{
    var client = sp.GetRequiredService<MongoDB.Driver.MongoClient>();
    return client.GetDatabase("AgentHubDb");
});

builder.Services.AddSingleton<IScheduledExecutionRepository, ScheduledExecutionRepository>();
builder.Services.AddSingleton<IScheduledExecutionService, ScheduledExecutionService>();

builder.Services.AddSingleton<IMessageBroker, NatsMessageBroker>();
builder.Services.AddSingleton<ICronSchedulerService, CronSchedulerService>();
builder.Services.AddSingleton<CronManagementService>();

builder.Services.AddHostedService<CronSchedulerService>();
builder.Services.AddHostedService<TaskResultConsumer>();
builder.Services.AddHostedService<ConversationCleanupService>();

builder.Services.AddLogging();
builder.Services.AddControllers();

builder.Services.Configure<AgentHub.Cron.Worker.Services.ConversationCleanupOptions>(
    builder.Configuration.GetSection("ConversationCleanup"));

builder.Services.AddOpenTelemetry().WithTracing(tpb =>
{
    tpb
        .SetResourceBuilder(ResourceBuilder.CreateDefault().AddService("AgentHub.Cron.Worker"))
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation();
});

var natsUrlFromConfig = builder.Configuration.GetConnectionString("Nats");
if (!string.IsNullOrWhiteSpace(natsUrlFromConfig) && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("NATS_URL")))
{
    Environment.SetEnvironmentVariable("NATS_URL", natsUrlFromConfig);
}

var hbCron = builder.Configuration["SchedulerSettings:HeartbeatCron"];
if (!string.IsNullOrWhiteSpace(hbCron) && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SCHED_HEARTBEAT_CRON")))
{
    Environment.SetEnvironmentVariable("SCHED_HEARTBEAT_CRON", hbCron);
}

var retryBase = builder.Configuration["SchedulerSettings:RetryDelaySeconds"];
if (!string.IsNullOrWhiteSpace(retryBase) && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("RETRY_BASE_SECONDS")))
{
    Environment.SetEnvironmentVariable("RETRY_BASE_SECONDS", retryBase);
}

var retryMax = builder.Configuration["SchedulerSettings:RetryMaxSeconds"];
if (!string.IsNullOrWhiteSpace(retryMax) && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("RETRY_MAX_SECONDS")))
{
    Environment.SetEnvironmentVariable("RETRY_MAX_SECONDS", retryMax);
}

var maxRetries = builder.Configuration["SchedulerSettings:MaxRetries"];
if (!string.IsNullOrWhiteSpace(maxRetries) && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("MAX_RETRIES")))
{
    Environment.SetEnvironmentVariable("MAX_RETRIES", maxRetries);
}

var enableDistributedLocking = builder.Configuration.GetValue<bool?>("FeatureToggles:EnableDistributedLocking");
if (enableDistributedLocking.HasValue && enableDistributedLocking.Value == false)
{
    Environment.SetEnvironmentVariable("DISABLE_DISTRIBUTED_LOCK", "true");
}

var enableRetries = builder.Configuration.GetValue<bool?>("FeatureToggles:EnableRetries");
if (enableRetries.HasValue)
{
    Environment.SetEnvironmentVariable("FEATURE_ENABLE_RETRIES", enableRetries.Value ? "true" : "false");
}

var enableDlq = builder.Configuration.GetValue<bool?>("FeatureToggles:EnableDLQ");
if (enableDlq.HasValue)
{
    Environment.SetEnvironmentVariable("FEATURE_ENABLE_DLQ", enableDlq.Value ? "true" : "false");
}

builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenAnyIP(5146);
    options.ListenLocalhost(5146);
});


var app = builder.Build();

app.UseHttpMetrics();

app.UseRouting();

app.MapControllers();

app.MapGet("/test", () => "Test endpoint accessible").AllowAnonymous();

app.MapMetrics().AllowAnonymous();

await app.RunAsync();
