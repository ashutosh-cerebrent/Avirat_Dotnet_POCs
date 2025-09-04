using AgentHub.Core.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace AgentHub.Cron.Worker.Controllers;

[ApiController]
[Route("api/[controller]")]
public class HealthController : ControllerBase
{
    private readonly ICronSchedulerService _cronSchedulerService;
    private readonly IScheduledExecutionService _scheduledExecutionService;

    public HealthController(ICronSchedulerService cronSchedulerService, IScheduledExecutionService scheduledExecutionService)
    {
        _cronSchedulerService = cronSchedulerService;
        _scheduledExecutionService = scheduledExecutionService;
    }

    [HttpGet]
    public async Task<IActionResult> Get()
    {
        var isRunning = await _cronSchedulerService.IsRunningAsync();
        return Ok(new { Status = isRunning ? "Running" : "Stopped", Timestamp = DateTime.UtcNow });
    }

    [HttpGet("due")]
    public async Task<IActionResult> GetDueExecutions()
    {
        var dueExecutions = await _scheduledExecutionService.GetDueExecutionsAsync();
        return Ok(dueExecutions);
    }

    [HttpPost("refresh")]
    public async Task<IActionResult> RefreshSchedules()
    {
        await _cronSchedulerService.RefreshSchedulesAsync();
        return Ok(new { Message = "Schedules refreshed" });
    }
}
