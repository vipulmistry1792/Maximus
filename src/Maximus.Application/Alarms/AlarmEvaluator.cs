using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Maximus.Core.Abstractions;
using Maximus.Core.Domain;
using Maximus.Core.Domain.Entities;
using Maximus.Core.Enums;

namespace Maximus.Application.Alarms;

/// <summary>
/// Evaluates each reading against its <see cref="AlarmConfiguration"/> (HH / H / L / LL,
/// deviation-from-setpoint, and bad quality) and produces AlarmHistory rows. Implements
/// the behaviour the WinCC limit model had, but driven entirely by rows the operator edits
/// in the Configuration UI:
///   • Debounce  — the value must stay out of limits for DelayMs before the alarm is raised.
///   • Hysteresis — on return-to-normal the value must come back inside the limit by
///                  Hysteresis before the alarm clears, so a noisy signal does not chatter.
///   • State-based — one active alarm per (tag, type); a raise is emitted once on entry and
///                  a clear once on exit, rather than a row per scan.
/// Thread-safe: state is kept per tag+type in a concurrent map.
/// </summary>
public sealed class AlarmEvaluator
{
    private readonly ILogger<AlarmEvaluator> _log;
    private readonly ConcurrentDictionary<string, AlarmState> _state = new();

    public AlarmEvaluator(ILogger<AlarmEvaluator> log) => _log = log;

    private sealed class AlarmState
    {
        public bool Active;
        public DateTimeOffset? OutsideSince;   // for DelayMs debounce
    }

    /// <summary>Alarm limit kinds, in descending severity.</summary>
    public enum LimitType { HighHigh, High, Low, LowLow, Deviation, BadQuality, Bit }

    /// <summary>What the evaluator decided for one reading.</summary>
    public sealed record AlarmDecision(LimitType Type, bool Raise, AlarmHistory? Row);

    /// <summary>
    /// Evaluate a reading against its configuration. Returns the alarms to RAISE (new
    /// AlarmHistory rows) and the (tag,type) keys to CLEAR. Callers persist the result.
    /// </summary>
    public (List<AlarmHistory> Raise, List<string> Clear) Evaluate(TagReading r, AlarmConfiguration cfg)
    {
        var raise = new List<AlarmHistory>();
        var clear = new List<string>();
        if (!cfg.Enabled) return (raise, clear);

        // --- discrete BIT alarm (the real WinCC model: alarms packed into DWORDs) ---
        if (cfg.AlarmType.Equals("Bit", StringComparison.OrdinalIgnoreCase))
        {
            if (cfg.AlarmOnBadQuality)
                Transition(r, cfg, LimitType.BadQuality, r.Quality != Quality.Good, null, raise, clear);

            var word = r.AsDouble();
            if (word is null) return (raise, clear);

            var bits = (ulong)Math.Max(0, (long)word.Value);
            var set  = (bits & (1UL << cfg.BitNumber)) != 0;

            Transition(r, cfg, LimitType.Bit, set, cfg.BitNumber, raise, clear);
            return (raise, clear);
        }

        // --- quality alarm ---
        if (cfg.AlarmOnBadQuality)
        {
            var bad = r.Quality != Quality.Good;
            Transition(r, cfg, LimitType.BadQuality, bad, null, raise, clear);
        }

        var v = r.AsDouble();
        if (v is null) return (raise, clear);      // non-numeric: only quality applies
        double value = v.Value;

        // --- limit alarms; hysteresis widens the clear threshold ---
        double h = Math.Abs(cfg.Hysteresis);

        if (cfg.HighHigh is double hh)
            Transition(r, cfg, LimitType.HighHigh, value >= hh, hh, raise, clear, clearWhen: value < hh - h);
        if (cfg.High is double hi)
            Transition(r, cfg, LimitType.High, value >= hi, hi, raise, clear, clearWhen: value < hi - h);
        if (cfg.Low is double lo)
            Transition(r, cfg, LimitType.Low, value <= lo, lo, raise, clear, clearWhen: value > lo + h);
        if (cfg.LowLow is double ll)
            Transition(r, cfg, LimitType.LowLow, value <= ll, ll, raise, clear, clearWhen: value > ll + h);

        // --- deviation from setpoint ---
        if (cfg.Setpoint is double sp && cfg.DeviationLimit is double dev && dev > 0)
        {
            var outside = Math.Abs(value - sp) > dev;
            Transition(r, cfg, LimitType.Deviation, outside, dev, raise, clear,
                       clearWhen: Math.Abs(value - sp) <= Math.Max(0, dev - h));
        }

        return (raise, clear);
    }

    private void Transition(TagReading r, AlarmConfiguration cfg, LimitType type,
        bool outside, double? limit, List<AlarmHistory> raise, List<string> clear, bool? clearWhen = null)
    {
        var key = type == LimitType.Bit ? $"{cfg.TagKey}|Bit{cfg.BitNumber}" : $"{cfg.TagKey}|{type}";
        var st = _state.GetOrAdd(key, _ => new AlarmState());

        lock (st)
        {
            if (outside)
            {
                st.OutsideSince ??= r.SourceTimestamp;
                var heldLongEnough = (r.SourceTimestamp - st.OutsideSince.Value).TotalMilliseconds >= cfg.DelayMs;

                if (!st.Active && heldLongEnough)
                {
                    st.Active = true;
                    raise.Add(BuildRow(r, cfg, type, limit));
                    _log.LogWarning("ALARM {Type} on {Tag}: value {Value} limit {Limit}",
                        type, cfg.TagKey, r.Value, limit);
                }
            }
            else
            {
                st.OutsideSince = null;
                var canClear = clearWhen ?? true;      // quality alarms clear immediately
                if (st.Active && canClear)
                {
                    st.Active = false;
                    clear.Add(key);
                    _log.LogInformation("ALARM CLEARED {Type} on {Tag}", type, cfg.TagKey);
                }
            }
        }
    }

    private static AlarmHistory BuildRow(TagReading r, AlarmConfiguration cfg, LimitType type, double? limit)
    {
        var msg = type == LimitType.Bit && !string.IsNullOrWhiteSpace(cfg.MessageText)
            ? cfg.MessageText!
            : cfg.MessageTemplate
            .Replace("{tag}", r.TagName)
            .Replace("{value}", r.Value?.ToString() ?? "null")
            .Replace("{limit}", limit?.ToString() ?? "n/a")
            .Replace("{type}", type.ToString());

        // Critical limits get a severity bump over the configured base priority.
        var priority = type is LimitType.HighHigh or LimitType.LowLow
            ? Math.Min(16, cfg.Priority + 4) : cfg.Priority;

        return new AlarmHistory
        {
            Machine = r.Machine,
            TagName = r.TagName,
            AlarmClass = cfg.AlarmClass,
            Message = msg,
            State = type == LimitType.Bit ? (cfg.AlarmNumber ?? cfg.BitNumber) : (int)type + 1,
            Priority = priority,
            RaisedUtc = r.SourceTimestamp,
            CreatedAtUtc = DateTimeOffset.UtcNow,
            CreatedBy = "AlarmEvaluator"
        };
    }

    /// <summary>True if any alarm is currently active for the tag (used by the UI/health surface).</summary>
    public bool HasActiveAlarm(string tagKey) =>
        _state.Any(kv => kv.Key.StartsWith(tagKey + "|", StringComparison.OrdinalIgnoreCase) && kv.Value.Active);
}
