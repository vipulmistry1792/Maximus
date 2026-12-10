//using Maximus.Configuration;
//using Maximus.Core.Enums;
//using Maximus.Infrastructure.Opc;
//using Microsoft.Extensions.Hosting;
//using Microsoft.Extensions.Logging;
//using Microsoft.Extensions.Options;

//namespace Maximus.Services;

//public sealed class ConnectionAlarmHostedService : BackgroundService
//{
//    private readonly OpcConnectionManager _manager;
//    private readonly IOptionsMonitor<ConnectionAlarmOptions> _options;
//    private readonly ILogger<ConnectionAlarmHostedService> _log;
//    private readonly Dictionary<string, string> _lastValues =
//        new(StringComparer.OrdinalIgnoreCase);
//    public ConnectionAlarmHostedService(
//        OpcConnectionManager manager,
//        IOptionsMonitor<ConnectionAlarmOptions> options,
//        ILogger<ConnectionAlarmHostedService> log)
//    {
//        _manager = manager;
//        _options = options;
//        _log = log;
//    }

//    //protected override async Task ExecuteAsync(
//    //    CancellationToken stoppingToken)
//    //{
//    //    _log.LogInformation(
//    //        "Connection alarm service starting.");

//    //    while (!stoppingToken.IsCancellationRequested)
//    //    {
//    //        try
//    //        {
//    //            // THIS is Step 5:
//    //            // Always get the current appsettings configuration.
//    //            var options = _options.CurrentValue;

//    //            if (options.Enabled)
//    //            {
//    //                await EvaluateAsync(
//    //                    options,
//    //                    stoppingToken);
//    //            }
//    //        }
//    //        catch (OperationCanceledException)
//    //            when (stoppingToken.IsCancellationRequested)
//    //        {
//    //            break;
//    //        }
//    //        catch (Exception ex)
//    //        {
//    //            _log.LogError(
//    //                ex,
//    //                "Connection alarm evaluation failed.");
//    //        }

//    //        try
//    //        {
//    //            var interval = Math.Max(
//    //                250,
//    //                _options.CurrentValue.EvaluationIntervalMs);

//    //            await Task.Delay(
//    //                interval,
//    //                stoppingToken);
//    //        }
//    //        catch (OperationCanceledException)
//    //        {
//    //            break;
//    //        }
//    //    }

//    //    _log.LogInformation(
//    //        "Connection alarm service stopped.");
//    //}
//    protected override async Task ExecuteAsync(
//        CancellationToken stoppingToken)
//    {
//        _log.LogInformation(
//            "Connection alarm service starting.");

//        // Give OpcCollectorHostedService time to:
//        // 1. Load server configuration from database
//        // 2. Populate OpcConnectionManager
//        // 3. Start S7 / OPC DA providers
//        try
//        {
//            await Task.Delay(
//                TimeSpan.FromSeconds(3),
//                stoppingToken);
//        }
//        catch (OperationCanceledException)
//        {
//            return;
//        }

//        while (!stoppingToken.IsCancellationRequested)
//        {
//            try
//            {
//                // Always get the latest appsettings configuration.
//                var options = _options.CurrentValue;

//                if (options.Enabled)
//                {
//                    await EvaluateAsync(
//                        options,
//                        stoppingToken);
//                }
//            }
//            catch (OperationCanceledException)
//                when (stoppingToken.IsCancellationRequested)
//            {
//                break;
//            }
//            catch (Exception ex)
//            {
//                _log.LogError(
//                    ex,
//                    "Connection alarm evaluation failed.");
//            }

//            try
//            {
//                var interval = Math.Max(
//                    250,
//                    _options.CurrentValue.EvaluationIntervalMs);

//                await Task.Delay(
//                    interval,
//                    stoppingToken);
//            }
//            catch (OperationCanceledException)
//            {
//                break;
//            }
//        }

//        _log.LogInformation(
//            "Connection alarm service stopped.");
//    }
//    //private async Task EvaluateAsync(
//    //    ConnectionAlarmOptions options,
//    //    CancellationToken ct)
//    //{
//    //    var statuses = _manager.DeviceStatuses;

//    //    foreach (var rule in options.Rules)
//    //    {
//    //        if (!statuses.TryGetValue(
//    //                rule.SourceServerId,
//    //                out var status))
//    //        {
//    //            _log.LogWarning(
//    //                "Connection alarm source server {ServerId} " +
//    //                "is not available.",
//    //                rule.SourceServerId);

//    //            continue;
//    //        }

//    //        var bad =
//    //            status == Maximus.Core.Enums.DeviceStatus.Faulted ||
//    //            status == Maximus.Core.Enums.DeviceStatus.Offline;

//    //        var value = bad
//    //            ? rule.TargetValue
//    //            : rule.HealthyValue;

//    //        _log.LogInformation(
//    //            "Connection alarm evaluation: " +
//    //            "Source={Source} Status={Status} " +
//    //            "Target={TargetServer}.{TargetTag} Value={Value}",
//    //            rule.SourceServerId,
//    //            status,
//    //            rule.TargetServerId,
//    //            rule.TargetTag,
//    //            value);

//    //        // We will implement the targeted WriteAsync
//    //        // in the next step.
//    //    }

//    private static string NormalizeServerId(string value)
//    {
//        return value
//            .Trim()
//            .Replace("_", "-", StringComparison.OrdinalIgnoreCase);
//    }
//    //private async Task EvaluateAsync(
//    // ConnectionAlarmOptions options,
//    // CancellationToken ct)
//    //{
//    //    var statuses = _manager.DeviceStatuses;

//    //    foreach (var rule in options.Rules)
//    //    {
//    //        if (!statuses.TryGetValue(
//    //                rule.SourceServerId,
//    //                out var status))
//    //        {
//    //            _log.LogWarning(
//    //                "Connection alarm source server {ServerId} " +
//    //                "is not available.",
//    //                rule.SourceServerId);

//    //            continue;
//    //        }

//    //        var bad =
//    //            status == DeviceStatus.Faulted ||
//    //            status == DeviceStatus.Offline;

//    //        var value = bad
//    //            ? rule.TargetValue
//    //            : rule.HealthyValue;

//    //        var key =
//    //            $"{rule.TargetServerId}|{rule.TargetTag}";

//    //        // Don't write the same alarm value repeatedly.
//    //        if (_lastValues.TryGetValue(key, out var previous) &&
//    //            string.Equals(
//    //                previous,
//    //                value,
//    //                StringComparison.OrdinalIgnoreCase))
//    //        {
//    //            continue;
//    //        }

//    //        try
//    //        {
//    //            object writeValue = ParseAlarmValue(value);

//    //            await _manager.WriteAsync(
//    //                rule.TargetServerId,
//    //                rule.TargetTag,
//    //                writeValue,
//    //                ct);

//    //            _lastValues[key] = value;

//    //            _log.LogWarning(
//    //                "Connection alarm changed: " +
//    //                "Source={Source} Status={Status} " +
//    //                "Target={TargetServer}.{Tag} Value={Value}",
//    //                rule.SourceServerId,
//    //                status,
//    //                rule.TargetServerId,
//    //                rule.TargetTag,
//    //                value);
//    //        }
//    //        catch (Exception ex)
//    //        {
//    //            _log.LogWarning(
//    //                ex,
//    //                "Could not update connection alarm " +
//    //                "{TargetServer}.{Tag}",
//    //                rule.TargetServerId,
//    //                rule.TargetTag);
//    //        }
//    //    }
//    //}
//    private async Task EvaluateAsync(
//        ConnectionAlarmOptions options,
//        CancellationToken ct)
//    {
//        var statuses = _manager.DeviceStatuses;

//        foreach (var rule in options.Rules)
//        {
//            var sourceServerId = NormalizeServerId(rule.SourceServerId);
//            var targetServerId = NormalizeServerId(rule.TargetServerId);

//            // ServerId comparison is tolerant of:
//            // CCS720_S7 <-> CCS720-S7
//            // CCS720_DA <-> CCS720-DA
//            var statusEntry = statuses.FirstOrDefault(x =>
//                NormalizeServerId(x.Key)
//                    .Equals(
//                        sourceServerId,
//                        StringComparison.OrdinalIgnoreCase));

//            if (statusEntry.Key is null)
//            {
//                _log.LogWarning(
//                    "Connection alarm source server {ServerId} is not available.",
//                    rule.SourceServerId);

//                continue;
//            }

//            var status = statusEntry.Value;

//            var bad =
//                status == DeviceStatus.Faulted ||
//                status == DeviceStatus.Offline;

//            var value = bad
//                ? rule.TargetValue
//                : rule.HealthyValue;

//            var key =
//                $"{targetServerId}|{rule.TargetTag}";

//            // Don't write the same alarm value repeatedly.
//            if (_lastValues.TryGetValue(key, out var previous) &&
//                string.Equals(
//                    previous,
//                    value,
//                    StringComparison.OrdinalIgnoreCase))
//            {
//                continue;
//            }

//            try
//            {
//                object writeValue = ParseAlarmValue(value);

//                await _manager.WriteAsync(
//                    targetServerId,
//                    rule.TargetTag,
//                    writeValue,
//                    ct);

//                _lastValues[key] = value;

//                _log.LogWarning(
//                    "Connection alarm changed: " +
//                    "Source={Source} Status={Status} " +
//                    "Target={TargetServer}.{Tag} Value={Value}",
//                    statusEntry.Key,
//                    status,
//                    targetServerId,
//                    rule.TargetTag,
//                    value);
//            }
//            catch (Exception ex)
//            {
//                _log.LogWarning(
//                    ex,
//                    "Could not update connection alarm " +
//                    "{TargetServer}.{Tag}",
//                    targetServerId,
//                    rule.TargetTag);
//            }
//        }
//    }
//    private static object ParseAlarmValue(string value)
//            {
//                if (bool.TryParse(value, out var b))
//                    return b;

//                if (int.TryParse(value, out var i))
//                    return i;

//                if (double.TryParse(
//                        value,
//                        System.Globalization.NumberStyles.Float,
//                        System.Globalization.CultureInfo.InvariantCulture,
//                        out var d))
//                    return d;

//                return value;
//            }

//}

using Maximus.Configuration;
using Maximus.Core.Enums;
using Maximus.Infrastructure.Opc;
using Maximus.Licensing;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Maximus.Services;

/// <summary>
/// Evaluates connection health for every configured rule on each interval tick and
/// writes a notification value to the target server when the source breaks or recovers.
///
/// Failover semantics
/// ──────────────────
/// Rule: Source=CCS720-S7   Target=CCS720-DA  Tag=S7_CONNECTION_BAD
///   S7 breaks  → write TargetValue  (e.g. 1) to the DA tag  → WinCC shows alarm
///   S7 recovers→ write HealthyValue (e.g. 0) to the DA tag  → alarm clears
///
/// Rule: Source=CCS720-DA   Target=CCS720-S7  Tag=DA_CONNECTION_BAD
///   DA breaks  → write TargetValue  (e.g. 1) to the S7 tag  → PLC knows DA is gone
///   DA recovers→ write HealthyValue (e.g. 0) to the S7 tag  → PLC knows DA is back
///
/// Guards
/// ──────
/// • If the TARGET itself is Faulted / Offline the write is skipped; the same value will
///   be retried once the target reconnects (because _lastValues is not updated on skip).
/// • Write failures are logged but rate-limited to one message per key per 30 seconds
///   so a sustained fault cannot flood the log.
/// • ServerId matching is case-insensitive and tolerates _ / - interchangeably.
/// </summary>
public sealed class ConnectionAlarmHostedService : BackgroundService
{
    private readonly OpcConnectionManager _manager;
    private readonly IOptionsMonitor<ConnectionAlarmOptions> _options;
    private readonly ILicenseService? _lic;
    private readonly ILogger<ConnectionAlarmHostedService> _log;

    /// <summary>Last successfully written value per "targetServerId|tagName" key.</summary>
    private readonly Dictionary<string, string> _lastValues =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Rate-limits write-failure log messages. Key = targetServerId|tagName.</summary>
    private readonly Dictionary<string, DateTimeOffset> _lastFailureLog =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Rate-limits "target is offline" warning. Key = targetServerId|tagName.</summary>
    private readonly Dictionary<string, DateTimeOffset> _lastOfflineLog =
        new(StringComparer.OrdinalIgnoreCase);

    private static readonly TimeSpan FailureLogCooldown = TimeSpan.FromSeconds(30);

    public ConnectionAlarmHostedService(
        OpcConnectionManager manager,
        IOptionsMonitor<ConnectionAlarmOptions> options,
        ILogger<ConnectionAlarmHostedService> log,
        ILicenseService? lic = null)
    {
        _manager = manager;
        _options = options;
        _log = log;
        _lic = lic;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _log.LogInformation("Connection alarm service starting.");

        // Give OpcCollectorHostedService time to load server config,
        // populate OpcConnectionManager and start providers.
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var options = _options.CurrentValue;
                if (options.Enabled && (_lic == null || _lic.Current.IsValid))
                    await EvaluateAsync(options, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Connection alarm evaluation failed.");
            }

            try
            {
                var intervalMs = Math.Max(250, _options.CurrentValue.EvaluationIntervalMs);
                await Task.Delay(intervalMs, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        _log.LogInformation("Connection alarm service stopped.");
    }

    private async Task EvaluateAsync(ConnectionAlarmOptions options, CancellationToken ct)
    {
        var statuses = _manager.DeviceStatuses;

        foreach (var rule in options.Rules)
        {
            // ── 1. Resolve source status ──────────────────────────────────────────────
            var sourceKey = FindKey(statuses, rule.SourceServerId);
            if (sourceKey is null)
            {
                _log.LogWarning(
                    "Connection alarm: source server '{ServerId}' is not registered.",
                    rule.SourceServerId);
                continue;
            }

            var sourceStatus = statuses[sourceKey];
            var sourceBad =
                sourceStatus == DeviceStatus.Faulted ||
                sourceStatus == DeviceStatus.Offline;

            var desiredValue = sourceBad ? rule.TargetValue : rule.HealthyValue;
            var logKey = $"{Normalize(rule.TargetServerId)}|{rule.TargetTag}";

            // ── 2. Deduplicate — same value as last successful write → skip ─────────
            if (_lastValues.TryGetValue(logKey, out var lastWritten) &&
                string.Equals(lastWritten, desiredValue, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            // ── 3. Guard: skip when the target itself is not Online ───────────────
            var targetKey = FindKey(statuses, rule.TargetServerId);
            var targetOnline = targetKey is not null &&
                               statuses[targetKey] == DeviceStatus.Online;

            if (!targetOnline)
            {
                // Log once per cooldown so a dual-fault doesn't spam the file.
                var now = DateTimeOffset.UtcNow;
                if (!_lastOfflineLog.TryGetValue(logKey, out var lastWarn) ||
                    now - lastWarn > FailureLogCooldown)
                {
                    _lastOfflineLog[logKey] = now;
                    _log.LogWarning(
                        "Connection alarm: source={Source}({SourceStatus}) wants to write " +
                        "'{Value}' → {Target}.{Tag}, but target is {TargetStatus} — skipped.",
                        sourceKey, sourceStatus,
                        desiredValue,
                        rule.TargetServerId, rule.TargetTag,
                        targetKey is null ? "not-registered" : statuses[targetKey].ToString());
                }
                // _lastValues intentionally NOT updated: retry once target is back.
                continue;
            }

            // ── 4. Attempt write ─────────────────────────────────────────────────────
            try
            {
                object writeValue = ParseValue(desiredValue);

                await _manager.WriteAsync(
                    rule.TargetServerId,
                    rule.TargetTag,
                    rule.TargetNodeId,   // null → look up by tag name; non-null → write directly
                    writeValue,
                    ct);

                _lastValues[logKey] = desiredValue;

                _log.LogWarning(
                    "Connection alarm fired: source={Source}({SourceStatus}) " +
                    "→ {Target}.{Tag} = {Value}",
                    sourceKey, sourceStatus,
                    rule.TargetServerId, rule.TargetTag, desiredValue);
            }
            catch (Exception ex)
            {
                // Rate-limit: one log line per key per 30 s.
                var now = DateTimeOffset.UtcNow;
                if (!_lastFailureLog.TryGetValue(logKey, out var lastLog) ||
                    now - lastLog > FailureLogCooldown)
                {
                    _lastFailureLog[logKey] = now;
                    _log.LogWarning(
                        ex,
                        "Connection alarm write failed: {Target}.{Tag} = '{Value}' " +
                        "(will retry; suppressing further messages for {Cooldown:F0} s).",
                        rule.TargetServerId, rule.TargetTag, desiredValue,
                        FailureLogCooldown.TotalSeconds);
                }
                // _lastValues NOT updated: keep retrying until a write succeeds.
            }
        }
    }

    // ── Helpers ──────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Finds the actual dictionary key whose normalised form matches the requested id.
    /// Returns null when the server is not registered.
    /// </summary>
    private static string? FindKey(IReadOnlyDictionary<string, DeviceStatus> statuses, string requestedId)
    {
        var n = Normalize(requestedId);
        foreach (var k in statuses.Keys)
            if (Normalize(k).Equals(n, StringComparison.OrdinalIgnoreCase))
                return k;
        return null;
    }

    /// <summary>Normalises a ServerId so CCS720_S7 and CCS720-S7 compare equal.</summary>
    private static string Normalize(string value) =>
        value.Trim().Replace('_', '-');

    /// <summary>Parses a string value into bool / int / double / string for the write call.</summary>
    private static object ParseValue(string value)
    {
        if (bool.TryParse(value, out var b)) return b;
        if (int.TryParse(value, out var i)) return i;
        if (double.TryParse(value,
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture,
                out var d)) return d;
        return value;
    }
}


