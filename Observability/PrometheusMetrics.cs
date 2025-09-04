using Prometheus;

namespace AgentHub.Observability;

public static class PrometheusMetrics
{
    public static readonly Counter CronExecutionsTotal = Metrics.CreateCounter(
        "cron_executions_total",
        "Total number of cron executions");

    public static readonly Counter CronExecutionFailures = Metrics.CreateCounter(
        "cron_execution_failures_total",
        "Total number of failed cron executions");
}
