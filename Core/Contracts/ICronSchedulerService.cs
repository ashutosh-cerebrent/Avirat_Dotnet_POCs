using System.Threading.Tasks;

namespace AgentHub.Core.Contracts;

public interface ICronSchedulerService
{
    Task StartAsync(CancellationToken cancellationToken);
    Task StopAsync(CancellationToken cancellationToken);
    Task<bool> IsRunningAsync();
    Task RefreshSchedulesAsync();
}