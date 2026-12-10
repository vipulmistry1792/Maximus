using Maximus.Core.Abstractions;
using Maximus.Core.Domain;
using Maximus.Core.Enums;

namespace Maximus.Infrastructure.Opc.Providers;

/// <summary>Shared plumbing (events, status transitions) for all providers.</summary>
public abstract class OpcProviderBase : IOpcProvider
{
    public string ServerId { get; }
    public abstract OpcProtocol Protocol { get; }
    public DeviceStatus Status { get; private set; } = DeviceStatus.Unknown;

    public event EventHandler<TagReading>? ValueChanged;
    public event EventHandler<DeviceStatus>? StatusChanged;

    protected OpcProviderBase(string serverId) => ServerId = serverId;

    protected void Emit(TagReading r) => ValueChanged?.Invoke(this, r);

    protected void SetStatus(DeviceStatus s)
    {
        if (Status == s) return;
        Status = s;
        StatusChanged?.Invoke(this, s);
    }

    public abstract Task ConnectAsync(CancellationToken ct);
    public abstract Task DisconnectAsync(CancellationToken ct);
    public abstract Task SubscribeAsync(IReadOnlyCollection<MonitoredTag> tags, CancellationToken ct);
    public abstract Task<IReadOnlyList<TagReading>> ReadAsync(IReadOnlyCollection<MonitoredTag> tags, CancellationToken ct);
    public abstract Task WriteAsync(string nodeId, object? value, CancellationToken ct);
    public abstract Task<bool> PingAsync(CancellationToken ct);
    public abstract ValueTask DisposeAsync();
}
