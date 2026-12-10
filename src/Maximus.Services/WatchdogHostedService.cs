using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Maximus.Configuration;
using Maximus.Core.Abstractions;
using Maximus.Core.Domain.Entities;
using Maximus.Infrastructure.Opc;

namespace Maximus.Services;

/// <summary>
/// Monitors per-device last-seen timestamps from the connection manager. If a device
/// produces no data within its watchdog timeout it is flagged stale: a CommunicationLog
/// row is written and an alarm event is raised, so operators are alerted to a silent
/// device even when the transport reports "connected".
/// </summary>
public sealed class WatchdogHostedService : BackgroundService
{
    private readonly OpcConnectionManager _manager;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ServiceOptions _svc;
    private readonly ILogger<WatchdogHostedService> _log;
    private readonly HashSet<string> _flagged = new();

    public WatchdogHostedService(OpcConnectionManager manager, IServiceScopeFactory scopeFactory,
        IOptions<ServiceOptions> svc, ILogger<WatchdogHostedService> log)
    { _manager = manager; _scopeFactory = scopeFactory; _svc = svc.Value; _log = log; }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var now = DateTimeOffset.UtcNow;
                foreach (var (device, lastSeen) in _manager.LastSeen)
                {
                    var stale = (now - lastSeen).TotalMilliseconds > _svc.WatchdogTimeoutMs;
                    if (stale && _flagged.Add(device))
                        await RaiseStale(device, lastSeen, stoppingToken);
                    else if (!stale && _flagged.Remove(device))
                        _log.LogInformation("Device {Device} recovered", device);
                }
            }
            catch (Exception ex) { _log.LogWarning(ex, "Watchdog cycle error"); }
            await Task.Delay(Math.Max(1000, _svc.WatchdogTimeoutMs / 3), stoppingToken);
        }
    }

    private async Task RaiseStale(string device, DateTimeOffset lastSeen, CancellationToken ct)
    {
        _log.LogWarning("Watchdog: device {Device} stale since {LastSeen:o}", device, lastSeen);
        await using var scope = _scopeFactory.CreateAsyncScope();
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        await uow.Repository<CommunicationLog>().AddAsync(new CommunicationLog
        {
            ServerId = _svc.ServiceName, DeviceKey = device, Direction = "Inbound",
            Category = "WatchdogTimeout", Detail = $"No data since {lastSeen:o}",
            Success = false, OccurredUtc = DateTimeOffset.UtcNow
        }, ct);
        await uow.Repository<AlarmHistory>().AddAsync(new AlarmHistory
        {
            Machine = device, AlarmClass = "Communication", Message = "Device watchdog timeout",
            State = 1, Priority = 8, RaisedUtc = DateTimeOffset.UtcNow
        }, ct);
        await uow.SaveChangesAsync(ct);
    }
}
