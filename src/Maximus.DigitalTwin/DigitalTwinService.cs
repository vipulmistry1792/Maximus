using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace Maximus.DigitalTwin;

/// <summary>
/// Strictly read-only Equipment Digital Twin service.
/// Tracks hierarchy, live/historical tag snapshots, alarm & energy overlays,
/// stale-data detection, and historical playback — with zero PLC write capability.
/// </summary>
public sealed class DigitalTwinService
{
    private readonly ConcurrentDictionary<string, TwinNodeDefinition> _nodes =
        new(StringComparer.OrdinalIgnoreCase);

    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, TwinTelemetrySample>> _latestSamples =
        new(StringComparer.OrdinalIgnoreCase);

    private readonly ConcurrentDictionary<string, List<TwinTelemetrySample>> _historySamples =
        new(StringComparer.OrdinalIgnoreCase);

    private readonly ConcurrentDictionary<string, (int ActiveAlarms, double? Kw, double? KwhToday)> _auxStates =
        new(StringComparer.OrdinalIgnoreCase);

    public void RegisterNode(TwinNodeDefinition node)
    {
        if (node == null) throw new ArgumentNullException(nameof(node));
        if (string.IsNullOrWhiteSpace(node.TwinKey))
            throw new ArgumentException("TwinKey is required.", nameof(node));
        _nodes[node.TwinKey.Trim()] = node;
    }

    public IReadOnlyList<TwinHierarchyNode> GetHierarchyTree(long? siteId = null)
    {
        var all = _nodes.Values
            .Where(n => !siteId.HasValue || n.SiteConfigurationId == null || n.SiteConfigurationId == siteId.Value)
            .ToDictionary(n => n.TwinKey, n => new TwinHierarchyNode { Node = n }, StringComparer.OrdinalIgnoreCase);

        var roots = new List<TwinHierarchyNode>();
        foreach (var item in all.Values)
        {
            var parentKey = item.Node.ParentTwinKey;
            if (!string.IsNullOrWhiteSpace(parentKey) && all.TryGetValue(parentKey!, out var parent))
                parent.Children.Add(item);
            else
                roots.Add(item);
        }
        return roots;
    }

    public void RecordObservedTelemetry(TwinTelemetrySample sample)
    {
        if (sample == null) throw new ArgumentNullException(nameof(sample));

        var map = _latestSamples.GetOrAdd(sample.TwinKey, _ => new ConcurrentDictionary<string, TwinTelemetrySample>(StringComparer.OrdinalIgnoreCase));
        map[sample.PropertyKey] = sample;

        var hist = _historySamples.GetOrAdd(sample.TwinKey, _ => new List<TwinTelemetrySample>());
        lock (hist)
            hist.Add(sample);
    }

    public void UpdateAuxiliaryState(string twinKey, int activeAlarms, double? currentKw, double? energyKwhToday)
    {
        _auxStates[twinKey] = (activeAlarms, currentKw, energyKwhToday);
    }

    public TwinStateSnapshot GetLiveSnapshot(string twinKey, DateTimeOffset? utcNow = null)
    {
        if (!_nodes.TryGetValue(twinKey, out var node))
            throw new KeyNotFoundException($"Digital twin '{twinKey}' not found.");

        var now = utcNow ?? DateTimeOffset.UtcNow;
        _latestSamples.TryGetValue(twinKey, out var samples);
        _auxStates.TryGetValue(twinKey, out var aux);

        return EvaluateSnapshot(node, samples, aux.ActiveAlarms, aux.Kw, aux.KwhToday, now);
    }

    public IReadOnlyList<TwinPlaybackFrame> BuildHistoricalPlayback(
        string twinKey,
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc)
    {
        if (!_nodes.TryGetValue(twinKey, out var node))
            throw new KeyNotFoundException($"Digital twin '{twinKey}' not found.");

        if (!_historySamples.TryGetValue(twinKey, out var hist))
            return Array.Empty<TwinPlaybackFrame>();

        List<TwinTelemetrySample> window;
        lock (hist)
        {
            window = hist
                .Where(s => s.TimestampUtc >= fromUtc && s.TimestampUtc <= toUtc)
                .OrderBy(s => s.TimestampUtc)
                .ToList();
        }

        if (window.Count == 0) return Array.Empty<TwinPlaybackFrame>();

        var running = new Dictionary<string, TwinTelemetrySample>(StringComparer.OrdinalIgnoreCase);
        var frames = new List<TwinPlaybackFrame>();

        foreach (var grp in window.GroupBy(s => s.TimestampUtc))
        {
            foreach (var sample in grp)
                running[sample.PropertyKey] = sample;

            frames.Add(new TwinPlaybackFrame
            {
                FrameTimestampUtc = grp.Key,
                State = EvaluateSnapshot(node, running, 0, null, null, grp.Key)
            });
        }

        return frames;
    }

    private static TwinStateSnapshot EvaluateSnapshot(
        TwinNodeDefinition node,
        IReadOnlyDictionary<string, TwinTelemetrySample>? samples,
        int activeAlarms,
        double? kw,
        double? kwhToday,
        DateTimeOffset evaluationTimeUtc)
    {
        var snap = new TwinStateSnapshot
        {
            TwinKey = node.TwinKey,
            EquipmentCode = node.EquipmentCode,
            DisplayName = node.DisplayName,
            ActiveAlarmCount = activeAlarms,
            CurrentKw = kw,
            EnergyKwhToday = kwhToday,
            CapturedAtUtc = evaluationTimeUtc
        };

        bool anyStale = false;
        bool anyOutOfSpec = false;

        foreach (var binding in node.TagBindings)
        {
            TwinTelemetrySample? s = null;
            samples?.TryGetValue(binding.PropertyKey, out s);

            if (s == null)
            {
                anyStale = true;
                snap.Tags.Add(new TwinTagSnapshot
                {
                    PropertyKey = binding.PropertyKey,
                    Units = binding.Units,
                    EffectiveQuality = TwinDataQuality.Stale
                });
                continue;
            }

            int staleLimit = binding.StaleThresholdSeconds > 0 ? binding.StaleThresholdSeconds : node.StaleThresholdSeconds;
            bool isStale = (evaluationTimeUtc - s.TimestampUtc).TotalSeconds > staleLimit;
            var quality = isStale ? TwinDataQuality.Stale : s.RawQuality;
            if (isStale || quality != TwinDataQuality.Good) anyStale = true;

            bool oos = (binding.LowLimit.HasValue && s.Value < binding.LowLimit.Value) ||
                       (binding.HighLimit.HasValue && s.Value > binding.HighLimit.Value);
            if (oos) anyOutOfSpec = true;

            snap.Tags.Add(new TwinTagSnapshot
            {
                PropertyKey = binding.PropertyKey,
                Value = s.Value,
                Units = binding.Units,
                EffectiveQuality = quality,
                IsOutOfSpec = oos,
                TimestampUtc = s.TimestampUtc
            });
        }

        snap.HasStaleData = anyStale;
        snap.HealthState = activeAlarms > 0
            ? "Alarm"
            : (anyOutOfSpec ? "OutOfSpec" : (anyStale ? "Stale" : "Normal"));

        return snap;
    }
}
