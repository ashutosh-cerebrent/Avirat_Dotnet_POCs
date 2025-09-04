using AgentHub.Core.Contracts;
using Microsoft.Extensions.Logging;
using System;
using System.Threading.Tasks;

namespace AgentHub.Cron.Worker.Services;

public class CronManagementService
{
    private readonly IScheduledExecutionService _scheduledExecutionService;
    private readonly ICronSchedulerService _cronSchedulerService;
    private readonly ILogger<CronManagementService> _logger;

    public CronManagementService(
        IScheduledExecutionService scheduledExecutionService,
        ICronSchedulerService cronSchedulerService,
        ILogger<CronManagementService> logger)
    {
        _scheduledExecutionService = scheduledExecutionService;
        _cronSchedulerService = cronSchedulerService;
        _logger = logger;
    }

    public async Task<string> GetStatusAsync()
    {
        var isRunning = await _cronSchedulerService.IsRunningAsync();
        return $"Cron Scheduler is {(isRunning ? "Running" : "Stopped")} at {DateTime.UtcNow:u}";
    }

    public async Task RefreshSchedulesAsync()
    {
        _logger.LogInformation("Refreshing schedules manually requested");
        await _cronSchedulerService.RefreshSchedulesAsync();
    }

    public Task<bool> ValidateCronExpressionAsync(string cronExpression)
    {
        return _scheduledExecutionService.ValidateCronExpressionAsync(cronExpression);
    }
}
