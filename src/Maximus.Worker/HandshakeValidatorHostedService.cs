using Maximus.Core.Abstractions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Maximus.Worker;

/// <summary>
/// Startup gate for the PLC handshake configuration.
///
/// <para><b>Why this exists.</b> <c>DynamicMappingSink.RunPostActionsAsync</c> catches every
/// post-action failure and continues, by design: the row is already committed and throwing
/// would re-insert it. But <c>ShouldFire</c> for OnTrigger/OnBatchEnd is a rising-edge test
/// (<c>val &amp;&amp; !prev</c>), and the post-action is the only thing that pulls the trigger
/// tag back to 0. So a post-action pointed at a TagKey that does not resolve does not
/// degrade — it silently stops the group forever: one row is written after each service
/// start, and every batch after that is lost with no visible symptom.</para>
///
/// <para>This service turns that into a loud, immediate startup failure. It runs once, before
/// the collector begins, and reports three classes of defect:</para>
/// <list type="number">
///   <item><description>a post-action TagKey missing or disabled in TagMaster — the write
///   will throw <c>"Tag '…' is not configured on any enabled server"</c>;</description></item>
///   <item><description>an OnTrigger group with no post-action resetting its own
///   <c>TriggerTagKey</c> to 0 — the trigger will latch;</description></item>
///   <item><description>a post-action whose <c>Value</c>/<c>ValueType</c> cannot be
///   parsed — it would throw at write time, per batch.</description></item>
/// </list>
///
/// <para>Register in <c>DependencyInjection.AddCcs</c> BEFORE the collector, so the
/// findings are on screen before any data moves:</para>
/// <code>
/// services.AddHostedService&lt;HandshakeValidatorHostedService&gt;();   // first
/// services.AddHostedService&lt;QueueWriterHostedService&gt;();
/// services.AddHostedService&lt;StoreForwardHostedService&gt;();
/// services.AddHostedService&lt;OpcCollectorHostedService&gt;();
/// </code>
///
/// <para>Set <c>Ccs:Service:FailFastOnHandshakeError</c> to <c>true</c> to refuse to start
/// at all. On a validated GMP line that is usually what you want: a service that runs but
/// silently records only the first batch is worse than one that will not start.</para>
/// </summary>
public sealed class HandshakeValidatorHostedService : IHostedService
{
    private readonly IConfigurationStore _config;
    private readonly ILogger<HandshakeValidatorHostedService> _log;
    private readonly IHostApplicationLifetime _lifetime;
    private readonly bool _failFast;

    public HandshakeValidatorHostedService(
        IConfigurationStore config,
        ILogger<HandshakeValidatorHostedService> log,
        IHostApplicationLifetime lifetime,
        Microsoft.Extensions.Configuration.IConfiguration configuration)
    {
        _config = config;
        _log = log;
        _lifetime = lifetime;
        _failFast = configuration.GetValue("Ccs:Service:FailFastOnHandshakeError", false);
    }

    public async Task StartAsync(CancellationToken ct)
    {
        var problems = new List<string>();

        try
        {
            var tags = await _config.GetTagsAsync(ct);
            var mappings = await _config.GetWriteMappingsAsync(ct);
            var actions = await _config.GetPostActionsAsync(ct);

            var known = tags
                .Where(t => t.Enabled)
                .Select(t => t.TagKey)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var allTags = tags
                .Select(t => t.TagKey)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            // ---- 1. every enabled post-action must resolve to an enabled tag ----
            foreach (var a in actions.Where(a => a.Enabled))
            {
                if (!allTags.Contains(a.TagKey))
                    problems.Add(
                        $"Post-action '{a.Name}' ({a.TargetTable}/{a.RowGroup}) writes to " +
                        $"'{a.TagKey}', which does not exist in TagMaster. The handshake " +
                        $"cannot complete and this group will latch after one fire.");
                else if (!known.Contains(a.TagKey))
                    problems.Add(
                        $"Post-action '{a.Name}' ({a.TargetTable}/{a.RowGroup}) writes to " +
                        $"'{a.TagKey}', which is present but DISABLED in TagMaster.");

                if (!TryParseValue(a.Value, a.ValueType, out var why))
                    problems.Add(
                        $"Post-action '{a.Name}' has Value='{a.Value}' with " +
                        $"ValueType='{a.ValueType}': {why}");
            }

            // ---- 2. every OnTrigger group must reset its own trigger tag ----
            var triggerGroups = mappings
                .Where(m => m.Enabled
                         && (m.Trigger.Equals("OnTrigger", StringComparison.OrdinalIgnoreCase)
                          || m.Trigger.Equals("OnBatchEnd", StringComparison.OrdinalIgnoreCase))
                         && !string.IsNullOrWhiteSpace(m.TriggerTagKey))
                .Select(m => (m.TargetTable, RowGroup: m.RowGroup ?? "", m.TriggerTagKey))
                .Distinct();

            foreach (var (table, rowGroup, trigger) in triggerGroups)
            {
                var resets = actions.Any(a =>
                    a.Enabled
                    && a.TargetTable.Equals(table, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(a.RowGroup ?? "", rowGroup, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(a.TagKey, trigger, StringComparison.OrdinalIgnoreCase)
                    && a.Value.Trim() is "0" or "false" or "False");

                if (!resets)
                    problems.Add(
                        $"Mapping group {table}/{rowGroup} fires on the rising edge of " +
                        $"'{trigger}' but no enabled post-action resets that tag to 0. " +
                        $"The trigger will latch high and the group will never fire again.");
            }
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Handshake validation could not run. Configuration was not checked.");
            return;
        }

        if (problems.Count == 0)
        {
            _log.LogInformation("Handshake validation passed: every post-action resolves and " +
                                "every OnTrigger group resets its own trigger tag.");
            return;
        }

        foreach (var p in problems)
            _log.LogCritical("HANDSHAKE CONFIG FAULT: {Problem}", p);

        _log.LogCritical(
            "{Count} handshake configuration fault(s) found. Batches WILL be lost silently. " +
            "Run db/09_postaction_handshake_fix.sql, then restart.", problems.Count);

        if (_failFast)
        {
            _log.LogCritical("Ccs:Service:FailFastOnHandshakeError is true - stopping.");
            _lifetime.StopApplication();
        }
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;

    /// <summary>Mirrors the coercion in DynamicMappingSink.RunPostActionsAsync exactly.</summary>
    private static bool TryParseValue(string value, string valueType, out string why)
    {
        why = string.Empty;
        switch (valueType?.ToLowerInvariant())
        {
            case "bool":
                return true;   // sink falls back to `value == "1"`, never throws
            case "double":
                if (double.TryParse(value, System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out _)) return true;
                why = "not a valid invariant-culture double";
                return false;
            case "string":
                return true;
            default:   // Int
                if (int.TryParse(value, System.Globalization.NumberStyles.Integer,
                        System.Globalization.CultureInfo.InvariantCulture, out _)) return true;
                why = "not a valid invariant-culture integer (the sink defaults to Int parsing)";
                return false;
        }
    }
}