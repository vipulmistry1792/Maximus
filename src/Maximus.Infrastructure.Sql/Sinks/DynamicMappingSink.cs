using System.Collections.Concurrent;
using System.Data;
using System.Globalization;
using System.Data.Common;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Maximus.Core.Abstractions;
using Maximus.Core.Domain;
using Maximus.Core.Domain.Entities;
using Maximus.Core.Enums;
using Maximus.Infrastructure.Sql.Context;

namespace Maximus.Infrastructure.Sql.Sinks;

/// <summary>
/// The configuration-driven write path: takes each batch of readings and writes the mapped
/// values into whatever target table/column the operator configured in the ConfigUI
/// (<see cref="TagWriteMapping"/>) — as an INSERT, UPDATE or UPSERT. This is the managed
/// replacement for the hand-written WinCC SQL_INSERT / batch-report VBScript.
///
/// ============================================================================
///  REVISION 2026-07-23 — SILENT BATCH-RECORD LOSS
/// ============================================================================
/// Five defects in this class could each drop a GMP batch record with no exception and
/// no error in the log. All five are fixed here; each fix is marked FIX-1 … FIX-5.
///
/// FIX-1  EDGE SWALLOWED INSIDE ONE FLUSH BATCH.
///        ShouldFire used batch.LastOrDefault(trigger tag) and compared it with the
///        remembered level. A flush batch is up to BatchSize readings or
///        BatchFlushIntervalMs of wall time (500 / 2000 ms live), while the DA group
///        polls at 1000 ms and the post-action resets the very same trigger tag to 0
///        milliseconds after the insert. So one batch routinely carries BOTH the 0->1
///        pulse and the 1->0 reset. LastOrDefault saw the 0, concluded "not true",
///        and the whole batch record was never written — silently. The trigger is now
///        replayed IN ORDER across the batch and a rising edge ANYWHERE in the sequence
///        fires the write, with the final observed level carried forward.
///
/// FIX-2  EDGE CONSUMED BEFORE THE WRITE SUCCEEDED.
///        ShouldFire mutated _lastTrigger and only then did the caller attempt the
///        INSERT. When the INSERT threw, the exception propagated to Polly, Polly
///        re-invoked WriteBatchAsync with the SAME batch, ShouldFire now saw
///        prev == true, returned false, and the retry quietly wrote nothing. Polly then
///        reported success, so durableFailed stayed false and store-and-forward never
///        engaged: the record was lost with only a single "Mapping write failed" line
///        as evidence. Trigger state is now COMMITTED ONLY AFTER a successful write, so
///        a retry re-detects the edge.
///
/// FIX-3  TRIGGER STATE SHARED BETWEEN ROW GROUPS.
///        _lastTrigger was keyed by the bare trigger tag name. Two row groups sharing a
///        trigger tag meant the first group enumerated consumed the edge and every later
///        group saw prev == true and was skipped. Keyed by "{table}|{rowGroup}#{tag}" now.
///
/// FIX-4  IDEMPOTENCY GUARD DEGRADED TO A NON-UNIQUE KEY.
///        The guard filtered its configured key columns with cols.ContainsKey(c) and ran
///        with whatever survived. When LotNo/ChargeNo failed to resolve — which the
///        22-07 log shows happening repeatedly — "BatchId,LotNo,ChargeNo" collapsed to
///        "BatchId" alone. BatchId is reused for every lot of the day, so the guard found
///        the first row of the day and skipped EVERY later batch, returning success:
///        post-actions ran, the PLC trigger was reset, and the batch was acknowledged and
///        gone. The guard is now all-or-nothing: if any configured column is unavailable
///        the guard is ABANDONED and the INSERT proceeds. A duplicate row is visible and
///        correctable; a missing batch record is a data-integrity deviation.
///
/// FIX-5  CONCURRENT ENTRY CORRUPTED THE SHARED STATE.
///        This sink is a singleton and QueueWriterHostedService runs WriterParallelism
///        consumer loops (2 live, 4 in the Production profile), so WriteBatchAsync was
///        entered concurrently. _accum / _stringLast / _lastTrigger are ConcurrentDictionary
///        so they never corrupted, but "read prev, decide, write prev" is not atomic:
///        two threads could both see prev == false and both fire, or one could latch the
///        edge the other needed. The whole method is now serialised.
///
/// Behaviour (unchanged):
///   • Mappings sharing (TargetTable, RowGroup) are combined into ONE row.
///   • Aggregates (Last/Min/Max/Avg/First/Count) accumulate per tag between triggers.
///   • Triggers: OnChange, OnInterval, OnTrigger/OnBatchEnd. Aggregates reset after a write.
///   • Scale/Offset and FormatString are applied before the write; GoodQualityOnly filters.
///
/// SECURITY: table and column names cannot be parameterised in SQL, so every identifier from
/// configuration is validated against a strict allow-list pattern and quoted for the active
/// provider. All VALUES are passed as bound parameters — never string-concatenated.
/// </summary>
public sealed class DynamicMappingSink : ITagDataSink, IReplayExcludedSink
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfigurationStore _config;
    private readonly ILogger<DynamicMappingSink> _log;
    private readonly ITagWriter? _tagWriter;

    /// <summary>
    /// Raises the plant-side (WinCC tag) and database-side (AlarmHistory) alerts when a batch
    /// record cannot be written.
    /// </summary>
    private readonly IWriteFailureNotifier? _failures;

    /// <summary>
    /// FIX-5. Serialises WriteBatchAsync. The sink is a singleton and the queue writer runs
    /// WriterParallelism consumer loops against it; the trigger-edge decision is a
    /// read-modify-write over shared state and must not interleave.
    /// </summary>
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>
    /// Per-tag aggregation window between two trigger fires.
    /// Holds count, sum, min, max, first and last so a mapping can project any of them into a
    /// batch column without re-reading history.
    /// </summary>
    private sealed class Accum
    {
        public int Count;
        public double Sum;
        public double? Min;
        public double? Max;
        public double? First;
        public double? Last;

        public void Add(double v)
        {
            Count++;
            Sum += v;
            Min = Min is { } lo ? Math.Min(lo, v) : v;
            Max = Max is { } hi ? Math.Max(hi, v) : v;
            First ??= v;
            Last = v;
        }

        /// <summary>
        /// Restarts the window WITHOUT discarding the current value.
        ///
        /// <para><b>Clearing outright was wrong against OPC DA.</b> The DA client publishes only
        /// on change, so a stable process value sends nothing between two batch triggers. The tag
        /// was emptied at the end of batch N and was still empty at the end of batch N+1, and the
        /// column silently vanished from the record. Observed live on 22-07: <c>Batch_Data_Prod</c>
        /// wrote 58 columns at 06:26 and 26 columns at 06:31, with 32 "No value found" warnings in
        /// between — a batch record that looks complete and is missing thirty-two GMP values.</para>
        ///
        /// <para>Carrying the last value forward is also the correct aggregation semantic: at the
        /// instant a batch starts, the min, max, average and first of a tag ARE its current value.</para>
        /// </summary>
        public void Reset()
        {
            var carry = Last;

            Count = 0; Sum = 0; Min = null; Max = null; First = null;

            if (carry is { } v)
            {
                Count = 1; Sum = v; Min = v; Max = v; First = v; Last = v;
            }
            else
            {
                Last = null;    // never had a value — nothing to carry
            }
        }
        /// <summary>Produces a value copy for use as a per-edge snapshot seed.</summary>
        public Accum Clone() => new Accum { Count = Count, Sum = Sum, Min = Min, Max = Max, First = First, Last = Last };
        /// <summary>The aggregate named by a mapping's aggregation column.</summary>
        public double? Value(string? agg) => (agg ?? "last").Trim().ToLowerInvariant() switch
        {
            "avg" or "average" or "mean" => Count > 0 ? Sum / Count : null,
            "min" or "minimum" => Min,
            "max" or "maximum" => Max,
            "first" => First,
            "sum" or "total" => Count > 0 ? Sum : null,
            "count" => Count,
            _ => Last,
        };
    }
    /// <summary>
    /// Per-tag accumulator state captured at a single rising edge of a trigger tag.
    ///
    /// <para>The shared-mailbox pattern writes the same six accumulator tags (SummaryAvg,
    /// SummaryDevice, …) for each logical event, then pulses the trigger 0→1 between events.
    /// Without per-edge snapshots the global <see cref="_accum"/> already holds the clobbered
    /// final state of every branch by the time groups are evaluated, so the first branch's row
    /// receives the last branch's values. Each <see cref="EdgeSnapshot"/> holds a clone of the
    /// local accumulator state taken at the instant the rising edge fired, before subsequent
    /// branches can overwrite anything.</para>
    /// </summary>
    private sealed class EdgeSnapshot
    {
        public DateTimeOffset Timestamp { get; }
        /// <summary>Cloned per-bare-tag-name Accum at the instant of the rising edge.</summary>
        public Dictionary<string, Accum> NumericByTag { get; } = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>Last string value per bare tag name at the instant of the rising edge.</summary>
        public Dictionary<string, string?> StringByTag { get; } = new(StringComparer.OrdinalIgnoreCase);
        public EdgeSnapshot(DateTimeOffset ts) => Timestamp = ts;
    }
    private readonly ConcurrentDictionary<string, Accum> _accum = new();
    private readonly ConcurrentDictionary<string, string?> _stringLast = new();  // key tags (e.g. BatchId)
    //private readonly ConcurrentDictionary<string, DateTimeOffset> _lastIntervalWrite = new();
    private readonly ConcurrentDictionary<string, DateTimeOffset> _nextIntervalDue = new();
    /// <summary>
    /// FIX-3. Last observed level of each trigger, keyed by "{TargetTable}|{RowGroup}#{tagName}"
    /// so two row groups watching the same PLC tag each keep their own edge state.
    /// Written ONLY after a successful (or deliberately skipped) write — see FIX-2.
    /// </summary>
    private readonly ConcurrentDictionary<string, bool> _lastTrigger = new();
    private readonly ConcurrentDictionary<string, string?> _lastTriggerRaw = new();
    private readonly ConcurrentDictionary<string, DateTimeOffset> _dwellStart = new();
    private readonly ConcurrentDictionary<string, DateTimeOffset> _lastFiredUtc = new();
    private readonly ConcurrentDictionary<string, TriggerDiagnosticSnapshot> _diagnostics = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<TriggerDiagnosticSnapshot> GetTriggerDiagnostics()
        => _diagnostics.Values
            .OrderBy(d => d.TargetTable, StringComparer.OrdinalIgnoreCase)
            .ThenBy(d => d.GroupKey, StringComparer.OrdinalIgnoreCase)
            .ToList();

    /// <summary>table -> (column -> SQL type). Cached once; used to coerce values correctly.</summary>
    private readonly ConcurrentDictionary<string, Dictionary<string, string>> _schema = new(StringComparer.OrdinalIgnoreCase);

    // Identifiers must be plain SQL names — blocks injection through configuration.
    private static readonly Regex SafeIdent = new(@"^[A-Za-z_][A-Za-z0-9_#$]{0,127}$", RegexOptions.Compiled);

    /// <summary>
    /// Adapter onto <see cref="WinCcTimeParsing"/>, which owns the format table.
    /// </summary>
    private static bool TryParseWinCc(string? raw, out DateTime value, out bool isDuration)
        => WinCcTimeParsing.TryParse(raw, out value, out _, out isDuration);

    public string Name => "SqlDynamicMappingSink";   // contains "Sql" -> durable (store-and-forward on failure)

    public DynamicMappingSink(IServiceScopeFactory scopeFactory, IConfigurationStore config,
        ILogger<DynamicMappingSink> log, ITagWriter? tagWriter = null,
        IWriteFailureNotifier? failures = null)
    {
        _scopeFactory = scopeFactory; _config = config; _log = log;
        _tagWriter = tagWriter; _failures = failures;
    }

    /// <summary>
    /// The outcome of evaluating a row group's trigger against one flush batch.
    /// <paramref name="Fired"/> says whether to write. <paramref name="StateKey"/> /
    /// <paramref name="NewState"/> carry the level to remember, which the caller commits
    /// ONLY once the write has succeeded (FIX-2).
    /// </summary>
    //private readonly record struct TriggerEval(
    //    bool Fired, string Reason, string? StateKey, bool NewState);
    private readonly record struct TriggerEval(
        bool Fired,
        string Reason,
        string? StateKey,
        bool NewState,
        DateTimeOffset? ScheduledTime);
    public async Task WriteBatchAsync(IReadOnlyList<TagReading> batch, CancellationToken ct)
    {
        // FIX-5: one writer at a time through the trigger/accumulator state machine.
        await _gate.WaitAsync(ct);
        try
        {
            await WriteBatchCoreAsync(batch, ct);
        }
        finally
        {
            _gate.Release();
        }
    }
    private async Task WriteBatchCoreAsync(IReadOnlyList<TagReading> batch, CancellationToken ct)
    {
        var mappings = await _config.GetWriteMappingsAsync(ct);
        if (mappings.Count == 0) return;

        // Materialise once; used in the snapshot pass and the evaluation pass.
        var groups = mappings
            .GroupBy(m => (m.TargetTable, m.RowGroup ?? m.TagKey))
            .ToList();

        // ── Option B: snapshot pre-batch accumulator state for OnTrigger / OnChange groups ───
        //
        // FindEdgeSnapshots / FindChangeSnapshots replay the batch with a LOCAL accumulator seeded
        // from this snapshot so each edge or value change captures only the values written up to
        // that instant (preserving intra-batch history instead of clobbering to the final value).
        var preBatchNumeric = new Dictionary<string, Accum>(StringComparer.OrdinalIgnoreCase);
        var preBatchString = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        foreach (var g in groups)
        {
            var lead0 = g.First();
            var trig0 = (lead0.Trigger ?? "OnChange").ToLowerInvariant();
            if (trig0 is not "ontrigger" and not "onbatchend" and not "onchange") continue;

            foreach (var m in g)
            {
                var tn = TagName(m.TagKey);
                if (string.IsNullOrWhiteSpace(tn)) continue;
                if (!preBatchNumeric.ContainsKey(tn) && _accum.TryGetValue(tn, out var a))
                    preBatchNumeric[tn] = a.Clone();
                if (!preBatchString.ContainsKey(tn) && _stringLast.TryGetValue(tn, out var s))
                    preBatchString[tn] = s;
            }

            if (!string.IsNullOrWhiteSpace(lead0.EnableTagKey))
            {
                var gateTn = TagName(lead0.EnableTagKey);
                if (!preBatchNumeric.ContainsKey(gateTn) && _accum.TryGetValue(gateTn, out var ga))
                    preBatchNumeric[gateTn] = ga.Clone();
                if (!preBatchString.ContainsKey(gateTn) && _stringLast.TryGetValue(gateTn, out var gs))
                    preBatchString[gateTn] = gs;
            }
        }

        // ── Global pre-merge: feeds OnChange/OnInterval groups; also produces carry-forward ────
        foreach (var r in batch)
        {
            _stringLast[r.TagName] = r.Value?.ToString();
            if (r.Value is not string)
            {
                var d = r.AsDouble();
                if (d.HasValue)
                    _accum.GetOrAdd(r.TagName, _ => new Accum()).Add(d.Value);
            }
        }

        //var now = DateTimeOffset.UtcNow;
        var now = DateTimeOffset.Now;
        foreach (var g in groups)
        {
            var members = g.ToList();
            var lead = members[0];
            var groupKey = $"{lead.TargetTable}|{lead.RowGroup ?? lead.TagKey}";
            var trig = (lead.Trigger ?? "OnChange").ToLowerInvariant();

            if (trig is "ontrigger" or "onbatchend")
            {
                // ── Per-edge path (Option B) ──────────────────────────────────────────────────
                var trigTag = TagName(lead.TriggerTagKey ?? "");
                var stateKey = trigTag.Length > 0 ? $"{groupKey}#{trigTag}" : null;
                var edgeMode = string.IsNullOrWhiteSpace(lead.TriggerEdgeMode) ? "Rising" : lead.TriggerEdgeMode.Trim();

                // Startup-edge suppression: if configured and we have never seen this trigger key before,
                // seed the baseline from the first reading in this batch without firing a false edge.
                if (lead.SuppressStartupEdge && stateKey is not null && !_lastTrigger.ContainsKey(stateKey))
                {
                    foreach (var r in batch)
                    {
                        if (!r.TagName.Equals(trigTag, StringComparison.OrdinalIgnoreCase)) continue;
                        _lastTrigger[stateKey] = ToBool(r.Value);
                        _lastTriggerRaw[stateKey] = NormalizeRaw(r.Value);
                        RecordDiagnostic(groupKey, lead, now, false, "startup-edge-suppressed");
                        break;
                    }
                }

                var edges = FindEdgeSnapshots(groupKey, lead, batch, members, preBatchNumeric, preBatchString);

                if (edges.Count == 0)
                {
                    // No matching edge. Record the final observed level/value if the trigger tag appeared
                    // (parity with FIX-1 behaviour — baseline must stay current for the next batch).
                    if (stateKey is not null)
                    {
                        bool seen = false, finalLv = false;
                        string? finalRaw = null;
                        foreach (var r in batch)
                        {
                            if (!r.TagName.Equals(trigTag, StringComparison.OrdinalIgnoreCase)) continue;
                            seen = true;
                            finalLv = ToBool(r.Value);
                            finalRaw = NormalizeRaw(r.Value);
                        }
                        if (seen)
                        {
                            _lastTrigger[stateKey] = finalLv;
                            _lastTriggerRaw[stateKey] = finalRaw;
                        }
                    }
                    RecordDiagnostic(groupKey, lead, now, false, "no-edge");
                    continue;
                }

                if (!CheckTimingAndConditions(lead, groupKey, now, out var gateSkipReason))
                {
                    RecordDiagnostic(groupKey, lead, now, false, gateSkipReason);
                    continue;
                }

                _log.LogInformation(
                    "OnTrigger group [{Group}] ({Mode}): {Count} edge(s) in flush — writing {Count} row(s).",
                    groupKey, edgeMode, edges.Count);

                var aborted = false;
                var wroteAny = false;
                var reasonLabel = $"trigger ({edgeMode.ToLowerInvariant()})";
                foreach (var edge in edges)
                {
                    var outcome = await WriteOneRowAsync(
                        lead, members, groupKey, batch, edge.Timestamp, reasonLabel, ct, edge);
                    if (outcome.Wrote) wroteAny = true;
                    if (outcome.Aborted) { aborted = true; break; }
                }

                if (!aborted)
                {
                    if (wroteAny) _lastFiredUtc[groupKey] = now;
                    RecordDiagnostic(groupKey, lead, now, wroteAny, wroteAny ? "fired" : "empty-row");
                    // FIX-2: commit trigger state only after all writes succeed. If any WriteOneRowAsync
                    // threw, we never reach this line and Polly retries with the edge still armed.
                    // Commit even when individual rows resolved empty so a persistently-unresolved
                    // group does not re-fire on every batch (consume-to-avoid-re-fire pattern).
                    if (stateKey is not null)
                    {
                        var finalLevel = false;
                        string? finalRaw = null;
                        foreach (var r in batch)
                        {
                            if (r.TagName.Equals(trigTag, StringComparison.OrdinalIgnoreCase))
                            {
                                finalLevel = ToBool(r.Value);
                                finalRaw = NormalizeRaw(r.Value);
                            }
                        }
                        _lastTrigger[stateKey] = finalLevel;
                        _lastTriggerRaw[stateKey] = finalRaw;
                    }

                    // Reset global _accum for member tags (carry-forward for next batch).
                    foreach (var m in members)
                        if (_accum.TryGetValue(TagName(m.TagKey), out var a)) a.Reset();
                }
            }
            else if (trig == "onchange")
            {
                // ── Per-change replay path (supports TriggerEdgeMode, multi-tag RowGroup, & multi-change batches) ──
                var edgeMode = string.IsNullOrWhiteSpace(lead.TriggerEdgeMode) ? "AnyChange" : lead.TriggerEdgeMode.Trim();
                var (changes, pendingStates) = FindChangeSnapshots(
                    groupKey, lead, batch, members, preBatchNumeric, preBatchString);

                bool isHeartbeat = false;
                if (changes.Count == 0 && lead.HeartbeatIntervalMs > 0)
                {
                    var lastFired = _lastFiredUtc.GetValueOrDefault(groupKey, DateTimeOffset.MinValue);
                    if ((now - lastFired).TotalMilliseconds >= lead.HeartbeatIntervalMs)
                    {
                        isHeartbeat = true;
                    }
                }

                if (changes.Count == 0 && !isHeartbeat)
                {
                    // No matching change/edge — still advance observed baseline states for next batch.
                    foreach (var kv in pendingStates)
                    {
                        _lastTrigger[kv.Key] = kv.Value.Level;
                        _lastTriggerRaw[kv.Key] = kv.Value.Raw;
                    }
                    RecordDiagnostic(groupKey, lead, now, false, "no-change");
                    continue;
                }

                if (!CheckTimingAndConditions(lead, groupKey, now, out var gateSkipReason))
                {
                    RecordDiagnostic(groupKey, lead, now, false, gateSkipReason);
                    continue;
                }

                if (_log.IsEnabled(LogLevel.Debug))
                {
                    _log.LogDebug(
                        "OnChange group [{Group}] ({Mode}): {Count} change(s) in flush — writing {RowCount} row(s).",
                        groupKey, edgeMode, isHeartbeat ? 1 : changes.Count, isHeartbeat ? 1 : changes.Count);
                }

                var aborted = false;
                var wroteAny = false;
                if (isHeartbeat)
                {
                    var outcome = await WriteOneRowAsync(
                        lead, members, groupKey, batch, now, "change (heartbeat)", ct, snapshot: null);
                    wroteAny = outcome.Wrote;
                    aborted = outcome.Aborted;
                }
                else
                {
                    var reasonLabel = $"change ({edgeMode.ToLowerInvariant()})";
                    foreach (var change in changes)
                    {
                        var outcome = await WriteOneRowAsync(
                            lead, members, groupKey, batch, change.Timestamp, reasonLabel, ct, change);
                        if (outcome.Wrote) wroteAny = true;
                        if (outcome.Aborted) { aborted = true; break; }
                    }
                }

                if (!aborted)
                {
                    if (wroteAny) _lastFiredUtc[groupKey] = now;
                    RecordDiagnostic(groupKey, lead, now, wroteAny, wroteAny ? (isHeartbeat ? "heartbeat" : "fired") : "empty-row");
                    // FIX-2: commit watched tag baselines only after all writes succeed.
                    foreach (var kv in pendingStates)
                    {
                        _lastTrigger[kv.Key] = kv.Value.Level;
                        _lastTriggerRaw[kv.Key] = kv.Value.Raw;
                    }

                    foreach (var m in members)
                        if (_accum.TryGetValue(TagName(m.TagKey), out var a)) a.Reset();
                }
            }
            else
            {
                // ── Single-row path: OnInterval ─────────────────────────────────────────────
                var eval = EvaluateTrigger(lead, groupKey, batch, now);
                if (!eval.Fired)
                {
                    RecordDiagnostic(groupKey, lead, now, false, eval.Reason);
                    continue;
                }

                if (!CheckTimingAndConditions(lead, groupKey, now, out var gateSkipReason))
                {
                    RecordDiagnostic(groupKey, lead, now, false, gateSkipReason);
                    continue;
                }

                var rowNow = eval.ScheduledTime ?? DateTimeOffset.Now;

                var outcome = await WriteOneRowAsync(
                    lead, members, groupKey, batch, rowNow, eval.Reason, ct, snapshot: null);
                // Aborted (unsafe ident) or empty resolution — skip state commits.
                if (outcome.Aborted || !outcome.Wrote)
                {
                    RecordDiagnostic(groupKey, lead, now, false, outcome.Aborted ? "aborted" : "empty-row");
                    continue;
                }

                _lastFiredUtc[groupKey] = now;
                RecordDiagnostic(groupKey, lead, now, true, "fired");

                // FIX-2: commit trigger state after write. For OnChange and OnInterval,
                // eval.StateKey is null so this is a no-op; kept for correctness symmetry.
                if (eval.StateKey is not null)
                    _lastTrigger[eval.StateKey] = eval.NewState;

                foreach (var m in members)
                    if (_accum.TryGetValue(TagName(m.TagKey), out var a)) a.Reset();
                if (trig == "oninterval")
                {
                    var intervalMs = ResolveIntervalMs(lead);

                    var currentDue = _nextIntervalDue.GetValueOrDefault(
                        groupKey,
                        now);

                    var nextDue = currentDue.AddMilliseconds(intervalMs);

                    while (nextDue <= now)
                        nextDue = nextDue.AddMilliseconds(intervalMs);

                    _nextIntervalDue[groupKey] = nextDue;
                }
            }
        }
    }
    private void RecordDiagnostic(string groupKey, TagWriteMapping lead, DateTimeOffset now, bool fired, string reason)
    {
        _diagnostics.AddOrUpdate(
            groupKey,
            _ => new TriggerDiagnosticSnapshot(
                groupKey,
                lead.TargetTable,
                lead.Trigger ?? "OnChange",
                now,
                fired ? now : null,
                fired ? "fired" : reason,
                fired ? 1 : 0,
                fired ? 0 : 1),
            (_, prev) => prev with
            {
                TargetTable = lead.TargetTable,
                Trigger = lead.Trigger ?? "OnChange",
                LastEvaluatedUtc = now,
                LastFiredUtc = fired ? now : prev.LastFiredUtc,
                LastSkipReason = fired ? "fired" : reason,
                FireCount = prev.FireCount + (fired ? 1 : 0),
                SkipCount = prev.SkipCount + (fired ? 0 : 1)
            });
    }

    private bool CheckTimingAndConditions(TagWriteMapping lead, string groupKey, DateTimeOffset now, out string skipReason)
    {
        if (lead.CooldownMs > 0 && _lastFiredUtc.TryGetValue(groupKey, out var lastFired))
        {
            if ((now - lastFired).TotalMilliseconds < lead.CooldownMs)
            {
                skipReason = "cooldown";
                return false;
            }
        }

        if (!EvaluateConditionsGate(lead))
        {
            _dwellStart.TryRemove(groupKey, out _);
            skipReason = "condition-false";
            return false;
        }

        if (lead.DwellMs > 0)
        {
            var started = _dwellStart.GetOrAdd(groupKey, now);
            if ((now - started).TotalMilliseconds < lead.DwellMs)
            {
                skipReason = "dwell-waiting";
                return false;
            }
        }

        skipReason = string.Empty;
        return true;
    }

    private bool EvaluateConditionsGate(TagWriteMapping lead)
    {
        bool hasMulti = !string.IsNullOrWhiteSpace(lead.ConditionsJson);
        List<MappingCondition>? conditions = null;
        if (hasMulti)
        {
            try
            {
                conditions = System.Text.Json.JsonSerializer.Deserialize<List<MappingCondition>>(
                    lead.ConditionsJson!,
                    new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
            catch
            {
                conditions = null;
            }
        }

        // Legacy single-gate check (still honored when ConditionsJson is empty or combined with AND)
        bool legacyOk = true;
        bool hasLegacy = !string.IsNullOrWhiteSpace(lead.EnableTagKey);
        if (hasLegacy)
        {
            var gate = TagName(lead.EnableTagKey!);
            legacyOk = _accum.TryGetValue(gate, out var ga) && IsEnableGateMatched(lead.EnableTagValue, ga.Value("last"));
        }

        if (conditions == null || conditions.Count == 0)
            return legacyOk;

        bool useOr = string.Equals(lead.ConditionLogic, "OR", StringComparison.OrdinalIgnoreCase);
        bool multiResult = !useOr;

        foreach (var cond in conditions)
        {
            if (string.IsNullOrWhiteSpace(cond.TagKey)) continue;
            bool match = EvaluateSingleCondition(cond);
            if (useOr)
            {
                if (match) { multiResult = true; break; }
            }
            else
            {
                if (!match) { multiResult = false; break; }
            }
        }

        return hasLegacy ? (legacyOk && multiResult) : multiResult;
    }

    private bool EvaluateSingleCondition(MappingCondition cond)
    {
        var tn = TagName(cond.TagKey);
        double? numVal = _accum.TryGetValue(tn, out var a) ? a.Value("last") : null;
        _stringLast.TryGetValue(tn, out var strVal);
        if (numVal == null && strVal == null) return false;

        var op = (cond.Operator ?? "==").Trim();
        var rawTarget = (cond.Value ?? "").Trim();

        if (op.Equals("In", StringComparison.OrdinalIgnoreCase) || op.Equals("NotIn", StringComparison.OrdinalIgnoreCase))
        {
            var items = rawTarget.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            bool inSet = false;
            foreach (var it in items)
            {
                if (numVal.HasValue && double.TryParse(it, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var d))
                {
                    if (Math.Abs(numVal.Value - d) < 0.0001) { inSet = true; break; }
                }
                else if (strVal != null && string.Equals(strVal.Trim(), it, StringComparison.OrdinalIgnoreCase))
                {
                    inSet = true; break;
                }
            }
            return op.Equals("In", StringComparison.OrdinalIgnoreCase) ? inSet : !inSet;
        }

        if (numVal.HasValue && double.TryParse(rawTarget, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var targetNum))
        {
            if (op.Equals("Between", StringComparison.OrdinalIgnoreCase) &&
                double.TryParse((cond.Value2 ?? "").Trim(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var targetNum2))
            {
                var low = Math.Min(targetNum, targetNum2);
                var high = Math.Max(targetNum, targetNum2);
                return numVal.Value >= low && numVal.Value <= high;
            }

            return op switch
            {
                "==" or "=" => Math.Abs(numVal.Value - targetNum) < 0.0001,
                "!=" or "<>" => Math.Abs(numVal.Value - targetNum) >= 0.0001,
                ">" => numVal.Value > targetNum,
                ">=" => numVal.Value >= targetNum,
                "<" => numVal.Value < targetNum,
                "<=" => numVal.Value <= targetNum,
                _ => false
            };
        }

        var actualStr = (strVal ?? numVal?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "").Trim();
        return op switch
        {
            "==" or "=" => string.Equals(actualStr, rawTarget, StringComparison.OrdinalIgnoreCase),
            "!=" or "<>" => !string.Equals(actualStr, rawTarget, StringComparison.OrdinalIgnoreCase),
            _ => false
        };
    }

    private readonly record struct RowOutcome(
    bool Wrote,     // row written (or idempotency-skipped) — caller should commit state
    bool Aborted);  // unsafe-ident rejection — caller should stop further edges for this group

    /// <summary>
    /// Resolves column values and writes one row. Handles failure notification, post-actions,
    /// and recovery notification. Does NOT touch <see cref="_lastTrigger"/>, <see cref="_accum"/>,
    /// or <see cref="_lastIntervalWrite"/> — those are the caller's responsibility so they can be
    /// committed at the right moment (after ALL per-edge rows, not after each one).
    /// </summary>
    private async Task<RowOutcome> WriteOneRowAsync(
        TagWriteMapping lead,
        IReadOnlyList<TagWriteMapping> members,
        string groupKey,
        IReadOnlyList<TagReading> batch,
        DateTimeOffset rowNow,
        string evalReason,
        CancellationToken ct,
        EdgeSnapshot? snapshot)
    {
        var cols = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        var unresolved = new List<string>();

        foreach (var m in members)
        {
            if (!TryResolveValue(m, batch, rowNow, out var value, snapshot))
            {
                unresolved.Add(m.TargetColumn);
                _log.LogWarning(
                    "No value found. TagKey={TagKey}, TargetColumn={TargetColumn}, Trigger={Trigger}",
                    m.TagKey, m.TargetColumn, m.TriggerTagKey);
                continue;
            }

            if (!SafeIdent.IsMatch(m.TargetColumn))
            {
                _log.LogError("Rejected unsafe column name '{Col}' in mapping {Id}", m.TargetColumn, m.Id);
                continue;
            }

            if (_log.IsEnabled(LogLevel.Debug))
                _log.LogDebug("Resolved value. TagKey={TagKey}, TargetColumn={TargetColumn}, Value={Value}",
                    m.TagKey, m.TargetColumn, value);

            cols[m.TargetColumn] = value;
        }

        if (cols.Count == 0)
        {
            await NotifyFailureAsync(lead, "Resolve", WriteFailureReasonCodes.NoValuesResolved,
                $"the {evalReason} trigger fired but none of the {members.Count} mapped column(s) had a " +
                "usable value (tags missing, not yet acquired, or bad quality)", ct);
            // DEADLOCK FIX: post-action must still run to reset the handshake tag even when nothing
            // resolved, otherwise the trigger tag stays at 1 and blocks all future VBS branches.
            await RunPostActionsAsync(lead, ct);
            return new RowOutcome(false, false);
        }

        if (cols.Count < members.Count * 0.8)
        {
            await NotifyFailureAsync(lead, "Resolve", WriteFailureReasonCodes.NoValuesResolved,
                $"only {cols.Count} of {members.Count} mapped columns resolved — the stored record is " +
                "incomplete. Missing: " + string.Join(", ", unresolved.Take(40)), ct);
        }

        if (!SafeIdent.IsMatch(lead.TargetTable))
        {
            _log.LogError("Rejected unsafe table name '{Table}'", lead.TargetTable);
            await NotifyFailureAsync(lead, "Resolve", WriteFailureReasonCodes.UnsafeIdentifier,
                $"the configured table name '{lead.TargetTable}' is not a valid SQL identifier and was rejected", ct);
            return new RowOutcome(false, true);   // Aborted — caller should stop this group
        }

        try
        {
            await ExecuteWriteAsync(lead, cols, ct);
            _log.LogInformation("Mapping wrote {Op} {Table} ({Cols} cols, trigger {Reason})",
                lead.Operation, lead.TargetTable, cols.Count, evalReason);
        }
        catch (Exception ex)
        {
            _log.LogError(ex,
                "Mapping write failed for {Table} [{Group}]. Trigger edge NOT consumed; retry will re-attempt.",
                lead.TargetTable, lead.RowGroup);
            await NotifyFailureAsync(lead, lead.Operation, ReasonCodeFor(ex), ex.Message, ct);
            throw;   // FIX-2: rethrow — trigger state must not be committed until write succeeds
        }

        if (_failures is not null)
            await _failures.NotifyRecoveryAsync(lead.TargetTable, lead.RowGroup, ct);

        await RunPostActionsAsync(lead, ct);
        return new RowOutcome(true, false);
    }
    /// <summary>
    /// Executes the configured post-write actions for this (table, rowGroup) in Order —
    /// writing values back to the PLC through ITagWriter. Failures are logged but do NOT
    /// roll back the insert: the data is safely stored, and the watchdog/operator will see
    /// the un-reset trigger.
    /// </summary>
    private async Task RunPostActionsAsync(TagWriteMapping lead, CancellationToken ct)
    {
        if (_tagWriter is null) return;

        var actions = (await _config.GetPostActionsAsync(ct))
            .Where(a => a.TargetTable.Equals(lead.TargetTable, StringComparison.OrdinalIgnoreCase)
                     && string.Equals(a.RowGroup ?? "", lead.RowGroup ?? "", StringComparison.OrdinalIgnoreCase))
            .OrderBy(a => a.Order)
            .ToList();

        foreach (var a in actions)
        {
            try
            {
                object value = a.ValueType.ToLowerInvariant() switch
                {
                    "bool" => bool.TryParse(a.Value, out var b) ? b : a.Value == "1",
                    "double" => double.Parse(a.Value, CultureInfo.InvariantCulture),
                    "string" => a.Value,
                    _ => int.Parse(a.Value, CultureInfo.InvariantCulture)
                };
                await _tagWriter.WriteAsync(a.TagKey, value, ct);
                _log.LogInformation("Post-action '{Name}': wrote {Value} to {Tag}", a.Name, a.Value, a.TagKey);
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Post-action '{Name}' failed writing {Tag}. The row IS stored; " +
                                  "the trigger tag may not have been reset.", a.Name, a.TagKey);

                await NotifyFailureAsync(lead, "PostAction", WriteFailureReasonCodes.PostActionFailed,
                    $"the row was stored but the handshake write of '{a.Value}' to {a.TagKey} " +
                    $"failed ({ex.Message}) — the PLC trigger may not have been reset", ct);
            }
        }
    }

    /// <summary>
    /// Routes a failure to <see cref="IWriteFailureNotifier"/>. Swallows everything: the
    /// caller is already on a failure path and must not be derailed by the alerting itself.
    /// </summary>
    private async Task NotifyFailureAsync(TagWriteMapping lead, string operation, int reasonCode,
        string reason, CancellationToken ct)
    {
        if (_failures is null) return;
        try
        {
            await _failures.NotifyFailureAsync(new WriteFailureContext(
                lead.TargetTable, lead.RowGroup, operation, CurrentBatchId(lead), reason, reasonCode), ct);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Write-failure notification itself failed for {Table}.", lead.TargetTable);
        }
    }

    /// <summary>Classifies the exception so a numeric fault tag can carry a meaningful code.</summary>
    private static int ReasonCodeFor(Exception ex) => ex switch
    {
        InvalidOperationException when ex.Message.Contains("matched no row", StringComparison.OrdinalIgnoreCase)
            => WriteFailureReasonCodes.NoRowMatched,
        InvalidOperationException when ex.Message.Contains("has no value yet", StringComparison.OrdinalIgnoreCase)
            => WriteFailureReasonCodes.KeyUnavailable,
        _ => WriteFailureReasonCodes.SqlWriteFailed
    };

    /// <summary>Best-effort batch identity for the alert message.</summary>
    private string? CurrentBatchId(TagWriteMapping lead)
    {
        var candidates = new List<string>();

        var firstKeyTag = (lead.KeyTagKey ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(firstKeyTag)) candidates.Add(firstKeyTag!);

        candidates.Add("MFIC.BatchID");
        candidates.Add("BatchID");
        candidates.Add("BatchId");

        foreach (var candidate in candidates)
        {
            var tn = TagName(candidate);
            if (_stringLast.TryGetValue(tn, out var s) && !string.IsNullOrWhiteSpace(s))
                return s;
            if (_accum.TryGetValue(tn, out var a))
            {
                var v = a.Value("last");
                if (v is not null) return v.Value.ToString(CultureInfo.InvariantCulture);
            }
        }
        return null;
    }

    /// <summary>TagKey is "Device.Tag"; readings carry the bare tag name.</summary>
    //private static string TagName(string tagKey)
    //{
    //    var i = tagKey.LastIndexOf('.');
    //    return i >= 0 ? tagKey[(i + 1)..] : tagKey;
    //}
    private static string TagName(string? tagKey)
    {
        if (string.IsNullOrWhiteSpace(tagKey))
            return string.Empty;

        var i = tagKey.LastIndexOf('.');
        return i >= 0 ? tagKey[(i + 1)..] : tagKey;
    }
    /// <summary>
    /// Decides whether this row group fires for this flush batch.
    ///
    /// <para><b>FIX-1.</b> For OnTrigger/OnBatchEnd the trigger tag's readings are replayed IN
    /// ORDER and a rising edge ANYWHERE in the sequence fires the write. The previous
    /// implementation looked only at the LAST reading of the tag in the batch, which lost the
    /// pulse whenever a single flush carried both the 0->1 from the PLC and the 1->0 written
    /// back by the post-action handshake — the normal case at BatchFlushIntervalMs = 2000 with
    /// a 1000 ms DA poll. That is the dominant cause of randomly missing batch records.</para>
    ///
    /// <para><b>FIX-2.</b> This method is now PURE with respect to <see cref="_lastTrigger"/>:
    /// it reports the level to remember but does not store it. The caller stores it only after
    /// the row has actually been written, so a failed write leaves the edge armed for the
    /// dispatcher's retry instead of silently swallowing it.</para>
    ///
    /// <para><b>FIX-3.</b> The state key includes the row group, so groups sharing a trigger tag
    /// no longer steal each other's edges.</para>
    /// </summary>
    private TriggerEval EvaluateTrigger(TagWriteMapping m, string groupKey,
        IReadOnlyList<TagReading> batch, DateTimeOffset now)
    {
        switch ((m.Trigger ?? "OnChange").ToLowerInvariant())
        {
            //case "oninterval":
            //    {
            //        var last = _lastIntervalWrite.GetValueOrDefault(groupKey, DateTimeOffset.MinValue);
            //        var due = (now - last).TotalMilliseconds >= ResolveIntervalMs(m);
            //        return new TriggerEval(due, "interval", null, false);
            //    }
            case "oninterval":
                {
                    var intervalMs = ResolveIntervalMs(m);

                    if (intervalMs <= 0)
                        return new TriggerEval(
                                                false,
                                                "interval-gated-off",
                                                null,
                                                false,
                                                null);

                    // ---------------------------------------------------------
                    // Interval gate
                    // Example:
                    //   EnableTagKey   = CCS720_S7.Current_state
                    //   EnableTagValue = 2
                    //
                    // Only state == 2 allows logging.
                    // ---------------------------------------------------------
                    if (!string.IsNullOrWhiteSpace(m.EnableTagKey))
                    {
                        var gate = TagName(m.EnableTagKey);

                        if (!_accum.TryGetValue(gate, out var ga))
                        {
                            _nextIntervalDue.TryRemove(groupKey, out _);

                            return new TriggerEval(
                                false,
                                "interval-gated-no-state",
                                null,
                                false,
                                null);
                        }

                        var state = ga.Value("last");

                        if (!IsEnableGateMatched(m.EnableTagValue, state))
                        {
                            // State is not the required value.
                            // Completely stop/reset the interval schedule.
                            _nextIntervalDue.TryRemove(groupKey, out _);

                            return new TriggerEval(
                                false,
                                "interval-gated-off",
                                null,
                                false,
                                null);
                        }
                    }

                    // ---------------------------------------------------------
                    // Gate has just become active.
                    // Start the first interval from NOW.
                    //
                    // Example:
                    // Current_state becomes 2 at 12:00:05
                    // Cycle time = 60 sec
                    //
                    // First write = 12:01:05
                    // ---------------------------------------------------------
                    var due = _nextIntervalDue.GetOrAdd(
                        groupKey,
                        now.AddMilliseconds(intervalMs));

                    if (now < due)
                    {
                        return new TriggerEval(
                            false,
                            "interval-waiting",
                            null,
                            false,
                            null);
                    }

                    return new TriggerEval(
                        true,
                        "interval",
                        null,
                        false,
                        due);
                }
            case "ontrigger":
            case "onbatchend":
                {
                    var trigTag = TagName(m.TriggerTagKey ?? "");
                    if (trigTag.Length == 0)
                        return new TriggerEval(
                                            false,
                                            "interval-gated-no-state",
                                            null,
                                            false,
                                            null);

                    var stateKey = $"{groupKey}#{trigTag}";
                    var edgeMode = string.IsNullOrWhiteSpace(m.TriggerEdgeMode) ? "Rising" : m.TriggerEdgeMode.Trim();
                    var level = _lastTrigger.GetValueOrDefault(stateKey, false);
                    var hasRawBaseline = _lastTriggerRaw.TryGetValue(stateKey, out var rawVal);
                    var fired = false;
                    var sawAny = false;

                    // Ordered replay: catch the edge even when a reset lands in the same batch.
                    foreach (var r in batch)
                    {
                        if (!r.TagName.Equals(trigTag, StringComparison.OrdinalIgnoreCase)) continue;

                        sawAny = true;
                        var v = ToBool(r.Value);
                        var currRaw = NormalizeRaw(r.Value);
                        if (IsEdgeMatched(edgeMode, level, v, rawVal, currRaw, hasRawBaseline))
                            fired = true;
                        level = v;
                        rawVal = currRaw;
                        hasRawBaseline = true;
                    }

                    if (!sawAny)
                        return new TriggerEval(
                                                false,
                                                "interval-gated-off",
                                                null,
                                                false,
                                                null);

                    if (fired && _log.IsEnabled(LogLevel.Debug))
                    {
                        _log.LogDebug("Edge ({Mode}) on {Tag} for {Group}; final level in this batch = {Level}.",
                            edgeMode, trigTag, groupKey, level);
                    }

                    // When no edge fired we can safely record the observed level right away — there is
                    // no pending write whose failure we would have to survive.
                    if (!fired)
                    {
                        _lastTrigger[stateKey] = level;
                        _lastTriggerRaw[stateKey] = rawVal;
                        return new TriggerEval(
                                            false,
                                            "interval-gated-off",
                                            null,
                                            false,
                                            null);
                    }

                    return new TriggerEval(
                        true,
                        "trigger (edge)",
                        stateKey,
                        level,
                        null);
                }

            default:   // OnChange
                {
                    //var tn = TagName(m.TagKey);
                    if (string.IsNullOrWhiteSpace(m.TagKey))
                    {
                        _log.LogError(
                            "Mapping {Id} has NULL TagKey. Table={Table}, Column={Column}, SourceType={SourceType}",
                            m.Id,
                            m.TargetTable,
                            m.TargetColumn,
                            m.SourceType);

                        return new TriggerEval(
                                             false,
                                             "interval-gated-off",
                                             null,
                                             false,
                                             null);
                    }

                    var tn = TagName(m.TagKey);
                    var any = batch.Any(r => r.TagName.Equals(tn, StringComparison.OrdinalIgnoreCase));
                    return new TriggerEval(
                        any,
                        "change",
                        null,
                        false,
                        null);
                }
        }
    }
    /// <summary>
    /// Replays <paramref name="batch"/> in chronological order with a LOCAL per-tag accumulator
    /// seeded from the pre-batch state (captured before <see cref="_accum"/> merged the full batch)
    /// and returns one <see cref="EdgeSnapshot"/> for each rising edge of the trigger tag.
    ///
    /// <para><b>Why a local accumulator.</b> By the time <see cref="WriteBatchCoreAsync"/> evaluates
    /// groups, the global <see cref="_accum"/> already holds the final merged state of every reading
    /// in the batch. In the shared-mailbox pattern (60+ VBS branches, each writing SummaryAvg /
    /// SummaryDevice / … and then pulsing the trigger) two events landing in the same 2-second flush
    /// window means the first event's columns resolve to the second event's values. The local
    /// accumulator here tracks only what has been seen UP TO each rising edge, so each snapshot
    /// contains exactly the values that branch wrote.</para>
    ///
    /// <para>Local accumulators are reset (carry-forward) after each edge so the next window starts
    /// from a clean baseline identical to how <see cref="Accum.Reset"/> works globally.</para>
    /// </summary>
    ///
    private static double? ToDouble(object? value)
    {
        if (value is null)
            return null;

        if (value is double d)
            return d;

        if (value is float f)
            return f;

        if (value is int i)
            return i;

        if (value is long l)
            return l;

        if (double.TryParse(
            value.ToString(),
            System.Globalization.NumberStyles.Any,
            System.Globalization.CultureInfo.InvariantCulture,
            out var result))
        {
            return result;
        }

        return null;
    }
    private static (Dictionary<string, Accum> Numeric, Dictionary<string, string?> Strings, HashSet<string> MemberTags)
        SeedLocalState(
            IReadOnlyList<TagWriteMapping> members,
            IReadOnlyDictionary<string, Accum> preBatchNumeric,
            IReadOnlyDictionary<string, string?> preBatchString)
    {
        var memberTags = new HashSet<string>(
            members.Where(m => !string.IsNullOrWhiteSpace(m.TagKey))
                   .Select(m => TagName(m.TagKey)),
            StringComparer.OrdinalIgnoreCase);

        var localNumeric = new Dictionary<string, Accum>(StringComparer.OrdinalIgnoreCase);
        var localString = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        foreach (var tn in memberTags)
        {
            if (preBatchNumeric.TryGetValue(tn, out var snap)) localNumeric[tn] = snap.Clone();
            if (preBatchString.TryGetValue(tn, out var s)) localString[tn] = s;
        }

        return (localNumeric, localString, memberTags);
    }

    private static void AdvanceLocalState(
        TagReading reading,
        Dictionary<string, Accum> localNumeric,
        Dictionary<string, string?> localString)
    {
        var tn = reading.TagName;
        localString[tn] = reading.Value?.ToString();
        if (reading.Value is string) return;

        var d = reading.AsDouble();
        if (!d.HasValue) return;

        if (!localNumeric.TryGetValue(tn, out var la))
        {
            la = new Accum();
            localNumeric[tn] = la;
        }
        la.Add(d.Value);
    }

    private static EdgeSnapshot CaptureLocalSnapshot(
        DateTimeOffset timestamp,
        IReadOnlyList<TagWriteMapping> members,
        IReadOnlyDictionary<string, Accum> localNumeric,
        IReadOnlyDictionary<string, string?> localString,
        HashSet<string> memberTags)
    {
        var snap = new EdgeSnapshot(timestamp);
        foreach (var m in members)
        {
            if (string.IsNullOrWhiteSpace(m.TagKey)) continue;
            var mtn = TagName(m.TagKey);
            if (localNumeric.TryGetValue(mtn, out var la)) snap.NumericByTag[mtn] = la.Clone();
            if (localString.TryGetValue(mtn, out var s)) snap.StringByTag[mtn] = s;
        }

        foreach (var mtn in memberTags)
            if (localNumeric.TryGetValue(mtn, out var la)) la.Reset();

        return snap;
    }

    private IReadOnlyList<EdgeSnapshot> FindEdgeSnapshots(
        string groupKey,
        TagWriteMapping lead,
        IReadOnlyList<TagReading> batch,
        IReadOnlyList<TagWriteMapping> members,
        IReadOnlyDictionary<string, Accum> preBatchNumeric,
        IReadOnlyDictionary<string, string?> preBatchString)
    {
        var trigTag = TagName(lead.TriggerTagKey ?? "");
        if (trigTag.Length == 0) return Array.Empty<EdgeSnapshot>();

        var stateKey = $"{groupKey}#{trigTag}";
        var edgeMode = string.IsNullOrWhiteSpace(lead.TriggerEdgeMode) ? "Rising" : lead.TriggerEdgeMode.Trim();
        var level = _lastTrigger.GetValueOrDefault(stateKey, false);
        var hasRawBaseline = _lastTriggerRaw.TryGetValue(stateKey, out var rawVal);

        var (localNumeric, localString, memberTags) = SeedLocalState(members, preBatchNumeric, preBatchString);
        var results = new List<EdgeSnapshot>();

        foreach (var r in batch)
        {
            var tn = r.TagName;
            if (memberTags.Contains(tn))
                AdvanceLocalState(r, localNumeric, localString);

            if (!tn.Equals(trigTag, StringComparison.OrdinalIgnoreCase)) continue;

            var v = ToBool(r.Value);
            var currRaw = NormalizeRaw(r.Value);
            if (IsEdgeMatched(edgeMode, level, v, rawVal, currRaw, hasRawBaseline))
                results.Add(CaptureLocalSnapshot(r.SourceTimestamp, members, localNumeric, localString, memberTags));

            level = v;
            rawVal = currRaw;
            hasRawBaseline = true;
        }

        return results;
    }

    private (IReadOnlyList<EdgeSnapshot> Snapshots, Dictionary<string, (bool Level, string? Raw)> PendingStates) FindChangeSnapshots(
        string groupKey,
        TagWriteMapping lead,
        IReadOnlyList<TagReading> batch,
        IReadOnlyList<TagWriteMapping> members,
        IReadOnlyDictionary<string, Accum> preBatchNumeric,
        IReadOnlyDictionary<string, string?> preBatchString)
    {
        var pendingStates = new Dictionary<string, (bool Level, string? Raw)>(StringComparer.OrdinalIgnoreCase);

        var watchTags = !string.IsNullOrWhiteSpace(lead.TriggerTagKey)
            ? new HashSet<string>(new[] { TagName(lead.TriggerTagKey) }, StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(
                members.Where(m => m.SourceType.Equals("Tag", StringComparison.OrdinalIgnoreCase)
                                && !string.IsNullOrWhiteSpace(m.TagKey))
                       .Select(m => TagName(m.TagKey)),
                StringComparer.OrdinalIgnoreCase);

        if (watchTags.Count == 0)
        {
            _log.LogError(
                "OnChange mapping {Id} has no watchable TagKey or TriggerTagKey. Table={Table}, Column={Column}, SourceType={SourceType}",
                lead.Id, lead.TargetTable, lead.TargetColumn, lead.SourceType);
            return (Array.Empty<EdgeSnapshot>(), pendingStates);
        }

        var goodQualityByTag = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        foreach (var m in members)
        {
            if (!m.SourceType.Equals("Tag", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(m.TagKey))
                continue;
            var mtn = TagName(m.TagKey);
            if (m.GoodQualityOnly)
                goodQualityByTag[mtn] = true;
        }
        if (!string.IsNullOrWhiteSpace(lead.TriggerTagKey) && lead.GoodQualityOnly)
            goodQualityByTag[TagName(lead.TriggerTagKey)] = true;

        var edgeMode = string.IsNullOrWhiteSpace(lead.TriggerEdgeMode) ? "AnyChange" : lead.TriggerEdgeMode.Trim();
        var watchState = new Dictionary<string, (bool Level, string? Raw, bool HasBaseline)>(StringComparer.OrdinalIgnoreCase);
        foreach (var wt in watchTags)
        {
            var stateKey = $"{groupKey}#{wt}";
            var lv = _lastTrigger.GetValueOrDefault(stateKey, false);
            var hasBase = _lastTriggerRaw.TryGetValue(stateKey, out var rv);
            watchState[wt] = (lv, rv, hasBase);
        }

        var (localNumeric, localString, memberTags) = SeedLocalState(members, preBatchNumeric, preBatchString);
        var results = new List<EdgeSnapshot>();

        var hasGate = !string.IsNullOrWhiteSpace(lead.EnableTagKey);
        var gateTag = hasGate ? TagName(lead.EnableTagKey) : string.Empty;
        object? gateValue = null;
        if (hasGate)
        {
            if (preBatchNumeric.TryGetValue(gateTag, out var preGateNum))
                gateValue = preGateNum.Value("last");
            else if (preBatchString.TryGetValue(gateTag, out var preGateStr))
                gateValue = preGateStr;
        }
        bool IsGateOpen() => !hasGate || IsEnableGateMatched(lead.EnableTagValue, gateValue);

        bool hasPending = false;
        DateTimeOffset pendingTs = default;
        var pendingTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void FlushPending()
        {
            if (!hasPending) return;
            results.Add(CaptureLocalSnapshot(pendingTs, members, localNumeric, localString, memberTags));
            hasPending = false;
            pendingTags.Clear();
        }

        foreach (var r in batch)
        {
            var tn = r.TagName;
            var isMember = memberTags.Contains(tn);
            var isWatched = watchTags.Contains(tn);
            var isGate = hasGate && tn.Equals(gateTag, StringComparison.OrdinalIgnoreCase);
            if (!isMember && !isWatched && !isGate) continue;

            var reqGood = (goodQualityByTag.TryGetValue(tn, out var mg) && mg) || (isGate && lead.GoodQualityOnly);
            if (reqGood && r.Quality != Quality.Good)
            {
                if (isGate)
                {
                    FlushPending();
                    gateValue = null;
                }
                continue;
            }

            // If we already have pending changes from an earlier timestamp or this same tag
            // changed earlier in the current timestamp frame, emit that snapshot BEFORE mutating local state.
            if (hasPending && (r.SourceTimestamp != pendingTs || pendingTags.Contains(tn)))
                FlushPending();

            if (isGate)
                gateValue = r.Value;

            if (isMember)
                AdvanceLocalState(r, localNumeric, localString);

            if (!isWatched) continue;

            var st = watchState[tn];
            var v = ToBool(r.Value);
            var currRaw = NormalizeRaw(r.Value);

            if (IsEdgeMatched(edgeMode, st.Level, v, st.Raw, currRaw, st.HasBaseline, fireInitialOnAnyChange: true)
                && IsGateOpen())
            {
                if (!hasPending)
                {
                    hasPending = true;
                    pendingTs = r.SourceTimestamp;
                }
                pendingTags.Add(tn);
            }

            watchState[tn] = (v, currRaw, true);
            pendingStates[$"{groupKey}#{tn}"] = (v, currRaw);
        }

        FlushPending();
        return (results, pendingStates);
    }

    private static bool IsEnableGateMatched(double? expectedValue, object? currentValue)
    {
        if (currentValue is null) return false;

        if (expectedValue.HasValue)
        {
            var num = ToDouble(currentValue);
            return num.HasValue && Math.Abs(num.Value - expectedValue.Value) < 0.000001;
        }

        return ToBool(currentValue);
    }

    private static string? NormalizeRaw(object? value) =>
        value is null ? null : Convert.ToString(value, CultureInfo.InvariantCulture)?.Trim();

    private static bool IsEdgeMatched(
        string? edgeMode, bool prevLevel, bool currLevel,
        string? prevRaw, string? currRaw, bool hasRawBaseline,
        bool fireInitialOnAnyChange = false)
    {
        return (edgeMode ?? "Rising").Trim().ToLowerInvariant() switch
        {
            "falling" => !currLevel && prevLevel,
            "risingandfalling" or "both" => currLevel != prevLevel,
            "anychange" => fireInitialOnAnyChange
                ? (!hasRawBaseline || !string.Equals(prevRaw, currRaw, StringComparison.OrdinalIgnoreCase))
                : (hasRawBaseline && !string.Equals(prevRaw, currRaw, StringComparison.OrdinalIgnoreCase)),
            _ => currLevel && !prevLevel   // Rising (default)
        };
    }
    /// <summary>
    /// The effective period for an OnInterval mapping: the live value of IntervalTagKey when one
    /// is configured (so the operator can retune from the HMI), otherwise the static IntervalMs.
    /// </summary>
    private double ResolveIntervalMs(TagWriteMapping m)
    {
        if (string.IsNullOrWhiteSpace(m.IntervalTagKey)) return m.IntervalMs;

        var tn = TagName(m.IntervalTagKey);
        if (!_accum.TryGetValue(tn, out var a)) return m.IntervalMs;

        var v = a.Value("last");
        if (v is null || v.Value <= 0) return m.IntervalMs;

        return m.IntervalTagUnit.ToLowerInvariant() switch
        {
            "milliseconds" or "ms" => v.Value,
            "minutes" or "min" => v.Value * 60_000,
            _ => v.Value * 1_000      // Seconds (default)
        };
    }

    private static bool ToBool(object? v) => v switch
    {
        null => false,
        bool b => b,
        _ => double.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture),
                NumberStyles.Any, CultureInfo.InvariantCulture, out var d)
             ? Math.Abs(d) > double.Epsilon
             : bool.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), out var pb) && pb
    };
    //private bool TryResolveValue(TagWriteMapping m, IReadOnlyList<TagReading> batch,
    //DateTimeOffset rowNow, out object? value, EdgeSnapshot? snapshot = null)
    //{
    //    value = null;

    //    if (m.SourceType.Equals("Constant", StringComparison.OrdinalIgnoreCase))
    //    {
    //        value = m.ConstantValue;
    //        return value is not null;
    //    }

    //    if (m.SourceType.Equals("Now", StringComparison.OrdinalIgnoreCase))
    //    {
    //        value = string.IsNullOrWhiteSpace(m.TimestampFormat)
    //            ? rowNow.UtcDateTime
    //            : rowNow.ToString(m.TimestampFormat);
    //        return true;
    //    }

    //    //var tn = TagName(m.TagKey);

    //    //// Quality check is meaningful only against live batch readings, not against a snapshot
    //    //// (snapshots carry values and string text but not OPC quality flags).
    //    //if (m.GoodQualityOnly && snapshot is null)
    //    //{
    //    //    var latest = batch.LastOrDefault(r => r.TagName.Equals(tn, StringComparison.OrdinalIgnoreCase));
    //    //    if (latest is not null && latest.Quality != Quality.Good) return false;
    //    //}

    //    //// ── Per-edge snapshot path ───────────────────────────────────────────────────────────
    //    //if (snapshot is not null)
    //    //{
    //    //    if (snapshot.NumericByTag.TryGetValue(tn, out var sa))
    //    //    {
    //    //        var v = sa.Value(m.Aggregate);
    //    //        if (v is not null)
    //    //        {
    //    //            var scaled = v.Value * m.Scale + m.Offset;
    //    //            value = string.IsNullOrWhiteSpace(m.FormatString)
    //    //                ? scaled
    //    //                : scaled.ToString(m.FormatString);
    //    //            return true;
    //    //        }
    //    //    }
    //    //    if (snapshot.StringByTag.TryGetValue(tn, out var ss) && ss is not null)
    //    //    {
    //    //        value = ss;
    //    //        return true;
    //    //    }
    //    //    return false;
    //    //}

    //    //// ── Global accumulator path (OnChange / OnInterval) ──────────────────────────────────
    //    //if (_accum.TryGetValue(tn, out var a))
    //    //{
    //    //    var v = a.Value(m.Aggregate);
    //    //    if (v is null) return false;
    //    //    var scaled = v.Value * m.Scale + m.Offset;
    //    //    value = string.IsNullOrWhiteSpace(m.FormatString)
    //    //        ? scaled
    //    //        : scaled.ToString(m.FormatString);
    //    //    return true;
    //    //}

    //    //if (_stringLast.TryGetValue(tn, out var s) && s is not null) { value = s; return true; }
    //    var tn = TagName(m.TagKey);

    //    // LIVE OPC value
    //    if (_tagWriter is OpcConnectionManager manager &&
    //        manager.TryGetLatestValue(tn, out var live))
    //    {
    //        // Still honour GoodQualityOnly
    //        if (m.GoodQualityOnly && live.Quality != Quality.Good)
    //            return false;

    //        if (live.Value is string)
    //        {
    //            value = live.Value;
    //            return true;
    //        }

    //        var d = live.AsDouble();
    //        if (d.HasValue)
    //        {
    //            var scaled = d.Value * m.Scale + m.Offset;
    //            value = string.IsNullOrWhiteSpace(m.FormatString)
    //                ? scaled
    //                : scaled.ToString(m.FormatString);

    //            return true;
    //        }

    //        value = live.Value;
    //        return true;
    //    }

    //    // Quality check against current batch if live cache missed
    //    if (m.GoodQualityOnly && snapshot is null)
    //    {
    //        var latest = batch.LastOrDefault(r => r.TagName.Equals(tn, StringComparison.OrdinalIgnoreCase));
    //        if (latest is not null && latest.Quality != Quality.Good)
    //            return false;
    //    }
    //    return false;
    //}
    //private bool TryResolveValue(TagWriteMapping m, IReadOnlyList<TagReading> batch,
    //    DateTimeOffset rowNow, out object? value)
    //{
    //    value = null;

    //    // Constant: a fixed literal, e.g. Checked_By = 'Pending'.
    //    if (m.SourceType.Equals("Constant", StringComparison.OrdinalIgnoreCase))
    //    {
    //        value = m.ConstantValue;
    //        return value is not null;
    //    }

    //    // Now: the SAME timestamp for every 'Now' column in this row.
    //    if (m.SourceType.Equals("Now", StringComparison.OrdinalIgnoreCase))
    //    {
    //        value = string.IsNullOrWhiteSpace(m.TimestampFormat)
    //            ? rowNow.UtcDateTime
    //            : rowNow.ToString(m.TimestampFormat);
    //        return true;
    //    }

    //    var tn = TagName(m.TagKey);

    //    if (m.GoodQualityOnly)
    //    {
    //        var latest = batch.LastOrDefault(r => r.TagName.Equals(tn, StringComparison.OrdinalIgnoreCase));
    //        if (latest is not null && latest.Quality != Quality.Good) return false;
    //    }

    //    if (_accum.TryGetValue(tn, out var a))
    //    {
    //        var v = a.Value(m.Aggregate);
    //        if (v is null) return false;
    //        var scaled = v.Value * m.Scale + m.Offset;
    //        value = string.IsNullOrWhiteSpace(m.FormatString)
    //            ? scaled
    //            : scaled.ToString(m.FormatString);
    //        return true;
    //    }

    //    // non-numeric (e.g. BatchId, RecipeName)
    //    if (_stringLast.TryGetValue(tn, out var s) && s is not null) { value = s; return true; }
    //    return false;
    //}
    //private bool TryResolveValue(
    //    TagWriteMapping m,
    //    IReadOnlyList<TagReading> batch,
    //    DateTimeOffset rowNow,
    //    out object? value,
    //    EdgeSnapshot? snapshot = null)
    //{
    //    value = null;

    //    // Constant value
    //    if (m.SourceType.Equals("Constant", StringComparison.OrdinalIgnoreCase))
    //    {
    //        value = m.ConstantValue;
    //        return value is not null;
    //    }

    //    // Current timestamp
    //    if (m.SourceType.Equals("Now", StringComparison.OrdinalIgnoreCase))
    //    {
    //        value = string.IsNullOrWhiteSpace(m.TimestampFormat)
    //            ? rowNow.UtcDateTime
    //            : rowNow.ToString(m.TimestampFormat);

    //        return true;
    //    }

    //    var tn = TagName(m.TagKey);

    //    ////// ---------------------------------------------------------------------
    //    ////// LIVE OPC VALUE (Highest priority)
    //    ////// ---------------------------------------------------------------------
    //    ////if (_tagWriter != null &&
    //    ////    _tagWriter.TryGetLatestValue(tn, out var live))
    //    ////{
    //    ////    if (m.GoodQualityOnly && live.Quality != Quality.Good)
    //    ////        return false;

    //    ////    if (live.Value is string)
    //    ////    {
    //    ////        value = live.Value;
    //    ////        return true;
    //    ////    }

    //    ////    var d = live.AsDouble();
    //    ////    if (d.HasValue)
    //    ////    {
    //    ////        var scaled = d.Value * m.Scale + m.Offset;

    //    ////        value = string.IsNullOrWhiteSpace(m.FormatString)
    //    ////            ? scaled
    //    ////            : scaled.ToString(m.FormatString);

    //    ////        return true;
    //    ////    }

    //    ////    value = live.Value;
    //    ////    return true;
    //    //}
    //    var tn = TagName(m.TagKey);

    //    // ---------------------------------------------------------------------
    //    // Batch quality check
    //    // ---------------------------------------------------------------------
    //    if (m.GoodQualityOnly && snapshot is null)
    //    {
    //        var latest = batch.LastOrDefault(r =>
    //            r.TagName.Equals(tn, StringComparison.OrdinalIgnoreCase));

    //        if (latest is not null && latest.Quality != Quality.Good)
    //            return false;
    //    }

    //    // ---------------------------------------------------------------------
    //    // Per-edge snapshot (OnTrigger)
    //    // IMPORTANT: snapshot MUST have priority over live OPC.
    //    // ---------------------------------------------------------------------
    //    if (snapshot is not null)
    //    {
    //        if (snapshot.NumericByTag.TryGetValue(tn, out var sa))
    //        {
    //            var v = sa.Value(m.Aggregate);

    //            if (v is not null)
    //            {
    //                var scaled = v.Value * m.Scale + m.Offset;

    //                value = string.IsNullOrWhiteSpace(m.FormatString)
    //                    ? scaled
    //                    : scaled.ToString(m.FormatString);

    //                return true;
    //            }
    //        }

    //        if (snapshot.StringByTag.TryGetValue(tn, out var ss) &&
    //            ss is not null)
    //        {
    //            value = ss;
    //            return true;
    //        }

    //        return false;
    //    }

    //    // ---------------------------------------------------------------------
    //    // LIVE OPC VALUE
    //    // Used only for OnChange / OnInterval.
    //    // ---------------------------------------------------------------------
    //    if (_tagWriter != null &&
    //        _tagWriter.TryGetLatestValue(tn, out var live))
    //    {
    //        if (m.GoodQualityOnly && live.Quality != Quality.Good)
    //            return false;

    //        if (live.Value is string)
    //        {
    //            value = live.Value;
    //            return true;
    //        }

    //        var d = live.AsDouble();
    //        if (d.HasValue)
    //        {
    //            var scaled = d.Value * m.Scale + m.Offset;

    //            value = string.IsNullOrWhiteSpace(m.FormatString)
    //                ? scaled
    //                : scaled.ToString(m.FormatString);

    //            return true;
    //        }

    //        value = live.Value;
    //        return true;
    //    }

    //    // ---------------------------------------------------------------------
    //    // Global accumulator
    //    // ---------------------------------------------------------------------
    //    if (_accum.TryGetValue(tn, out var a))
    //    {
    //        var v = a.Value(m.Aggregate);

    //        if (v is not null)
    //        {
    //            var scaled = v.Value * m.Scale + m.Offset;

    //            value = string.IsNullOrWhiteSpace(m.FormatString)
    //                ? scaled
    //                : scaled.ToString(m.FormatString);

    //            return true;
    //        }
    //    }

    //    // ---------------------------------------------------------------------
    //    // Last string value
    //    // ---------------------------------------------------------------------
    //    if (_stringLast.TryGetValue(tn, out var s) &&
    //        s is not null)
    //    {
    //        value = s;
    //        return true;
    //    }

    //    return false;
    //    // ---------------------------------------------------------------------
    //    // Batch quality check
    //    // ---------------------------------------------------------------------
    //    if (m.GoodQualityOnly && snapshot is null)
    //    {
    //        var latest = batch.LastOrDefault(r =>
    //            r.TagName.Equals(tn, StringComparison.OrdinalIgnoreCase));

    //        if (latest is not null && latest.Quality != Quality.Good)
    //            return false;
    //    }

    //    // ---------------------------------------------------------------------
    //    // Per-edge snapshot (OnTrigger)
    //    // ---------------------------------------------------------------------
    //    if (snapshot is not null)
    //    {
    //        if (snapshot.NumericByTag.TryGetValue(tn, out var sa))
    //        {
    //            var v = sa.Value(m.Aggregate);

    //            if (v is not null)
    //            {
    //                var scaled = v.Value * m.Scale + m.Offset;

    //                value = string.IsNullOrWhiteSpace(m.FormatString)
    //                    ? scaled
    //                    : scaled.ToString(m.FormatString);

    //                return true;
    //            }
    //        }

    //        if (snapshot.StringByTag.TryGetValue(tn, out var ss) &&
    //            ss is not null)
    //        {
    //            value = ss;
    //            return true;
    //        }

    //        return false;
    //    }

    //    // ---------------------------------------------------------------------
    //    // Global accumulator
    //    // ---------------------------------------------------------------------
    //    if (_accum.TryGetValue(tn, out var a))
    //    {
    //        var v = a.Value(m.Aggregate);

    //        if (v is not null)
    //        {
    //            var scaled = v.Value * m.Scale + m.Offset;

    //            value = string.IsNullOrWhiteSpace(m.FormatString)
    //                ? scaled
    //                : scaled.ToString(m.FormatString);

    //            return true;
    //        }
    //    }

    //    // ---------------------------------------------------------------------
    //    // Last string value
    //    // ---------------------------------------------------------------------
    //    if (_stringLast.TryGetValue(tn, out var s) &&
    //        s is not null)
    //    {
    //        value = s;
    //        return true;
    //    }

    //    return false;
    //}
    private bool TryResolveValue(
        TagWriteMapping m,
        IReadOnlyList<TagReading> batch,
        DateTimeOffset rowNow,
        out object? value,
        EdgeSnapshot? snapshot = null)
    {
        value = null;

        // ---------------------------------------------------------------------
        // Constant value
        // ---------------------------------------------------------------------
        if (m.SourceType.Equals("Constant", StringComparison.OrdinalIgnoreCase))
        {
            value = m.ConstantValue;
            return value is not null;
        }

        // ---------------------------------------------------------------------
        // Timestamp
        //
        // For OnInterval this is the scheduled interval time.
        // For OnTrigger this is the edge timestamp.
        // ---------------------------------------------------------------------
        if (m.SourceType.Equals("Now", StringComparison.OrdinalIgnoreCase))
        {
            value = string.IsNullOrWhiteSpace(m.TimestampFormat)
                ? rowNow.UtcDateTime
                : rowNow.ToString(m.TimestampFormat);

            return true;
        }

        var tn = TagName(m.TagKey);
        // ---------------------------------------------------------------------
        // DYNAMIC KEY TAG
        // ---------------------------------------------------------------------
        var isKeyTag = false;

        if (!string.IsNullOrWhiteSpace(m.KeyTagKey))
        {
            isKeyTag = m.KeyTagKey
                .Split(
                    ',',
                    StringSplitOptions.RemoveEmptyEntries |
                    StringSplitOptions.TrimEntries)
                .Any(k =>
                    TagName(k).Equals(
                        tn,
                        StringComparison.OrdinalIgnoreCase));
        }

        if (snapshot is not null && isKeyTag)
        {
            // Use CURRENT value for configured key tags
            if (_tagWriter != null &&
                _tagWriter.TryGetLatestValue(tn, out var liveKey))
            {
                if (m.GoodQualityOnly &&
                    liveKey.Quality != Quality.Good)
                {
                    return false;
                }

                if (liveKey.Value is string)
                {
                    value = liveKey.Value;
                    return true;
                }

                var d = liveKey.AsDouble();

                if (d.HasValue)
                {
                    var scaled = d.Value * m.Scale + m.Offset;

                    value = string.IsNullOrWhiteSpace(m.FormatString)
                        ? scaled
                        : scaled.ToString(m.FormatString);

                    return true;
                }

                value = liveKey.Value;
                return true;
            }

            // Current string cache
            if (_stringLast.TryGetValue(tn, out var currentString) &&
                currentString is not null)
            {
                value = currentString;
                return true;
            }

            // Current numeric cache
            if (_accum.TryGetValue(tn, out var currentAccum))
            {
                var currentValue = currentAccum.Value(m.Aggregate);

                if (currentValue is not null)
                {
                    var scaled = currentValue.Value * m.Scale + m.Offset;

                    value = string.IsNullOrWhiteSpace(m.FormatString)
                        ? scaled
                        : scaled.ToString(m.FormatString);

                    return true;
                }
            }

            return false;
        }

        // ---------------------------------------------------------------------
        // Quality check
        //
        // EdgeSnapshot does not carry OPC Quality, so only perform this
        // check against the live batch when we are NOT using a snapshot.
        // ---------------------------------------------------------------------
        if (m.GoodQualityOnly && snapshot is null)
        {
            var latest = batch.LastOrDefault(r =>
                r.TagName.Equals(tn, StringComparison.OrdinalIgnoreCase));

            if (latest is not null && latest.Quality != Quality.Good)
                return false;
        }

        // ---------------------------------------------------------------------
        // PER-EDGE SNAPSHOT
        //
        // IMPORTANT:
        // Snapshot has PRIORITY over live OPC.
        //
        // This is required for OnTrigger. The snapshot represents the values
        // that existed at the exact rising edge. Do not replace this with the
        // current live OPC value.
        // ---------------------------------------------------------------------
        if (snapshot is not null)
        {
            // Numeric value
            if (snapshot.NumericByTag.TryGetValue(tn, out var sa))
            {
                var v = sa.Value(m.Aggregate);

                if (v is not null)
                {
                    var scaled = v.Value * m.Scale + m.Offset;

                    value = string.IsNullOrWhiteSpace(m.FormatString)
                        ? scaled
                        : scaled.ToString(m.FormatString);

                    return true;
                }
            }

            // String value
            if (snapshot.StringByTag.TryGetValue(tn, out var ss) &&
                ss is not null)
            {
                value = ss;
                return true;
            }

            // Snapshot was requested, but this tag was not captured.
            // Do NOT fall through to live OPC because that could write the
            // wrong value for the historical edge.
            return false;
        }

        // ---------------------------------------------------------------------
        // LIVE OPC VALUE
        //
        // Used for OnChange / OnInterval when there is no EdgeSnapshot.
        // ---------------------------------------------------------------------
        if (_tagWriter != null &&
            _tagWriter.TryGetLatestValue(tn, out var live))
        {
            // Honour GoodQualityOnly
            if (m.GoodQualityOnly && live.Quality != Quality.Good)
                return false;

            // String value
            if (live.Value is string)
            {
                value = live.Value;
                return true;
            }

            // Numeric value
            var d = live.AsDouble();

            if (d.HasValue)
            {
                var scaled = d.Value * m.Scale + m.Offset;

                value = string.IsNullOrWhiteSpace(m.FormatString)
                    ? scaled
                    : scaled.ToString(m.FormatString);

                return true;
            }

            // Other value type
            value = live.Value;
            return true;
        }

        // ---------------------------------------------------------------------
        // GLOBAL ACCUMULATOR
        //
        // Used when the live OPC cache does not have a value.
        // ---------------------------------------------------------------------
        if (_accum.TryGetValue(tn, out var a))
        {
            var v = a.Value(m.Aggregate);

            if (v is not null)
            {
                var scaled = v.Value * m.Scale + m.Offset;

                value = string.IsNullOrWhiteSpace(m.FormatString)
                    ? scaled
                    : scaled.ToString(m.FormatString);

                return true;
            }
        }

        // ---------------------------------------------------------------------
        // LAST STRING VALUE
        //
        // Used for non-numeric tags such as BatchId / RecipeName.
        // ---------------------------------------------------------------------
        if (_stringLast.TryGetValue(tn, out var s) &&
            s is not null)
        {
            value = s;
            return true;
        }

        // ---------------------------------------------------------------------
        // Nothing found
        // ---------------------------------------------------------------------
        return false;
    }
    /// <summary>
    /// Reads the target table's real column types once and caches them.
    ///
    /// <para><b>Revised 2026-07-23.</b> An EMPTY result is no longer cached. The old code cached
    /// whatever it got — including the empty map produced when the query threw during a transient
    /// SQL outage, or when the service account's default schema is not <c>dbo</c> so
    /// <c>SCHEMA_NAME()</c> matched nothing. Once that empty map was cached, <c>Coerce</c> was
    /// skipped for the rest of the process lifetime: WinCC date strings and numeric strings were
    /// bound raw and every subsequent INSERT into that table either failed on a type clash or
    /// stored a locale-dependent value. Only a service restart cleared it — one of the reasons
    /// "restarting the service fixes it".</para>
    ///
    /// <para>The lookup now also falls back to the <c>dbo</c> schema explicitly.</para>
    /// </summary>
    private async Task<Dictionary<string, string>> GetSchemaAsync(DbConnection conn, string provider, string table, CancellationToken ct)
    {
        if (_schema.TryGetValue(table, out var cached) && cached.Count > 0) return cached;

        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            await using var cmd = conn.CreateCommand();
            if (provider.Contains("Sqlite", StringComparison.OrdinalIgnoreCase))
            {
                cmd.CommandText = $"PRAGMA table_info('{table.Replace("'", "''")}');";
                await using var r = await cmd.ExecuteReaderAsync(ct);
                while (await r.ReadAsync(ct))
                {
                    var colName = r.GetString(1);
                    var colType = r.IsDBNull(2) ? "text" : r.GetString(2).ToLowerInvariant();
                    map[colName] = colType;
                }
            }
            else if (provider.Contains("Oracle", StringComparison.OrdinalIgnoreCase))
            {
                cmd.CommandText =
                    "SELECT COLUMN_NAME, DATA_TYPE FROM USER_TAB_COLUMNS WHERE UPPER(TABLE_NAME) = UPPER(:t)";
                var p = cmd.CreateParameter(); p.ParameterName = "t"; p.Value = table; cmd.Parameters.Add(p);
                await using var r = await cmd.ExecuteReaderAsync(ct);
                while (await r.ReadAsync(ct)) map[r.GetString(0)] = r.GetString(1).ToLowerInvariant();
            }
            else if (provider.Contains("Npgsql", StringComparison.OrdinalIgnoreCase)
                  || provider.Contains("Postgres", StringComparison.OrdinalIgnoreCase))
            {
                cmd.CommandText =
                    "SELECT column_name, data_type FROM information_schema.columns " +
                    "WHERE table_schema = current_schema() AND lower(table_name) = lower(@t);";
                var p = cmd.CreateParameter(); p.ParameterName = "@t"; p.Value = table; cmd.Parameters.Add(p);
                await using var r = await cmd.ExecuteReaderAsync(ct);
                while (await r.ReadAsync(ct)) map[r.GetString(0)] = r.GetString(1).ToLowerInvariant();
            }
            else if (provider.Contains("MySql", StringComparison.OrdinalIgnoreCase))
            {
                cmd.CommandText =
                    "SELECT COLUMN_NAME, DATA_TYPE FROM INFORMATION_SCHEMA.COLUMNS " +
                    "WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = @t;";
                var p = cmd.CreateParameter(); p.ParameterName = "@t"; p.Value = table; cmd.Parameters.Add(p);
                await using var r = await cmd.ExecuteReaderAsync(ct);
                while (await r.ReadAsync(ct)) map[r.GetString(0)] = r.GetString(1).ToLowerInvariant();
            }
            else
            {
                cmd.CommandText =
                    "SELECT c.COLUMN_NAME, c.DATA_TYPE FROM INFORMATION_SCHEMA.COLUMNS c " +
                    "WHERE c.TABLE_NAME = @t AND c.TABLE_SCHEMA IN (SCHEMA_NAME(), 'dbo');";
                var p = cmd.CreateParameter(); p.ParameterName = "@t"; p.Value = table; cmd.Parameters.Add(p);
                await using var r = await cmd.ExecuteReaderAsync(ct);
                while (await r.ReadAsync(ct)) map[r.GetString(0)] = r.GetString(1).ToLowerInvariant();
            }
        }
        catch (Exception ex)
        {
            // SQLite / unknown provider -> no coercion, bind as-is. Do NOT cache: a transient
            // failure must not permanently disable coercion for this table.
            _log.LogWarning(ex, "Could not read the column types of {Table}; values will be bound " +
                                "without coercion for this write and the schema will be re-read next time.", table);
            return map;
        }

        if (map.Count == 0)
        {
            _log.LogError("INFORMATION_SCHEMA returned no columns for '{Table}'. The table is missing, " +
                          "or the service account cannot see it. Values will be bound without coercion " +
                          "and the schema will be re-read on the next write.", table);
            return map;      // deliberately not cached
        }

        _schema[table] = map;
        return map;
    }

    /// <summary>
    /// Coerce a value to the target column's real SQL type.
    ///
    /// <para><b>Fixed 2026-07-21.</b> <c>case "time":</c> had been appended to the
    /// <c>float / real / decimal / numeric</c> group, so all four numeric types fell into a
    /// body that only knows how to build a <see cref="TimeSpan"/>.</para>
    ///
    /// <para><b>time(0) columns.</b> Duration, Prime_PT, Prime_ET and Run_ET are fed from numeric
    /// duration tags. A bare number reaching a time column is read as <b>seconds</b>, not days.</para>
    ///
    /// <para>Culture is pinned to invariant throughout.</para>
    /// </summary>
    private object? Coerce(object? value, string? sqlType, string table, string column)
    {
        if (value is null || sqlType is null)
            return value;

        if (_log.IsEnabled(LogLevel.Debug))
        {
            _log.LogDebug(
                "Coerce => Table={Table}, Column={Column}, SqlType={SqlType}, Value='{Value}' ({Type})",
                table, column, sqlType, value, value.GetType().Name);
        }

        try
        {
            switch (sqlType.ToLowerInvariant())
            {
                // ---------------------------------------------------------- date / time
                case "datetimeoffset":
                    {
                        if (value is DateTimeOffset dto) return dto;
                        if (value is DateTime dt) return new DateTimeOffset(dt);

                        var sv = Convert.ToString(value, CultureInfo.InvariantCulture);
                        if (string.IsNullOrWhiteSpace(sv)) return DBNull.Value;

                        if (TryParseWinCc(sv, out var parsedDt, out var wasDuration))
                        {
                            if (wasDuration)
                            {
                                _log.LogWarning("Duration value '{Value}' mapped to timestamp column {Table}.{Column} " +
                                                "— check the mapping.", sv, table, column);
                                return DBNull.Value;
                            }
                            return new DateTimeOffset(parsedDt);
                        }

                        _log.LogWarning("Failed to parse DateTimeOffset for {Table}.{Column}: '{Value}'", table, column, sv);
                        return DBNull.Value;
                    }

                case "datetime":
                case "datetime2":
                case "smalldatetime":
                case "date":
                    {
                        if (value is DateTime dt) return dt;
                        if (value is DateTimeOffset dto) return dto.DateTime;

                        var sv = Convert.ToString(value, CultureInfo.InvariantCulture);
                        if (string.IsNullOrWhiteSpace(sv)) return DBNull.Value;

                        if (TryParseWinCc(sv, out var parsed, out var wasDuration))
                        {
                            if (wasDuration)
                            {
                                _log.LogWarning("Duration value '{Value}' mapped to date column {Table}.{Column} " +
                                                "— check the mapping.", sv, table, column);
                                return DBNull.Value;
                            }
                            return parsed;
                        }

                        _log.LogWarning("Failed to parse DateTime for {Table}.{Column}: '{Value}'", table, column, sv);
                        return DBNull.Value;
                    }

                // ---------------------------------------------------------- time(0)
                case "time":
                    {
                        if (value is TimeSpan ts) return ts;

                        if (value is double or float or decimal or int or long or short or byte)
                            return SecondsToTime(Convert.ToDouble(value, CultureInfo.InvariantCulture),
                                table, column);

                        var sv = Convert.ToString(value, CultureInfo.InvariantCulture);
                        if (string.IsNullOrWhiteSpace(sv)) return DBNull.Value;

                        if (TimeSpan.TryParse(sv, CultureInfo.InvariantCulture, out ts))
                            return ts;

                        if (TryParseWinCc(sv, out var dt, out _))
                            return dt.TimeOfDay;

                        if (double.TryParse(sv, NumberStyles.Float, CultureInfo.InvariantCulture,
                                out var numeric))
                            return SecondsToTime(numeric, table, column);

                        _log.LogWarning("Failed to parse time for {Table}.{Column}: '{Value}'",
                            table, column, sv);
                        return DBNull.Value;
                    }

                // ---------------------------------------------------------- integers
                case "int":
                case "smallint":
                case "tinyint":
                case "bigint":
                    {
                        if (value is int or long or short or byte) return value;

                        if (value is double or float or decimal)
                            return (long)Math.Round(
                                Convert.ToDouble(value, CultureInfo.InvariantCulture),
                                MidpointRounding.AwayFromZero);

                        var sv = Convert.ToString(value, CultureInfo.InvariantCulture);
                        if (string.IsNullOrWhiteSpace(sv)) return DBNull.Value;

                        if (long.TryParse(sv, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i))
                            return i;

                        if (double.TryParse(sv, NumberStyles.Float, CultureInfo.InvariantCulture, out var d))
                            return (long)Math.Round(d, MidpointRounding.AwayFromZero);

                        _log.LogWarning("Failed to parse integer for {Table}.{Column}: '{Value}'",
                            table, column, sv);
                        return DBNull.Value;
                    }

                // ---------------------------------------------------------- reals
                case "float":
                case "real":
                case "decimal":
                case "numeric":
                case "money":
                case "smallmoney":
                    {
                        if (value is double or float or decimal) return value;
                        if (value is int or long or short or byte)
                            return Convert.ToDouble(value, CultureInfo.InvariantCulture);

                        if (value is TimeSpan span)
                            return span.TotalSeconds;   // a duration landing in a numeric column

                        var sv = Convert.ToString(value, CultureInfo.InvariantCulture);
                        if (string.IsNullOrWhiteSpace(sv)) return DBNull.Value;

                        if (double.TryParse(sv, NumberStyles.Float | NumberStyles.AllowThousands,
                                CultureInfo.InvariantCulture, out var d))
                            return d;

                        _log.LogWarning("Failed to parse number for {Table}.{Column}: '{Value}'",
                            table, column, sv);
                        return DBNull.Value;
                    }

                case "bit":
                    return ToBool(value);

                // ---------------------------------------------------------- text
                case "nvarchar":
                case "varchar":
                case "nchar":
                case "char":
                case "text":
                case "ntext":
                    return value as string ?? Convert.ToString(value, CultureInfo.InvariantCulture);

                default:
                    return value;
            }
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Coercion failed for {Table}.{Column} ({SqlType}) with value '{Value}'",
                table, column, sqlType, value);
            return DBNull.Value;
        }
    }

    /// <summary>
    /// Seconds -> TimeSpan for a <c>time(0)</c> column. SQL Server's TIME type spans
    /// 00:00:00 to 23:59:59.9999999; anything outside that range is clamped and reported
    /// rather than thrown, which would abort the whole batch row.
    /// </summary>
    private TimeSpan SecondsToTime(double seconds, string table, string column)
    {
        if (double.IsNaN(seconds) || double.IsInfinity(seconds))
        {
            _log.LogWarning("Non-finite duration for {Table}.{Column}; storing 00:00:00.", table, column);
            return TimeSpan.Zero;
        }

        if (seconds < 0)
        {
            _log.LogWarning("Negative duration {Seconds}s for {Table}.{Column}; storing 00:00:00.",
                seconds, table, column);
            return TimeSpan.Zero;
        }

        if (seconds >= 86400)
        {
            _log.LogWarning("Duration {Seconds}s exceeds 24h for {Table}.{Column} (SQL TIME limit); " +
                            "clamping to 23:59:59.", seconds, table, column);
            return new TimeSpan(23, 59, 59);
        }

        return TimeSpan.FromSeconds(Math.Round(seconds));   // time(0) has no sub-second precision
    }

    private async Task ExecuteWriteAsync(TagWriteMapping m, Dictionary<string, object?> cols, CancellationToken ct)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<CcsDbContext>();
        var conn = ctx.Database.GetDbConnection();
        if (conn.State != ConnectionState.Open) await conn.OpenAsync(ct);

        var provider = ctx.Database.ProviderName ?? "";
        bool isOracle = provider.Contains("Oracle", StringComparison.OrdinalIgnoreCase);
        bool isSqlServer = provider.Contains("SqlServer", StringComparison.OrdinalIgnoreCase);
        bool isMySql = provider.Contains("MySql", StringComparison.OrdinalIgnoreCase);
        bool isPostgres = provider.Contains("Npgsql", StringComparison.OrdinalIgnoreCase)
                       || provider.Contains("Postgres", StringComparison.OrdinalIgnoreCase);

        // Coerce every value to its column's real SQL type before binding.
        var schema = await GetSchemaAsync(conn, provider, m.TargetTable, ct);
        if (schema.Count > 0)
        {
            foreach (var key in cols.Keys.ToList())
                cols[key] = Coerce(cols[key], schema.GetValueOrDefault(key), m.TargetTable, key);
        }

        string Q(string ident) => isSqlServer ? $"[{ident}]"
                                : isMySql ? $"`{ident}`"
                                : $"\"{ident}\"";

        await using var cmd = conn.CreateCommand();
        if (isOracle) cmd.GetType().GetProperty("BindByName")?.SetValue(cmd, true);
        var sql = new StringBuilder();
        int pi = 0;
        string AddParam(object? v)
        {
            var rawName = $"p{pi++}";
            var p = cmd.CreateParameter();
            p.ParameterName = isOracle ? rawName : $"@{rawName}";
            p.Value = v ?? DBNull.Value;
            cmd.Parameters.Add(p);
            return isOracle ? $":{rawName}" : $"@{rawName}";
        }

        var op = m.Operation.ToLowerInvariant();

        if (op is "update" or "upsert")
        {
            // COMPOSITE KEY. KeyColumn and KeyTagKey are comma-separated and positional, so a
            // batch can be located by its true identity (BatchId,LotNo,ChargeNo) rather than by
            // BatchId alone.
            var keyCols = (m.KeyColumn ?? "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var keyTags = (m.KeyTagKey ?? "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            if (keyCols.Length == 0)
                throw new InvalidOperationException($"Mapping {m.Id}: {m.Operation} needs a KeyColumn.");
            if (keyCols.Length != keyTags.Length)
                throw new InvalidOperationException(
                    $"Mapping {m.Id}: KeyColumn has {keyCols.Length} column(s) but KeyTagKey has " +
                    $"{keyTags.Length} tag(s) — they are positional and must match.");

            var keyValues = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            for (int k = 0; k < keyCols.Length; k++)
            {
                var col = keyCols[k];
                if (!SafeIdent.IsMatch(col))
                    throw new InvalidOperationException($"Mapping {m.Id}: unsafe key column '{col}'.");

                var kt = TagName(keyTags[k]);

                // A key may be numeric (LotNo, ChargeNo) or text (BatchId) — check both stores.
                object? kv = null;
                if (_accum.TryGetValue(kt, out var ka)) kv = ka.Value("last");
                if (kv is null && _stringLast.TryGetValue(kt, out var ks)) kv = ks;

                if (kv is null)
                    throw new InvalidOperationException(
                        $"Mapping {m.Id}: key tag '{keyTags[k]}' has no value yet — cannot locate the row.");

                keyValues[col] = Coerce(kv, schema.GetValueOrDefault(col), m.TargetTable, col);
            }

            var sets = string.Join(", ", cols
                .Where(kv => !keyValues.ContainsKey(kv.Key))          // never SET the key columns
                .Select(kv => $"{Q(kv.Key)} = {AddParam(kv.Value)}"));
            if (string.IsNullOrEmpty(sets))
                throw new InvalidOperationException($"Mapping {m.Id}: nothing to update.");

            var where = string.Join(" AND ", keyValues.Select(kv => $"{Q(kv.Key)} = {AddParam(kv.Value)}"));

            // ---- Scope the UPDATE to the NEWEST matching row. ----
            // BatchId is reused across the lots of a day, and LotNo/ChargeNo are read from the
            // *Summary* tags, which lag the batch they belong to. An unscoped UPDATE therefore
            // re-stamped EVERY historical row that shared the key — which is how BatchHistory
            // ended up with rows whose EndTime precedes their StartTime (see the 22-07 grid:
            // start 14:50:36 / end 14:33:28). Restricting to the highest identity value stamps
            // only the batch that is actually closing.
            var idCol = await GetIdentityColumnAsync(conn, provider, m.TargetTable, ct);
            if (idCol is not null && isSqlServer)
            {
                sql.Append($"UPDATE {Q(m.TargetTable)} SET {sets} WHERE {Q(idCol)} = " +
                           $"(SELECT TOP 1 {Q(idCol)} FROM {Q(m.TargetTable)} WHERE {where} " +
                           $"ORDER BY {Q(idCol)} DESC)");
            }
            else if (idCol is not null && isMySql)
            {
                sql.Append($"UPDATE {Q(m.TargetTable)} SET {sets} WHERE {where} ORDER BY {Q(idCol)} DESC LIMIT 1");
            }
            else if (idCol is not null && (isPostgres || isOracle))
            {
                sql.Append($"UPDATE {Q(m.TargetTable)} SET {sets} WHERE {Q(idCol)} = " +
                           $"(SELECT MAX({Q(idCol)}) FROM {Q(m.TargetTable)} WHERE {where})");
            }
            else
            {
                if (idCol is null)
                {
                    _log.LogWarning("{Table} has no identity column; the UPDATE cannot be scoped to the " +
                                    "newest row and will stamp every row matching the key.", m.TargetTable);
                }
                sql.Append($"UPDATE {Q(m.TargetTable)} SET {sets} WHERE {where}");
            }

            cmd.CommandText = sql.ToString();

            LogStatement(cmd);

            var affected = await cmd.ExecuteNonQueryAsync(ct);

            if (affected == 0)
            {
                if (op == "upsert")
                {
                    // No row matched -> insert one, including the key columns.
                    cmd.Parameters.Clear(); pi = 0;
                    var all = new Dictionary<string, object?>(cols, StringComparer.OrdinalIgnoreCase);
                    foreach (var kv in keyValues) all[kv.Key] = kv.Value;
                    cmd.CommandText = BuildInsert(all, Q, m.TargetTable, AddParam);
                    await cmd.ExecuteNonQueryAsync(ct);
                }
                else
                {
                    // Update matched nothing: the batch-start row is missing. Do NOT fail silently —
                    // this means the end-of-batch stamp has been lost.
                    _log.LogError("UPDATE {Table} matched 0 rows for [{Key}] — the batch row does not " +
                                  "exist, so its end time was NOT recorded. Was the batch-start trigger missed?",
                                  m.TargetTable,
                                  string.Join(", ", keyValues.Select(kv => $"{kv.Key}={kv.Value}")));
                    throw new InvalidOperationException(
                        $"UPDATE {m.TargetTable} matched no row for the current batch.");
                }
            }
            return;
        }

        // ---- Idempotency guard (Part 11): never write the same batch record twice. ----
        //
        // FIX-4. The guard is ALL-OR-NOTHING. It previously filtered its configured key columns
        // by cols.ContainsKey(c) and ran with whatever survived, so on any batch where LotNo or
        // ChargeNo failed to resolve — which the 22-07 log shows repeatedly — the configured key
        // "BatchId,LotNo,ChargeNo" silently degraded to "BatchId". BatchId is reused for every lot
        // of a day, so the guard matched the first row of the day and skipped EVERY subsequent
        // batch, returning as if it had succeeded: post-actions ran, the PLC trigger was reset and
        // the batch was acknowledged and lost.
        //
        // If the full key cannot be formed, the guard is abandoned and the INSERT proceeds. A
        // duplicate row is visible in the batch report and can be voided under change control;
        // a missing batch record cannot be recovered at all.
        if (!string.IsNullOrWhiteSpace(m.IdempotencyColumns))
        {
            var requested = m.IdempotencyColumns
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToList();

            var unsafeCols = requested.Where(c => !SafeIdent.IsMatch(c)).ToList();
            var absent = requested.Where(c => SafeIdent.IsMatch(c) && !cols.ContainsKey(c)).ToList();

            if (unsafeCols.Count > 0 || absent.Count > 0)
            {
                _log.LogError(
                    "Idempotency guard SKIPPED for {Table} [{Group}]: configured key '{Key}' cannot be " +
                    "formed (unresolved: {Absent}; rejected: {Unsafe}). Proceeding with the INSERT — a " +
                    "duplicate is recoverable, a dropped batch record is not.",
                    m.TargetTable, m.RowGroup, m.IdempotencyColumns,
                    absent.Count == 0 ? "none" : string.Join(", ", absent),
                    unsafeCols.Count == 0 ? "none" : string.Join(", ", unsafeCols));

                await NotifyFailureAsync(m, "Idempotency", WriteFailureReasonCodes.KeyUnavailable,
                    $"the duplicate-detection key '{m.IdempotencyColumns}' could not be formed " +
                    $"(missing {string.Join(", ", absent)}); the row was inserted without the guard " +
                    "and must be checked for duplication", ct);
            }
            else
            {
                await using var check = conn.CreateCommand();
                if (isOracle) check.GetType().GetProperty("BindByName")?.SetValue(check, true);
                int ci = 0;
                var preds = new List<string>();
                foreach (var c in requested)
                {
                    var rawPn = $"k{ci++}";
                    var kp = check.CreateParameter();
                    kp.ParameterName = isOracle ? rawPn : $"@{rawPn}";
                    kp.Value = cols[c] ?? DBNull.Value;
                    check.Parameters.Add(kp);

                    var pn = isOracle ? $":{rawPn}" : $"@{rawPn}";
                    // NULL = NULL is never true in SQL, so a null key component would make the
                    // guard match nothing and quietly stop guarding. Compare it explicitly.
                    preds.Add(kp.Value is DBNull
                        ? $"{Q(c)} IS NULL"
                        : $"{Q(c)} = {pn}");
                }
                check.CommandText = $"SELECT COUNT(1) FROM {Q(m.TargetTable)} WHERE {string.Join(" AND ", preds)}";

                var existing = Convert.ToInt32(await check.ExecuteScalarAsync(ct) ?? 0);
                if (existing > 0)
                {
                    _log.LogWarning("Idempotency guard: {Table} already has {Count} row(s) for [{Keys}] — " +
                                    "skipping duplicate insert (the PLC likely re-fired because a " +
                                    "previous trigger-reset write failed).",
                                    m.TargetTable, existing,
                                    string.Join(", ", requested.Select(c => $"{c}={cols[c]}")));
                    return;   // treated as success: the data IS in the database, so post-actions
                              // still run and the trigger gets reset, breaking the re-fire loop.
                }
            }
        }

        // ---- plain INSERT ----
        cmd.CommandText = BuildInsert(cols, Q, m.TargetTable, AddParam);

        LogStatement(cmd);

        await cmd.ExecuteNonQueryAsync(ct);
    }

    /// <summary>identity column per table, discovered once. null when the table has none.</summary>
    private readonly ConcurrentDictionary<string, string?> _identityColumn = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The table's IDENTITY column, used to scope an UPDATE to the newest matching row.
    /// Cached per table; a lookup failure returns null and simply disables the scoping.
    /// </summary>
    private async Task<string?> GetIdentityColumnAsync(DbConnection conn, string provider, string table, CancellationToken ct)
    {
        if (_identityColumn.TryGetValue(table, out var cached)) return cached;

        string? found = null;
        try
        {
            await using var cmd = conn.CreateCommand();
            if (provider.Contains("Oracle", StringComparison.OrdinalIgnoreCase))
            {
                cmd.CommandText =
                    "SELECT COLUMN_NAME FROM USER_TAB_COLUMNS " +
                    "WHERE UPPER(TABLE_NAME) = UPPER(:t) AND IDENTITY_COLUMN = 'YES' FETCH FIRST 1 ROWS ONLY";
                var p = cmd.CreateParameter(); p.ParameterName = "t"; p.Value = table; cmd.Parameters.Add(p);
                found = (await cmd.ExecuteScalarAsync(ct)) as string;
            }
            else if (provider.Contains("Npgsql", StringComparison.OrdinalIgnoreCase)
                  || provider.Contains("Postgres", StringComparison.OrdinalIgnoreCase))
            {
                cmd.CommandText =
                    "SELECT column_name FROM information_schema.columns " +
                    "WHERE table_schema = current_schema() AND lower(table_name) = lower(@t) " +
                    "AND (is_identity = 'YES' OR column_default LIKE 'nextval%') LIMIT 1;";
                var p = cmd.CreateParameter(); p.ParameterName = "@t"; p.Value = table; cmd.Parameters.Add(p);
                found = (await cmd.ExecuteScalarAsync(ct)) as string;
            }
            else if (provider.Contains("MySql", StringComparison.OrdinalIgnoreCase))
            {
                cmd.CommandText =
                    "SELECT COLUMN_NAME FROM INFORMATION_SCHEMA.COLUMNS " +
                    "WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = @t AND EXTRA LIKE '%auto_increment%' LIMIT 1;";
                var p = cmd.CreateParameter(); p.ParameterName = "@t"; p.Value = table; cmd.Parameters.Add(p);
                found = (await cmd.ExecuteScalarAsync(ct)) as string;
            }
            else if (provider.Contains("SqlServer", StringComparison.OrdinalIgnoreCase))
            {
                cmd.CommandText =
                    "SELECT TOP 1 c.name FROM sys.columns c " +
                    "JOIN sys.tables t ON t.object_id = c.object_id " +
                    "WHERE t.name = @t AND c.is_identity = 1;";
                var p = cmd.CreateParameter(); p.ParameterName = "@t"; p.Value = table; cmd.Parameters.Add(p);
                found = (await cmd.ExecuteScalarAsync(ct)) as string;
            }
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Identity-column lookup failed for {Table}; UPDATE scoping disabled.", table);
            return null;      // not cached: try again next time
        }

        _identityColumn[table] = found;
        return found;
    }

    /// <summary>
    /// Logs the fully-resolved SQL statement at Information so every write is visible in
    /// production logs without changing the log level.
    ///
    /// <para>Parameter values are interpolated inline, so one line carries the complete picture:
    /// table, operation, every column and its bound value. This replaces the previous Debug-only
    /// per-parameter format (which was 352 KB / handful of batches at Information — the inline
    /// approach stays compact because it's one line per statement, not one per column).</para>
    ///
    /// <para>Debug level additionally logs the raw <c>CommandText</c> with positional parameters
    /// for ADO.NET-level debugging.</para>
    /// </summary>
    private void LogStatement(DbCommand cmd)
    {
        if (!_log.IsEnabled(LogLevel.Debug)) return;

        _log.LogDebug("DynamicMapping SQL: {ResolvedSql}", BuildResolvedSql(cmd));
        _log.LogDebug("DynamicMapping SQL (raw): {Sql}", cmd.CommandText);
        foreach (DbParameter p in cmd.Parameters)
        {
            _log.LogDebug("  Parameter {Name} = '{Value}' ({Type})",
                p.ParameterName,
                p.Value is DBNull or null ? "NULL" : p.Value,
                p.Value is DBNull or null ? "NULL" : p.Value.GetType().Name);
        }
    }

    /// <summary>
    /// Produces a display-only SQL string with every <c>@pN</c> / <c>@kN</c> parameter
    /// replaced by its formatted value. The result is NOT safe to execute — it is only for
    /// logging. All actual database writes still use bound parameters.
    /// </summary>
    private static string BuildResolvedSql(DbCommand cmd)
    {
        // Sort descending by parameter name length so @p10 is replaced before @p1.
        var sql = cmd.CommandText;
        var sorted = cmd.Parameters
            .Cast<DbParameter>()
            .OrderByDescending(p => p.ParameterName.Length);

        foreach (var p in sorted)
        {
            var display = p.Value switch
            {
                DBNull or null => "NULL",
                string s => $"'{s.Replace("'", "''")}'",
                DateTime dt => $"'{dt:yyyy-MM-dd HH:mm:ss}'",
                DateTimeOffset dto => $"'{dto:yyyy-MM-dd HH:mm:ss zzz}'",
                TimeSpan ts => $"'{ts}'",
                bool b => b ? "1" : "0",
                _ => Convert.ToString(p.Value, CultureInfo.InvariantCulture) ?? "NULL"
            };
            sql = sql.Replace(p.ParameterName, display, StringComparison.Ordinal);
        }
        return sql;
    }

    private static string BuildInsert(Dictionary<string, object?> cols, Func<string, string> Q,
        string table, Func<object?, string> addParam)
    {
        var names = string.Join(", ", cols.Keys.Select(Q));
        var values = string.Join(", ", cols.Values.Select(addParam));
        return $"INSERT INTO {Q(table)} ({names}) VALUES ({values})";
    }
}