using System.Collections.Concurrent;
using Maximus.Core.Domain;

namespace Maximus.Application.Pipeline;

/// <summary>
/// Server-side deadband: suppresses readings whose numeric change is within the
/// configured absolute deadband since the last forwarded value for that tag.
/// Complements OPC monitored-item deadband for polling providers / simulation.
/// Thread-safe; keyed by machine+tag.
/// </summary>
public sealed class DeadbandFilter
{
    private readonly ConcurrentDictionary<string, double> _last = new();

    public bool ShouldForward(TagReading r, double deadband)
    {
        if (deadband <= 0) return true;
        var v = r.AsDouble();
        if (v is null) return true;                       // non-numeric always forwarded
        var key = r.Machine + "|" + r.TagName;
        if (_last.TryGetValue(key, out var prev) && Math.Abs(v.Value - prev) < deadband)
            return false;
        _last[key] = v.Value;
        return true;
    }

    public void Reset(string machine, string tag) => _last.TryRemove(machine + "|" + tag, out _);
}
