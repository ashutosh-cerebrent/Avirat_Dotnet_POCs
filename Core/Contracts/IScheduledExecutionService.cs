using AgentHub.Core.DTOs;
using AgentHub.Core.Entities;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace AgentHub.Core.Contracts;

public interface IScheduledExecutionService
{
    Task<List<ScheduledExecution>> GetDueExecutionsAsync();
    Task<bool> CanExecuteAsync(ScheduledExecution execution);
    Task<string> StartExecutionAsync(ScheduledExecution execution);
    Task CompleteExecutionAsync(string executionId, string historyId, bool success, string? errorMessage = null, string? conversationId = null);
    Task ScheduleRetryAsync(ScheduledExecution execution, TimeSpan delay);
    Task MoveToDeadLetterQueueAsync(ScheduledExecution execution);
    Task<bool> ValidateCronExpressionAsync(string cronExpression);
    Task<DateTime?> CalculateNextRunTime(string cronExpression, string timezone, DateTime? fromTime = null);
    Task HandleTaskResultAsync(ProcessResponse message);
}
