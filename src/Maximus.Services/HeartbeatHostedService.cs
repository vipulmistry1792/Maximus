using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Maximus.Configuration;
using Maximus.Core.Abstractions;
using Maximus.Core.Domain.Entities;

namespace Maximus.Services;

/// <summary>
/// Emits a periodic heartbeat EventHistory row proving the service is alive, and pings
/// device liveness. External monitors (or the health endpoint) can alert if the last
/// heartbeat is stale. Interval is configuration-driven.
/// </summary>
public sealed class HeartbeatHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ServiceOptions _svc;
    private readonly ILogger<HeartbeatHostedService> _log;

    public HeartbeatHostedService(IServiceScopeFactory scopeFactory,
        IOptions<ServiceOptions> svc, ILogger<HeartbeatHostedService> log)
    { _scopeFactory = scopeFactory; _svc = svc.Value; _log = log; }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                await uow.Repository<EventHistory>().AddAsync(new EventHistory
                {
                    Source = _svc.ServiceName, EventType = "Heartbeat",
                    Message = $"alive on {_svc.MachineName}", Severity = 0,
                    OccurredUtc = DateTimeOffset.UtcNow
                }, stoppingToken);
                await uow.SaveChangesAsync(stoppingToken);
            }
            catch (Exception ex) { _log.LogWarning(ex, "Heartbeat write failed"); }
            await Task.Delay(_svc.HeartbeatIntervalMs, stoppingToken);
        }
    }
}
