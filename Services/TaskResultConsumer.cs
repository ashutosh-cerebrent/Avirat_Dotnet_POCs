using AgentHub.Core.Contracts;
using AgentHub.Core.DTOs;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Threading;
using System.Threading.Tasks;

namespace AgentHub.Cron.Worker.Services;

public class TaskResultConsumer : BackgroundService
{
    private readonly IMessageBroker _messageBroker;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<TaskResultConsumer> _logger;

    public TaskResultConsumer(IMessageBroker messageBroker, IServiceProvider serviceProvider, ILogger<TaskResultConsumer> logger)
    {
        _messageBroker = messageBroker;
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var message in _messageBroker.SubscribeAsync<ProcessResponse>("TaskResult", stoppingToken))
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var schedulerService = scope.ServiceProvider.GetRequiredService<IScheduledExecutionService>();
                await schedulerService.HandleTaskResultAsync(message);
                _logger.LogInformation("Processed task result: {Id}", message.CorrelationId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing task result.");
            }
        }
    }
}
