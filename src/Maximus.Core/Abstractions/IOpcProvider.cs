using Maximus.Core.Domain;
using Maximus.Core.Enums;

namespace Maximus.Core.Abstractions;

/// <summary>
/// Strategy abstraction over an industrial/OPC server connection. One instance per configured
/// server. Implementations: Simulation, OPC DA (COM), OPC UA, Siemens S7, Modbus TCP/RTU,
/// EtherNet/IP (CIP), MQTT, and BACnet/IP.
/// The rest of the system never references a concrete protocol stack.
/// </summary>
public interface IOpcProvider : IAsyncDisposable
{
    string ServerId { get; }
    OpcProtocol Protocol { get; }
    DeviceStatus Status { get; }

    /// <summary>Raised for every value change (subscription) or poll cycle.</summary>
    event EventHandler<TagReading>? ValueChanged;

    /// <summary>Raised when the underlying connection state changes.</summary>
    event EventHandler<DeviceStatus>? StatusChanged;

    Task ConnectAsync(CancellationToken ct);
    Task DisconnectAsync(CancellationToken ct);

    /// <summary>Subscribe monitored items (subscription mode).</summary>
    Task SubscribeAsync(IReadOnlyCollection<MonitoredTag> tags, CancellationToken ct);

    /// <summary>Read a batch of items once (polling mode).</summary>
    Task<IReadOnlyList<TagReading>> ReadAsync(IReadOnlyCollection<MonitoredTag> tags, CancellationToken ct);

    /// <summary>
    /// Write a value back to the PLC/server. Needed for handshakes: the WinCC pattern is
    /// "insert the row, then reset the trigger tag to 0 and set the done bit", which requires
    /// the service to write, not just read.
    /// </summary>
    Task WriteAsync(string nodeId, object? value, CancellationToken ct);

    /// <summary>Liveness probe for the heartbeat/watchdog.</summary>
    Task<bool> PingAsync(CancellationToken ct);
}

/// <summary>Resolved tag to monitor, with acquisition parameters.</summary>
public sealed record MonitoredTag(
    string DeviceId, string TagName, string NodeId,
    AcquisitionMode Mode, int SamplingIntervalMs, int PublishingIntervalMs,
    double Deadband, int QueueSize, TagDataType DataType);
