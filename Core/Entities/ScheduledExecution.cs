namespace AgentHub.Core.Entities;

using System;
using System.Collections.Generic;

public class ScheduledExecution
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string AgentDefinitionId { get; set; } = null!;
    public string CronExpression { get; set; } = null!;
    public string Timezone { get; set; } = "UTC";
    public DateTime NextRunTime { get; set; }
    public ScheduledExecutionStatus Status { get; set; } = ScheduledExecutionStatus.Pending;
    public int MaxInstances { get; set; } = 1;
    public bool SkipIfRunning { get; set; } = true;
    public bool IsRecurring { get; set; } = true;
    public int RetryCount { get; set; } = 0;
    public List<ExecutionHistory> History { get; set; } = new();
}

public enum ScheduledExecutionStatus
{
    Pending,
    Running,
    Completed,
    Failed
}

public class ExecutionHistory
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public DateTime ExecutedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public ScheduledExecutionStatus Status { get; set; }
    public string? ErrorMessage { get; set; }
    public int RetryCount { get; set; }
}
