using AgentHub.Core.Entities;
using AgentHub.Db.Contracts;
using MongoDB.Driver;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace AgentHub.Db.Repositories;

public class ScheduledExecutionRepository : IScheduledExecutionRepository
{
    private readonly IMongoCollection<ScheduledExecution> _collection;

    public ScheduledExecutionRepository(IMongoDatabase database)
    {
        _collection = database.GetCollection<ScheduledExecution>("scheduled_executions");
    }

    public async Task<List<ScheduledExecution>> GetDueExecutionsAsync(DateTime currentTime)
    {
        var filter = Builders<ScheduledExecution>.Filter.Lte(e => e.NextRunTime, currentTime) &
                     Builders<ScheduledExecution>.Filter.Eq(e => e.Status, ScheduledExecutionStatus.Pending);
        return await _collection.Find(filter).ToListAsync();
    }

    public async Task AddExecutionHistoryAsync(string executionId, ExecutionHistory history)
    {
        var update = Builders<ScheduledExecution>.Update.Push(e => e.History, history);
        await _collection.UpdateOneAsync(e => e.Id == executionId, update);
    }

    public async Task UpdateStatusAsync(string executionId, ScheduledExecutionStatus status)
    {
        var update = Builders<ScheduledExecution>.Update.Set(e => e.Status, status);
        await _collection.UpdateOneAsync(e => e.Id == executionId, update);
    }

    public async Task UpdateNextRunTimeAsync(string executionId, DateTime nextRun)
    {
        var update = Builders<ScheduledExecution>.Update.Set(e => e.NextRunTime, nextRun);
        await _collection.UpdateOneAsync(e => e.Id == executionId, update);
    }

    public async Task<ScheduledExecution?> GetByIdAsync(string executionId)
    {
        return await _collection.Find(e => e.Id == executionId).FirstOrDefaultAsync();
    }

    public async Task<int> GetRunningInstanceCountAsync(string agentDefinitionId)
    {
        return (int)await _collection.CountDocumentsAsync(e => e.AgentDefinitionId == agentDefinitionId && e.Status == ScheduledExecutionStatus.Running);
    }

    public async Task UpdateExecutionHistoryAsync(string executionId, string historyId, ExecutionHistory history)
    {
        var filter = Builders<ScheduledExecution>.Filter.And(
            Builders<ScheduledExecution>.Filter.Eq(e => e.Id, executionId),
            Builders<ScheduledExecution>.Filter.ElemMatch(e => e.History, h => h.Id == historyId));

        var update = Builders<ScheduledExecution>.Update
                   .Set(e => e.History[-1].Status, history.Status)
                   .Set(e => e.History[-1].RetryCount, history.RetryCount)
                   .Set(e => e.History[-1].ErrorMessage, history.ErrorMessage)
                   .Set(e => e.History[-1].CompletedAt, history.CompletedAt);

        await _collection.UpdateOneAsync(filter, update);
    }

    public async Task<bool> DeleteByAgentDefinitionIdAsync(string agentDefinitionId)
    {
        var result = await _collection.DeleteManyAsync(e => e.AgentDefinitionId == agentDefinitionId);
        return result.IsAcknowledged && result.DeletedCount > 0;
    }
}
