using StackExchange.Redis;
using System;
using System.Threading.Tasks;

namespace AgentHub.Cron.Worker.Services;

public class DistributedLockService
{
    private readonly IDatabase _database;

    public DistributedLockService(IConnectionMultiplexer redis)
    {
        _database = redis.GetDatabase();
    }

    public Task<bool> TryAcquireLockAsync(string key, string value, TimeSpan expiry)
    {
        return _database.LockTakeAsync(key, value, expiry);
    }

    public Task ReleaseLockAsync(string key, string value)
    {
        return _database.LockReleaseAsync(key, value);
    }
}
