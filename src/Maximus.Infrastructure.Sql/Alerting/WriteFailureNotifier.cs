using System.Collections.Concurrent;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Maximus.Core.Abstractions;
using Maximus.Core.Domain.Entities;
using Maximus.Infrastructure.Sql.Context;

namespace Maximus.Infrastructure.Sql.Alerting;

/// <summary>
/// Turns a failed batch-record write into something a human actually sees.
///
/// <para>Until now the failure path ended at <c>_log.LogError(...)</c> inside
/// <c>DynamicMappingSink</c>. The row went to store-and-forward if the provider was down, but
/// for a deterministic failure — a type clash, a constraint violation, an UPDATE that matched
/// no row — the batch record was simply never written, and the only trace was a line in a log
/// file nobody reads until the QA reviewer asks why a batch has no report. This class closes
/// that loop on three fronts, each independently switchable per target table through
/// <see cref="WriteFailureAction"/> rows edited in the ConfigUI:</para>
///
/// <list type="number">
///   <item><description><b>WinCC.</b> Writes the configured value to the configured fault tag
///   through <see cref="ITagWriter"/>. That tag already carries a WinCC alarm definition, so the
///   operator station raises its own message within one scan — the operator does not need to be
///   watching this service.</description></item>
///   <item><description><b>Database alert.</b> Inserts an <c>AlarmHistory</c> row, which surfaces
///   in the ConfigUI active-alarm list and — because the batch report's Batch Alarms page reads
///   the same table over the batch window — inside the report for the affected batch. The report
///   therefore declares the gap instead of printing a clean page over it.</description></item>
///   <item><description><b>Event trail.</b> Inserts an <c>EventHistory</c> row for engineering,
///   which is never auto-cleared and so survives the alarm lifecycle.</description></item>
/// </list>
///
/// <para><b>Design constraints this class has to respect.</b></para>
/// <list type="bullet">
///   <item><description><i>It must never throw.</i> It runs inside the catch block of the write
///   pipeline. An exception escaping here would replace the real fault with a misleading one and
///   would abort the store-and-forward that is protecting the data. Every path is wrapped.</description></item>
///   <item><description><i>It must not use the caller's CancellationToken for its own work.</i>
///   Writes commonly fail during shutdown, when that token is already cancelled — using it would
///   silently discard exactly the alerts that matter most. A private 15-second timeout is used
///   instead, which also guarantees the failure path cannot hang the pipeline.</description></item>
///   <item><description><i>It must collapse repeats.</i> <c>BatchDispatcher</c> retries a failed
///   sink under a Polly policy, so one lost batch surfaces as several exceptions seconds apart.
///   State is held per (table, row group) and repeats inside
///   <see cref="WriteFailureAction.RepeatSuppressionSeconds"/> are suppressed.</description></item>
///   <item><description><i>It must truncate.</i> <c>AlarmHistory.Message</c> and
///   <c>EventHistory.Message</c> are NVARCHAR(512) and <c>TagName</c> is NVARCHAR(256). A raw SQL
///   exception message is easily longer, and an alert insert that itself fails on a truncation
///   error would leave no trace at all.</description></item>
/// </list>
///
/// <para><b>Recovery is automatic.</b> The sink calls <see cref="NotifyRecoveryAsync"/> after
/// every successful write. When a fault was outstanding for that target the fault tag is reset
/// and the open alarm is stamped with <c>ClearedUtc</c>, so the fault is self-clearing and does
/// not need a manual acknowledgement to disappear from the active list.</para>
/// </summary>
public sealed class WriteFailureNotifier : IWriteFailureNotifier
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfigurationStore _config;
    private readonly ILogger<WriteFailureNotifier> _log;
    private readonly ITagWriter? _tagWriter;

    /// <summary>AlarmHistory.State for a generated write-failure alarm. Chosen well clear of the
    /// AlarmEvaluator's limit-type values (1..7) and of the WinCC message numbers.</summary>
    public const int AlarmStateWriteFailure = 900;

    /// <summary>How long a failure is suppressed when no WriteFailureAction row is configured.</summary>
    private const int FallbackSuppressionSeconds = 60;

    /// <summary>Ceiling on any single alerting operation, independent of the caller's token.</summary>
    private static readonly TimeSpan AlertTimeout = TimeSpan.FromSeconds(15);

    private sealed class FaultState
    {
        public bool Active;
        public DateTimeOffset LastRaisedUtc;
        public string? LastReason;
        public int Occurrences;
    }

    private readonly ConcurrentDictionary<string, FaultState> _state = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Serialises the raise/clear sequence. Contention is negligible — this only runs
    /// on the failure path — and it keeps the tag write, alarm insert and state flip atomic.</summary>
    private readonly SemaphoreSlim _gate = new(1, 1);

    public WriteFailureNotifier(IServiceScopeFactory scopeFactory, IConfigurationStore config,
        ILogger<WriteFailureNotifier> log, ITagWriter? tagWriter = null)
    {
        _scopeFactory = scopeFactory;
        _config = config;
        _log = log;
        _tagWriter = tagWriter;
    }

    // =====================================================================================
    //  Failure
    // =====================================================================================

    public async Task NotifyFailureAsync(WriteFailureContext context, CancellationToken ct)
    {
        // Deliberately NOT the caller's token — see the class remarks.
        using var cts = new CancellationTokenSource(AlertTimeout);
        var alertCt = cts.Token;

        try
        {
            var key = StateKey(context.TargetTable, context.RowGroup);
            var actions = await MatchAsync(context.TargetTable, context.RowGroup, alertCt);

            await _gate.WaitAsync(alertCt);
            try
            {
                var now = DateTimeOffset.UtcNow;
                var st = _state.GetOrAdd(key, _ => new FaultState());

                var suppressSeconds = actions.Count > 0
                    ? actions.Max(a => a.RepeatSuppressionSeconds)
                    : FallbackSuppressionSeconds;

                if (st.Active && suppressSeconds > 0 &&
                    (now - st.LastRaisedUtc).TotalSeconds < suppressSeconds)
                {
                    st.Occurrences++;
                    _log.LogDebug("Write failure on {Target} repeated ({Count} within {Seconds}s) — " +
                                  "alert suppressed; the original alarm is still open.",
                                  key, st.Occurrences, suppressSeconds);
                    return;
                }

                st.Active = true;
                st.LastRaisedUtc = now;
                st.LastReason = context.Reason;
                st.Occurrences = 1;

                foreach (var action in actions)
                    await ApplyFailureAsync(action, context, now, alertCt);
            }
            finally
            {
                _gate.Release();
            }
        }
        catch (Exception ex)
        {
            // Last line of defence. The original write failure has already been logged by the
            // sink; this only records that the ALERT about it could not be raised.
            _log.LogError(ex, "Failed to raise the write-failure alert for {Table} ({Group}). " +
                              "The underlying write failure stands and was logged separately.",
                              context.TargetTable, context.RowGroup ?? "-");
        }
    }

    private async Task ApplyFailureAsync(WriteFailureAction action, WriteFailureContext ctx,
        DateTimeOffset now, CancellationToken ct)
    {
        var message = RenderMessage(action.MessageTemplate, ctx, now);
        var source = SourceOf(action, ctx.TargetTable, ctx.RowGroup);

        // ---- 1. drive the WinCC fault tag so the operator station raises its own alarm ----
        await WriteTagAsync(action.FailureTagKey, action.FailureValue, action.ValueType,
            $"write-failure flag for {ctx.TargetTable}");

        if (!string.IsNullOrWhiteSpace(action.ReasonTagKey))
        {
            // A text tag gets the reason; an INT/REAL tag gets the numeric code, because a
            // WinCC INT tag cannot take a string and the write would be rejected outright.
            var isText = action.ReasonValueType.Equals("String", StringComparison.OrdinalIgnoreCase)
                      || action.ReasonValueType.Equals("Text", StringComparison.OrdinalIgnoreCase);

            var reasonLiteral = isText
                ? Truncate(ctx.Reason, action.ReasonMaxLength > 0 ? action.ReasonMaxLength : int.MaxValue)
                : ctx.ReasonCode.ToString(CultureInfo.InvariantCulture);

            await WriteTagAsync(action.ReasonTagKey, reasonLiteral, action.ReasonValueType,
                $"write-failure reason for {ctx.TargetTable}");
        }

        // ---- 2 + 3. database alert and event trail, in one transaction ----
        if (!action.RaiseDatabaseAlarm && !action.WriteEventHistory) return;

        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<CcsDbContext>();

            if (action.RaiseDatabaseAlarm)
            {
                // Do not stack duplicates: if an alarm for this source is already open, leave it
                // open and let the message stand. Reopening on every retry would bury the batch's
                // real alarms under dozens of identical rows on the report's alarm page.
                var alreadyOpen = await db.AlarmHistory
                    .AnyAsync(a => a.TagName == source && a.ClearedUtc == null, ct);

                if (!alreadyOpen)
                {
                    db.AlarmHistory.Add(new AlarmHistory
                    {
                        Machine = Truncate(action.Machine, 128),
                        TagName = Truncate(source, 256),
                        AlarmClass = Truncate(action.AlarmClass, 64),
                        Message = Truncate(message, 512),
                        State = AlarmStateWriteFailure,
                        Priority = Math.Clamp(action.Priority, 1, 16),
                        RaisedUtc = now,
                        ClearedUtc = null,
                        CreatedAtUtc = now,
                        CreatedBy = nameof(WriteFailureNotifier)
                    });
                }
            }

            if (action.WriteEventHistory)
            {
                db.EventHistory.Add(new EventHistory
                {
                    Source = Truncate($"{ctx.TargetTable}:{ctx.RowGroup ?? "*"}", 128),
                    EventType = "WriteFailure",
                    Message = Truncate(message, 512),
                    Severity = Math.Clamp(action.Priority, 1, 16),
                    OccurredUtc = now,
                    CreatedAtUtc = now,
                    CreatedBy = nameof(WriteFailureNotifier)
                });
            }

            await db.SaveChangesAsync(ct);

            _log.LogError("WRITE FAILURE ALERT raised for {Table} ({Group}): {Message}",
                ctx.TargetTable, ctx.RowGroup ?? "-", message);
        }
        catch (Exception ex)
        {
            // The database is very often the reason the original write failed, so this is an
            // expected branch rather than an exceptional one — the tag write above is what keeps
            // the operator informed when the database itself is the casualty.
            _log.LogError(ex, "Could not persist the write-failure alert for {Table}. The fault tag " +
                              "was still driven, so the WinCC alarm stands.", ctx.TargetTable);
        }
    }

    // =====================================================================================
    //  Recovery
    // =====================================================================================

    public async Task NotifyRecoveryAsync(string targetTable, string? rowGroup, CancellationToken ct)
    {
        var key = StateKey(targetTable, rowGroup);

        // Fast path: nothing outstanding, so a successful write costs no database round trip.
        if (!_state.TryGetValue(key, out var probe) || !probe.Active) return;

        using var cts = new CancellationTokenSource(AlertTimeout);
        var alertCt = cts.Token;

        try
        {
            var actions = await MatchAsync(targetTable, rowGroup, alertCt);

            await _gate.WaitAsync(alertCt);
            try
            {
                if (!_state.TryGetValue(key, out var st) || !st.Active) return;
                st.Active = false;

                var now = DateTimeOffset.UtcNow;
                foreach (var action in actions)
                    await ApplyRecoveryAsync(action, targetTable, rowGroup, st, now, alertCt);
            }
            finally
            {
                _gate.Release();
            }
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Failed to clear the write-failure alert for {Table} ({Group}). " +
                              "The write DID succeed; the alarm may need a manual acknowledgement.",
                              targetTable, rowGroup ?? "-");
        }
    }

    private async Task ApplyRecoveryAsync(WriteFailureAction action, string targetTable,
        string? rowGroup, FaultState st, DateTimeOffset now, CancellationToken ct)
    {
        var source = SourceOf(action, targetTable, rowGroup);

        // ---- 1. release the WinCC fault bit ----
        if (action.ResetTagOnSuccess)
        {
            await WriteTagAsync(action.FailureTagKey, action.ResetValue, action.ValueType,
                $"write-failure reset for {targetTable}");

            if (!string.IsNullOrWhiteSpace(action.ReasonTagKey))
            {
                var isText = action.ReasonValueType.Equals("String", StringComparison.OrdinalIgnoreCase)
                          || action.ReasonValueType.Equals("Text", StringComparison.OrdinalIgnoreCase);
                await WriteTagAsync(action.ReasonTagKey, isText ? string.Empty : "0",
                    action.ReasonValueType, $"write-failure reason clear for {targetTable}");
            }
        }

        // ---- 2. close the database alert ----
        if (!action.ClearAlarmOnSuccess && !action.WriteEventHistory) return;

        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<CcsDbContext>();

            if (action.ClearAlarmOnSuccess)
            {
                var open = await db.AlarmHistory
                    .Where(a => a.TagName == source && a.ClearedUtc == null
                             && a.State == AlarmStateWriteFailure)
                    .ToListAsync(ct);

                foreach (var a in open) a.ClearedUtc = now;
            }

            if (action.WriteEventHistory)
            {
                var held = st.LastRaisedUtc == default ? TimeSpan.Zero : now - st.LastRaisedUtc;
                db.EventHistory.Add(new EventHistory
                {
                    Source = Truncate($"{targetTable}:{rowGroup ?? "*"}", 128),
                    EventType = "WriteRecovered",
                    Message = Truncate(
                        $"Batch record write to {targetTable} ({rowGroup ?? "-"}) recovered after " +
                        $"{held.TotalSeconds:0} s and {st.Occurrences} failed attempt(s). " +
                        $"Last reason: {st.LastReason ?? "n/a"}", 512),
                    Severity = 4,
                    OccurredUtc = now,
                    CreatedAtUtc = now,
                    CreatedBy = nameof(WriteFailureNotifier)
                });
            }

            await db.SaveChangesAsync(ct);
            _log.LogInformation("Write-failure alert cleared for {Table} ({Group}).",
                targetTable, rowGroup ?? "-");
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Could not clear the stored write-failure alert for {Table}.", targetTable);
        }
    }

    // =====================================================================================
    //  Helpers
    // =====================================================================================

    /// <summary>
    /// Selects the configured actions for a failure. A row with a blank RowGroup covers every
    /// group on its table; a row naming a group applies only to that group. When nothing is
    /// configured a built-in default is used, so the feature still raises a database alert on a
    /// site that has not yet run db/08_write_failure_actions.sql — it simply cannot drive a tag,
    /// because only the site knows which tag WinCC alarms on.
    /// </summary>
    private async Task<IReadOnlyList<WriteFailureAction>> MatchAsync(
        string targetTable, string? rowGroup, CancellationToken ct)
    {
        List<WriteFailureAction> matches;
        try
        {
            var all = await _config.GetWriteFailureActionsAsync(ct);
            matches = all
                .Where(a => a.Enabled
                         && a.TargetTable.Equals(targetTable, StringComparison.OrdinalIgnoreCase)
                         && (string.IsNullOrWhiteSpace(a.RowGroup)
                             || string.Equals(a.RowGroup, rowGroup, StringComparison.OrdinalIgnoreCase)))
                .ToList();
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Could not read WriteFailureAction configuration; using the built-in default.");
            matches = new List<WriteFailureAction>();
        }

        return matches.Count > 0 ? matches : new[] { DefaultAction(targetTable) };
    }

    private static WriteFailureAction DefaultAction(string targetTable) => new()
    {
        Name = $"(built-in default) {targetTable}",
        TargetTable = targetTable,
        RowGroup = null,
        Machine = "CCS",
        Enabled = true,
        FailureTagKey = null,           // no site tag known — database alert only
        RaiseDatabaseAlarm = true,
        WriteEventHistory = true,
        ClearAlarmOnSuccess = true,
        ResetTagOnSuccess = false,
        AlarmClass = "Database",
        Priority = 16,
        RepeatSuppressionSeconds = FallbackSuppressionSeconds
    };

    /// <summary>
    /// The value used for AlarmHistory.TagName — printed as [Source] on the report's alarm page,
    /// and the key the recovery path matches on. Prefers the site's fault tag so the operator
    /// sees a name they recognise from WinCC; falls back to the target identity.
    /// </summary>
    private static string SourceOf(WriteFailureAction action, string targetTable, string? rowGroup) =>
        string.IsNullOrWhiteSpace(action.FailureTagKey)
            ? $"{targetTable}:{rowGroup ?? "*"}"
            : action.FailureTagKey!;

    private static string StateKey(string targetTable, string? rowGroup) =>
        $"{targetTable}|{rowGroup ?? string.Empty}";

    private async Task WriteTagAsync(string? tagKey, string? literal, string valueType, string purpose)
    {
        if (string.IsNullOrWhiteSpace(tagKey)) return;

        if (_tagWriter is null)
        {
            _log.LogWarning("No tag writer is registered, so the {Purpose} could not be written to {Tag}.",
                purpose, tagKey);
            return;
        }

        try
        {
            // Its own short token: an OPC write against a dead server must not hold the gate.
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await _tagWriter.WriteAsync(tagKey!, CoerceLiteral(literal, valueType), cts.Token);
            _log.LogInformation("Wrote '{Value}' to {Tag} ({Purpose}).", literal, tagKey, purpose);
        }
        catch (Exception ex)
        {
            // Typical when the OPC server is the thing that died. The database alert above is
            // the surviving channel in that case, which is exactly why both exist.
            _log.LogError(ex, "Could not write the {Purpose} to {Tag}. The database alert still applies.",
                purpose, tagKey);
        }
    }

    private static object CoerceLiteral(string? raw, string valueType) =>
        valueType.ToLowerInvariant() switch
        {
            "bool" or "boolean" or "bit" =>
                (object)(bool.TryParse(raw, out var b) ? b : raw == "1"),
            "double" or "float" or "real" =>
                (object)(double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : 0d),
            "string" or "text" =>
                (object)(raw ?? string.Empty),
            _ =>
                (object)(int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i) ? i : 0)
        };

    private static string RenderMessage(string? template, WriteFailureContext ctx, DateTimeOffset now)
    {
        var text = string.IsNullOrWhiteSpace(template)
            ? "BATCH RECORD NOT SAVED — {operation} into {table} ({group}) failed for batch {batch}: {error}"
            : template!;

        return text
            .Replace("{table}", ctx.TargetTable)
            .Replace("{group}", ctx.RowGroup ?? "-")
            .Replace("{operation}", ctx.Operation)
            .Replace("{batch}", string.IsNullOrWhiteSpace(ctx.BatchId) ? "unknown" : ctx.BatchId)
            .Replace("{error}", ctx.Reason)
            .Replace("{code}", ctx.ReasonCode.ToString(CultureInfo.InvariantCulture))
            .Replace("{time}", now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))
            .Replace("{machine}", Environment.MachineName);
    }

    /// <summary>
    /// Hard truncation to the column width. Without this the alert INSERT can itself fail with
    /// "String or binary data would be truncated" — and then the failure leaves no trace at all,
    /// which is the exact outcome this class exists to prevent.
    /// </summary>
    private static string Truncate(string? value, int max)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        if (max <= 0 || value.Length <= max) return value;
        return max > 1 ? value[..(max - 1)] + "\u2026" : value[..max];
    }
}
