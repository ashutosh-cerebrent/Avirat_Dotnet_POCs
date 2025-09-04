using AgentHub.Core.Entities;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace AgentHub.Db.Contracts;

public interface IScheduledExecutionRepository
{
    Task<List<ScheduledExecution>> GetDueExecutionsAsync(DateTime currentTime);
    Task AddExecutionHistoryAsync(string executionId, ExecutionHistory history);
    Task UpdateStatusAsync(string executionId, ScheduledExecutionStatus status);
    Task UpdateNextRunTimeAsync(string executionId, DateTime nextRun);
    Task<ScheduledExecution?> GetByIdAsync(string executionId);
    Task<int> GetRunningInstanceCountAsync(string agentDefinitionId);
    Task UpdateExecutionHistoryAsync(string executionId, string historyId, ExecutionHistory history);
    Task<bool> DeleteByAgentDefinitionIdAsync(string agentDefinitionId);

}
