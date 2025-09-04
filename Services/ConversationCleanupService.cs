using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace AgentHub.Cron.Worker.Services;

public class ConversationCleanupService : BackgroundService
{
    private readonly ILogger<ConversationCleanupService> _logger;
    private readonly IOptions<ConversationCleanupOptions> _options;

    public ConversationCleanupService(ILogger<ConversationCleanupService> logger, IOptions<ConversationCleanupOptions> options)
    {
        _logger = logger;
        _options = options;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Conversation cleanup service started.");

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogInformation("Performing cleanup of expired tokens and logs.");

                await Task.Delay(TimeSpan.FromMinutes(_options.Value.CleanupIntervalMinutes), stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Conversation cleanup service stopping due to cancellation.");
        }
    }
}

public class ConversationCleanupOptions
{
    public int CleanupIntervalMinutes { get; set; } = 60;
}
