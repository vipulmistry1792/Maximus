using System.Globalization;
using Maximus.Core.Abstractions;
using Maximus.Core.Domain;
using Maximus.Core.Enums;
using Maximus.Infrastructure.Opc.Providers;

namespace Maximus.Infrastructure.Opc.Simulation;

/// <summary>
/// Fully-working in-process OPC simulation. Requires no hardware or external server,
/// so the whole pipeline (queue -> batch writer -> SQL/CSV) is demonstrable end-to-end.
/// Each monitored tag gets a periodic timer that generates a value from its SimSignal
/// spec encoded in NodeId, e.g. "Sine:amp=10,offset=50,period=60" / "Random:min=0,max=100"
/// / "Ramp:min=0,max=100,step=1" / "Constant:value=42".
/// </summary>
public sealed class SimulationOpcProvider : OpcProviderBase
{
    public override OpcProtocol Protocol => OpcProtocol.Simulation;

    private readonly List<Timer> _timers = new();
    private readonly Dictionary<string, double> _rampState = new();
    private readonly Random _rng = new();
    private readonly string _machinePrefix;

    public SimulationOpcProvider(string serverId, string machinePrefix = "SIM") : base(serverId)
        => _machinePrefix = machinePrefix;

    public override Task ConnectAsync(CancellationToken ct) { SetStatus(DeviceStatus.Online); return Task.CompletedTask; }
    public override Task DisconnectAsync(CancellationToken ct) { StopTimers(); SetStatus(DeviceStatus.Offline); return Task.CompletedTask; }
    private readonly Dictionary<string, object?> _written = new();

    /// <summary>Simulation: remember the written value so handshakes can be tested offline.</summary>
    public override Task WriteAsync(string nodeId, object? value, CancellationToken ct)
    {
        lock (_written) _written[nodeId] = value;
        return Task.CompletedTask;
    }

    public override Task<bool> PingAsync(CancellationToken ct) => Task.FromResult(Status == DeviceStatus.Online);

    public override Task SubscribeAsync(IReadOnlyCollection<MonitoredTag> tags, CancellationToken ct)
    {
        StopTimers();
        foreach (var tag in tags)
        {
            var period = Math.Max(100, tag.SamplingIntervalMs);
            var t = new Timer(_ =>
            {
                var value = Generate(tag);
                Emit(new TagReading
                {
                    Machine = tag.DeviceId,
                    ServerId = ServerId,
                    DeviceId = tag.DeviceId,
                    TagName = tag.TagName,
                    Value = value,
                    Quality = Quality.Good,
                    SourceTimestamp = DateTimeOffset.UtcNow,
                    ServerTimestamp = DateTimeOffset.UtcNow,
                    Status = "SIM",
                    DataType = tag.DataType
                });
            }, null, _rng.Next(0, period), period);
            _timers.Add(t);
        }
        return Task.CompletedTask;
    }

    public override Task<IReadOnlyList<TagReading>> ReadAsync(IReadOnlyCollection<MonitoredTag> tags, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var list = tags.Select(tag => new TagReading
        {
            Machine = tag.DeviceId, ServerId = ServerId, DeviceId = tag.DeviceId, TagName = tag.TagName,
            Value = Generate(tag), Quality = Quality.Good, SourceTimestamp = now, ServerTimestamp = now,
            Status = "SIM", DataType = tag.DataType
        }).ToList();
        return Task.FromResult<IReadOnlyList<TagReading>>(list);
    }

    private double Generate(MonitoredTag tag)
    {
        // NodeId carries the sim spec: "<Signal>:k=v,k=v"
        var spec = tag.NodeId;
        var (signal, p) = Parse(spec);
        double t = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
        return signal switch
        {
            "sine" => Get(p, "offset", 50) + Get(p, "amp", 10) * Math.Sin(2 * Math.PI * t / Get(p, "period", 60)),
            "random" => Get(p, "min", 0) + _rng.NextDouble() * (Get(p, "max", 100) - Get(p, "min", 0)),
            "ramp" => Ramp(tag.TagName, Get(p, "min", 0), Get(p, "max", 100), Get(p, "step", 1)),
            "constant" => Get(p, "value", 0),
            _ => Get(p, "value", _rng.NextDouble() * 100)
        };
    }

    private double Ramp(string key, double min, double max, double step)
    {
        var v = _rampState.TryGetValue(key, out var cur) ? cur + step : min;
        if (v > max) v = min;
        _rampState[key] = v;
        return v;
    }

    private static (string signal, Dictionary<string, double> p) Parse(string spec)
    {
        var p = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(spec)) return ("random", p);
        var parts = spec.Split(':', 2);
        var signal = parts[0].Trim().ToLowerInvariant();
        if (parts.Length == 2)
            foreach (var kv in parts[1].Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                var eq = kv.Split('=', 2);
                if (eq.Length == 2 && double.TryParse(eq[1], NumberStyles.Any, CultureInfo.InvariantCulture, out var d))
                    p[eq[0].Trim()] = d;
            }
        return (signal, p);
    }

    private static double Get(Dictionary<string, double> p, string k, double def) => p.TryGetValue(k, out var v) ? v : def;

    private void StopTimers() { foreach (var t in _timers) t.Dispose(); _timers.Clear(); }

    public override ValueTask DisposeAsync() { StopTimers(); return ValueTask.CompletedTask; }
}
