using Microsoft.Extensions.Diagnostics.HealthChecks;
using Maximus.Core.Abstractions;

namespace Maximus.Infrastructure.Health;

/// <summary>
/// Reports Healthy/Degraded/Unhealthy based on queue saturation and store-and-forward
/// backlog. Wired into the Worker's /health endpoint and Windows service state.
/// </summary>
public sealed class PipelineHealthCheck : IHealthCheck
{
    private readonly IBackgroundTaskQueue _queue;
    private readonly IStoreForwardStore? _sf;

    public PipelineHealthCheck(IBackgroundTaskQueue queue, IStoreForwardStore? sf = null)
    { _queue = queue; _sf = sf; }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        var depth = _queue.Count;
        var fill = _queue.Capacity > 0 && depth >= 0 ? (double)depth / _queue.Capacity : 0;
        var pending = _sf is null ? 0 : await _sf.PendingCountAsync(ct);

        var data = new Dictionary<string, object> { ["queueDepth"] = depth, ["queueFill"] = fill, ["storeForwardPending"] = pending };

        if (fill > 0.9)
            return HealthCheckResult.Unhealthy("Background queue near capacity", data: data);
        if (fill > 0.6 || pending > 0)
            return HealthCheckResult.Degraded("Queue backpressure or store-and-forward backlog", data: data);
        return HealthCheckResult.Healthy("Pipeline nominal", data);
    }
}
