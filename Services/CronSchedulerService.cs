using Quartz;
using Quartz.Impl;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using AgentHub.Core.Contracts;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace AgentHub.Cron.Worker.Services;

public class CronSchedulerService : ICronSchedulerService, IHostedService
{
    private IScheduler? _scheduler;
    private readonly IServiceProvider _serviceProvider;
    private readonly DistributedLockService _lockService;
    private readonly ILogger<CronSchedulerService> _logger;

    public CronSchedulerService(IServiceProvider serviceProvider, DistributedLockService lockService, ILogger<CronSchedulerService> logger)
    {
        _serviceProvider = serviceProvider;
        _lockService = lockService;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var factory = new StdSchedulerFactory();
        _scheduler = await factory.GetScheduler(cancellationToken);

        _scheduler.Context.Put("ServiceProvider", _serviceProvider);

        await _scheduler.Start(cancellationToken);

        var singleJob = JobBuilder.Create<CronJob>()
            .WithIdentity("CronJob1", "AgentHubGroup")
            .UsingJobData("JobName", "Heartbeat Job")
            .Build();

        var cronExpr = Environment.GetEnvironmentVariable("SCHED_HEARTBEAT_CRON");
        if (string.IsNullOrWhiteSpace(cronExpr))
        {
            cronExpr = "0 0/1 * * * ?";
        }

        var singleTrigger = TriggerBuilder.Create()
            .WithCronSchedule(cronExpr)
            .Build();

        await _scheduler.ScheduleJob(singleJob, singleTrigger, cancellationToken);

        _logger.LogInformation("Scheduled heartbeat cron job.");
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_scheduler != null)
        {
            await _scheduler.Shutdown(cancellationToken);
            _logger.LogInformation("Scheduler stopped");
        }
    }

    public Task<bool> IsRunningAsync()
    {
        var isRunning = _scheduler != null && _scheduler.IsStarted && !_scheduler.InStandbyMode && !_scheduler.IsShutdown;
        return Task.FromResult(isRunning);
    }

    public Task RefreshSchedulesAsync()
    {
        if (_scheduler == null)
        {
            return Task.CompletedTask;
        }

        return _scheduler.TriggerJob(new JobKey("CronJob1", "AgentHubGroup"));
    }
}

public class CronJob : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        var serviceProvider = (IServiceProvider)context.Scheduler.Context.Get("ServiceProvider");
        var lockService = serviceProvider.GetRequiredService<DistributedLockService>();
        var scheduledExecutionService = serviceProvider.GetRequiredService<IScheduledExecutionService>();
        var logger = serviceProvider.GetRequiredService<ILogger<CronSchedulerService>>();
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        var useDistributedLock = !string.Equals(Environment.GetEnvironmentVariable("DISABLE_DISTRIBUTED_LOCK"), "true", StringComparison.OrdinalIgnoreCase);
        var lockKey = "cron_global_lock";
        var lockValue = Guid.NewGuid().ToString();

        if (useDistributedLock && !await lockService.TryAcquireLockAsync(lockKey, lockValue, TimeSpan.FromMinutes(5)))
        {
            logger.LogInformation("Lock occupied, skipping execution");
            return;
        }

        try
        {
            var dueExecutions = await scheduledExecutionService.GetDueExecutionsAsync();
            const int maxPerTick = 100;
            if (dueExecutions.Count > maxPerTick)
            {
                logger.LogInformation($"Capping executions this tick from {dueExecutions.Count} to {maxPerTick}");
                dueExecutions = dueExecutions.GetRange(0, maxPerTick);
            }
            logger.LogInformation($"Processing {dueExecutions.Count} executions");

            foreach (var execution in dueExecutions)
            {
                var perAgentLockKey = $"cron_lock_{execution.AgentDefinitionId}";
                var perAgentLockValue = Guid.NewGuid().ToString();

                var withinConcurrency = await scheduledExecutionService.CanExecuteAsync(execution);
                if (!withinConcurrency)
                {
                    logger.LogInformation($"Skipping execution for {execution.Id} due to running instance limits");
                    continue;
                }

                if (!await lockService.TryAcquireLockAsync(perAgentLockKey, perAgentLockValue, TimeSpan.FromMinutes(2)))
                {
                    logger.LogInformation($"Per-agent lock occupied for {execution.AgentDefinitionId}, skipping execution {execution.Id}");
                    continue;
                }

                try
                {
                    logger.LogInformation($"Starting execution for {execution.Id}");
                    await scheduledExecutionService.StartExecutionAsync(execution);
                }
                finally
                {
                    await lockService.ReleaseLockAsync(perAgentLockKey, perAgentLockValue);
                }
            }

            stopwatch.Stop();
            logger.LogInformation($"Execution processing completed in {stopwatch.ElapsedMilliseconds} ms");
        }
        finally
        {
            if (useDistributedLock)
            {
                await lockService.ReleaseLockAsync(lockKey, lockValue);
            }
        }
    }
}
