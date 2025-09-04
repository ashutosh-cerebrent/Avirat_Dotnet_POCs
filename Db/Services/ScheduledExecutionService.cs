using AgentHub.Core.Contracts;
using AgentHub.Core.Entities;
using AgentHub.Db.Contracts;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NCrontab;
using AgentHub.Core.DTOs;
using AgentHub.Observability;

namespace AgentHub.Db.Services;

public class ScheduledExecutionService : IScheduledExecutionService
{
    private readonly IScheduledExecutionRepository _repository;
    private readonly ILogger<ScheduledExecutionService> _logger;

    private const int MaxRetries = 3;
    private const int BaseRetryDelaySeconds = 30;
    private const int MaxRatePerAgentPerTick = 10;

    public ScheduledExecutionService(IScheduledExecutionRepository repository, ILogger<ScheduledExecutionService> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    public async Task<List<ScheduledExecution>> GetDueExecutionsAsync()
    {
        return await _repository.GetDueExecutionsAsync(DateTime.UtcNow);
    }

    public async Task<bool> CanExecuteAsync(ScheduledExecution execution)
    {
        if (!execution.SkipIfRunning)
            return true;
        int runningCount = await _repository.GetRunningInstanceCountAsync(execution.AgentDefinitionId);
        return runningCount < execution.MaxInstances;
    }

    public async Task<string> StartExecutionAsync(ScheduledExecution execution)
    {
        // Idempotency guard: if already Running, skip double-start
        if (execution.Status == ScheduledExecutionStatus.Running)
        {
            _logger.LogInformation($"Execution {execution.Id} is already running, skipping start");
            return Guid.NewGuid().ToString();
        }
        var history = new ExecutionHistory
        {
            ExecutedAt = DateTime.UtcNow,
            Status = ScheduledExecutionStatus.Running,
            RetryCount = execution.RetryCount
        };
        await _repository.AddExecutionHistoryAsync(execution.Id, history);
        await _repository.UpdateStatusAsync(execution.Id, ScheduledExecutionStatus.Running);

        // Metrics: count started executions
        PrometheusMetrics.CronExecutionsTotal.Inc();

        // Calculate next run time if recurring
        if (execution.IsRecurring)
        {
            var nextRunTime = await CalculateNextRunTime(execution.CronExpression, execution.Timezone);
            if (nextRunTime.HasValue)
                await _repository.UpdateNextRunTimeAsync(execution.Id, nextRunTime.Value);
        }
        return history.Id;
    }

    public async Task CompleteExecutionAsync(string executionId, string historyId, bool success, string? errorMessage = null, string? conversationId = null)
    {
        var status = success ? ScheduledExecutionStatus.Completed : ScheduledExecutionStatus.Failed;
        var history = new ExecutionHistory
        {
            Id = historyId,
            CompletedAt = DateTime.UtcNow,
            Status = status,
            ErrorMessage = errorMessage
        };

        await _repository.UpdateExecutionHistoryAsync(executionId, historyId, history);

        if (!success)
        {
            PrometheusMetrics.CronExecutionFailures.Inc();
        }

        // Update main execution status depending if other executions are running (by AgentDefinition)
        var execution = await _repository.GetByIdAsync(executionId);
        if (execution != null)
        {
            int runningCount = await _repository.GetRunningInstanceCountAsync(execution.AgentDefinitionId);
            if (runningCount <= 1)
            {
                await _repository.UpdateStatusAsync(executionId, ScheduledExecutionStatus.Pending);
            }
        }
    }

    public async Task ScheduleRetryAsync(ScheduledExecution execution, TimeSpan delay)
    {
        // Feature toggle for retries
        var retriesEnabled = !string.Equals(Environment.GetEnvironmentVariable("FEATURE_ENABLE_RETRIES"), "false", StringComparison.OrdinalIgnoreCase);
        if (!retriesEnabled)
        {
            await MoveToDeadLetterQueueAsync(execution);
            return;
        }

        var maxRetries = MaxRetries;
        if (int.TryParse(Environment.GetEnvironmentVariable("MAX_RETRIES"), out var envMaxRetries))
        {
            maxRetries = envMaxRetries;
        }

        if (execution.RetryCount >= maxRetries)
        {
            await MoveToDeadLetterQueueAsync(execution);
            return;
        }

        execution.RetryCount += 1;
        _logger.LogInformation($"Retrying execution {execution.Id} ({execution.RetryCount}/{MaxRetries}) after delay {delay}");

        // Logic to reschedule execution after delay (not implemented here)

        // Example, update next run time to now + delay
        await _repository.UpdateNextRunTimeAsync(execution.Id, DateTime.UtcNow.Add(delay));
        await _repository.UpdateStatusAsync(execution.Id, ScheduledExecutionStatus.Pending);
    }

    public async Task MoveToDeadLetterQueueAsync(ScheduledExecution execution)
    {
        var dlqEnabled = !string.Equals(Environment.GetEnvironmentVariable("FEATURE_ENABLE_DLQ"), "false", StringComparison.OrdinalIgnoreCase);
        if (!dlqEnabled)
        {
            _logger.LogWarning($"DLQ disabled. Execution {execution.Id} will remain Pending");
            await _repository.UpdateStatusAsync(execution.Id, ScheduledExecutionStatus.Pending);
            return;
        }

        _logger.LogWarning($"Moving execution {execution.Id} to DeadLetterQueue after max retries");

        // Logic to move execution to Dead Letter Queue (DLQ) collection (not implemented here)
    }

    public async Task<bool> ValidateCronExpressionAsync(string cronExpression)
    {
        try
        {
            CrontabSchedule.Parse(cronExpression);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public async Task<DateTime?> CalculateNextRunTime(string cronExpression, string timezone, DateTime? fromTime = null)
    {
        try
        {
            var schedule = CrontabSchedule.Parse(cronExpression);
            var baseTime = fromTime ?? DateTime.UtcNow;

            var tzInfo = TimeZoneInfo.FindSystemTimeZoneById(timezone);
            var localTime = TimeZoneInfo.ConvertTimeFromUtc(baseTime, tzInfo);

            var nextLocal = schedule.GetNextOccurrence(localTime);
            var nextUtc = TimeZoneInfo.ConvertTimeToUtc(nextLocal, tzInfo);
            return nextUtc;
        }
        catch
        {
            return null;
        }
    }

    public async Task HandleTaskResultAsync(ProcessResponse message)
    {
        _logger.LogInformation("Received task result with CorrelationId {CorrelationId} and Status {Status}", message.CorrelationId, message.Status);

        // Expected CorrelationId format: executionId:historyId (backward compatible if only executionId)
        if (string.IsNullOrWhiteSpace(message.CorrelationId))
            return;

        var parts = message.CorrelationId.Split(':');
        var executionId = parts[0];
        var historyId = parts.Length > 1 ? parts[1] : string.Empty;

        var success = string.Equals(message.Status, "Success", StringComparison.OrdinalIgnoreCase)
                   || string.Equals(message.Status, "Succeeded", StringComparison.OrdinalIgnoreCase)
                   || string.Equals(message.Status, "OK", StringComparison.OrdinalIgnoreCase);

        if (!success)
        {
            // On failure: schedule retry with exponential backoff; after max, move to DLQ
            var execution = await _repository.GetByIdAsync(executionId);
            if (execution != null)
            {
                // Allow env-driven override of backoff base and max
                var baseDelay = BaseRetryDelaySeconds;
                var maxDelay = 3600;
                if (int.TryParse(Environment.GetEnvironmentVariable("RETRY_BASE_SECONDS"), out var envBase)) baseDelay = envBase;
                if (int.TryParse(Environment.GetEnvironmentVariable("RETRY_MAX_SECONDS"), out var envMax)) maxDelay = envMax;

                var nextDelaySeconds = (int)Math.Min(maxDelay, baseDelay * Math.Pow(2, Math.Max(0, execution.RetryCount)));
                await ScheduleRetryAsync(execution, TimeSpan.FromSeconds(nextDelaySeconds));
            }
        }

        await CompleteExecutionAsync(executionId, historyId, success, message.Error, message.RequestCard?.ConversationId);
    }
}
