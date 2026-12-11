using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Maximus.AI.Agent;
using Maximus.Core.Domain.Entities;
using Maximus.Core.Security;
using Maximus.Infrastructure.Sql.Context;
using Maximus.Licensing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Maximus.ConfigUI.Services;

internal static class ConfigUiToolHelper
{
    public static string? GetOptionalString(IReadOnlyDictionary<string, object?> args, string key) =>
        args.TryGetValue(key, out var val) && val != null && !string.IsNullOrWhiteSpace(val.ToString())
            ? val.ToString()!.Trim()
            : null;

    public static long? GetLong(IReadOnlyDictionary<string, object?> args, string key)
    {
        if (!args.TryGetValue(key, out var val) || val == null) return null;
        return long.TryParse(Convert.ToString(val, CultureInfo.InvariantCulture), out var parsed) ? parsed : null;
    }

    public static bool? GetBool(IReadOnlyDictionary<string, object?> args, string key)
    {
        if (!args.TryGetValue(key, out var val) || val == null) return null;
        return bool.TryParse(Convert.ToString(val, CultureInfo.InvariantCulture), out var parsed) ? parsed : null;
    }

    public static DateTime GetDateOrFallback(IReadOnlyDictionary<string, object?> args, string key, DateTime fallback)
    {
        var raw = GetOptionalString(args, key);
        if (string.IsNullOrWhiteSpace(raw)) return fallback;
        return DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var dt) ? dt.Date : fallback;
    }
}

public sealed class ListServersTool : IAgentTool
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ISecretProtectionService _secrets;

    public ListServersTool(IServiceScopeFactory scopeFactory, ISecretProtectionService secrets)
    {
        _scopeFactory = scopeFactory;
        _secrets = secrets;
    }

    public AgentToolDefinition Definition { get; } = new()
    {
        Name = "config.list_servers",
        Module = "Servers",
        Category = "Read",
        Description = "List configured OPC UA/DA, Siemens S7, and Modbus server connections (redacted).",
        Keywords = new[] { "server", "servers", "opc", "modbus", "s7", "protocol", "endpoint" },
        RequiredPermissions = new[] { CcsPermissions.ConfigurationView },
        RiskTier = AgentRiskTier.Read,
        IsIdempotentRead = true
    };

    public async Task<AgentToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, AgentExecutionContext context)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CcsDbContext>();

        var servers = await db.ServerConfiguration.AsNoTracking()
            .OrderBy(s => s.ServerId)
            .Select(s => new
            {
                s.Id,
                s.ServerId,
                s.Name,
                s.Protocol,
                Endpoint = _secrets.RedactSecrets(s.EndpointUrl),
                s.Enabled
            })
            .ToListAsync(context.CancellationToken)
            .ConfigureAwait(false);

        return AgentToolResult.Ok($"Found {servers.Count} configured server(s).", servers);
    }
}

public sealed class SearchTagsTool : IAgentTool
{
    private readonly IServiceScopeFactory _scopeFactory;
    public SearchTagsTool(IServiceScopeFactory scopeFactory) => _scopeFactory = scopeFactory;

    public AgentToolDefinition Definition { get; } = new()
    {
        Name = "config.search_tags",
        Module = "Tags",
        Category = "Search",
        Description = "Search TagMaster entries by tag key, device, or description.",
        Keywords = new[] { "tag", "tags", "search tags", "find tag", "point", "register" },
        RequiredPermissions = new[] { CcsPermissions.TagsRead },
        RiskTier = AgentRiskTier.Read,
        IsIdempotentRead = true,
        Parameters = new[]
        {
            new AgentParameterSchema { Name = "query", Type = "string", Required = false, Description = "Optional search text" },
            new AgentParameterSchema { Name = "device", Type = "string", Required = false, Description = "Optional device ID filter" }
        }
    };

    public async Task<AgentToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, AgentExecutionContext context)
    {
        var q = ConfigUiToolHelper.GetOptionalString(arguments, "query");
        var dev = ConfigUiToolHelper.GetOptionalString(arguments, "device");

        await using var scope = _scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CcsDbContext>();

        var qry = db.TagMaster.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(dev))
            qry = qry.Where(t => t.DeviceKey.Contains(dev));
        if (!string.IsNullOrWhiteSpace(q) && !q.Equals("all", StringComparison.OrdinalIgnoreCase))
            qry = qry.Where(t => (t.TagKey != null && t.TagKey.Contains(q)) || t.Name.Contains(q));

        var tags = await qry
            .OrderBy(t => t.TagKey)
            .Take(50)
            .Select(t => new { t.Id, t.TagKey, t.DeviceKey, t.Units, t.Enabled, t.Name })
            .ToListAsync(context.CancellationToken)
            .ConfigureAwait(false);

        return AgentToolResult.Ok($"Found {tags.Count} tag(s).", tags);
    }
}

public sealed class ActiveAlarmsTool : IAgentTool
{
    private readonly IServiceScopeFactory _scopeFactory;
    public ActiveAlarmsTool(IServiceScopeFactory scopeFactory) => _scopeFactory = scopeFactory;

    public AgentToolDefinition Definition { get; } = new()
    {
        Name = "alarms.get_active",
        Module = "Alarms",
        Category = "Read",
        Description = "List currently active (uncleared) process and write alarms.",
        Keywords = new[] { "alarm", "alarms", "active alarm", "open alarms", "faults" },
        RequiredPermissions = new[] { CcsPermissions.AlarmsView },
        RiskTier = AgentRiskTier.Read,
        IsIdempotentRead = true
    };

    public async Task<AgentToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, AgentExecutionContext context)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CcsDbContext>();

        var active = (await db.AlarmHistory.AsNoTracking()
            .Where(a => a.ClearedUtc == null)
            .OrderByDescending(a => a.Id)
            .Take(50)
            .Select(a => new { a.Id, a.TagName, a.Machine, a.State, a.Message, a.RaisedUtc, a.AckedBy })
            .ToListAsync(context.CancellationToken)
            .ConfigureAwait(false))
            .OrderByDescending(a => a.RaisedUtc)
            .ToList();

        return AgentToolResult.Ok($"Found {active.Count} active alarm(s).", active);
    }
}

public sealed class WriteFailuresDiagnoseTool : IAgentTool
{
    private readonly IServiceScopeFactory _scopeFactory;
    public WriteFailuresDiagnoseTool(IServiceScopeFactory scopeFactory) => _scopeFactory = scopeFactory;

    public AgentToolDefinition Definition { get; } = new()
    {
        Name = "write_failures.diagnose",
        Module = "WriteFailures",
        Category = "Read",
        Description = "List open write-failure alarms (State=900) and mapped target tables lacking failure actions.",
        Keywords = new[] { "write failure", "write failures", "uncovered", "dead letter", "batch loss" },
        RequiredPermissions = new[] { CcsPermissions.ConfigurationView },
        RiskTier = AgentRiskTier.Read,
        IsIdempotentRead = true
    };

    public async Task<AgentToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, AgentExecutionContext context)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CcsDbContext>();

        var openFaults = (await db.AlarmHistory.AsNoTracking()
            .Where(a => a.ClearedUtc == null && a.State == 900)
            .OrderByDescending(a => a.Id)
            .Take(25)
            .Select(a => new { a.Id, a.TagName, a.Message, a.RaisedUtc })
            .ToListAsync(context.CancellationToken)
            .ConfigureAwait(false))
            .OrderByDescending(a => a.RaisedUtc)
            .ToList();

        var mappedTables = await db.TagWriteMapping.AsNoTracking()
            .Where(x => x.Enabled)
            .Select(x => x.TargetTable)
            .Distinct()
            .ToListAsync(context.CancellationToken)
            .ConfigureAwait(false);

        var covered = (await db.WriteFailureAction.AsNoTracking()
            .Where(r => r.Enabled)
            .Select(r => r.TargetTable)
            .ToListAsync(context.CancellationToken)
            .ConfigureAwait(false))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var uncovered = mappedTables.Where(t => !covered.Contains(t)).OrderBy(t => t).ToList();

        return AgentToolResult.Ok(
            $"Write-Failure Diagnostics: {openFaults.Count} open fault alarm(s), {uncovered.Count} uncovered mapped table(s).",
            new { OpenFaults = openFaults, UncoveredTables = uncovered });
    }
}

public sealed class LiveTagSnapshotTool : IAgentTool
{
    private readonly IServiceScopeFactory _scopeFactory;
    public LiveTagSnapshotTool(IServiceScopeFactory scopeFactory) => _scopeFactory = scopeFactory;

    public AgentToolDefinition Definition { get; } = new()
    {
        Name = "monitor.live_tags",
        Module = "LiveMonitor",
        Category = "Read",
        Description = "Read most recent logged TagHistory samples for plant tags.",
        Keywords = new[] { "live monitor", "live tags", "latest values", "telemetry", "tag history" },
        RequiredPermissions = new[] { CcsPermissions.TagsRead },
        RiskTier = AgentRiskTier.Read,
        IsIdempotentRead = true,
        Parameters = new[]
        {
            new AgentParameterSchema { Name = "tagKey", Type = "string", Required = false, Description = "Optional tag filter" }
        }
    };

    public async Task<AgentToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, AgentExecutionContext context)
    {
        var filter = ConfigUiToolHelper.GetOptionalString(arguments, "tagKey");
        await using var scope = _scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CcsDbContext>();

        var query = db.TagHistory.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(filter))
            query = query.Where(h => h.TagName.Contains(filter));

        var latest = (await query
            .OrderByDescending(h => h.Id)
            .Take(40)
            .Select(h => new { h.TagName, h.Machine, h.Value, h.StringValue, h.Quality, h.SourceTimestampUtc })
            .ToListAsync(context.CancellationToken)
            .ConfigureAwait(false))
            .OrderByDescending(h => h.SourceTimestampUtc)
            .ToList();

        return AgentToolResult.Ok($"Retrieved {latest.Count} recent tag sample(s).", latest);
    }
}

public sealed class ConfigEnergySummaryTool : IAgentTool
{
    private readonly IServiceScopeFactory _scopeFactory;
    public ConfigEnergySummaryTool(IServiceScopeFactory scopeFactory) => _scopeFactory = scopeFactory;

    public AgentToolDefinition Definition { get; } = new()
    {
        Name = "analytics.energy_summary",
        Module = "Energy",
        Category = "Calculate",
        Description = "Compute shift-wise and meter-wise energy consumption (kWh, cost, CO2, peak kW).",
        Keywords = new[] { "energy", "kwh", "power", "meter", "co2", "tariff", "shift energy" },
        RequiredPermissions = new[] { CcsPermissions.ReportsView },
        RiskTier = AgentRiskTier.Compute,
        IsIdempotentRead = true,
        Parameters = new[]
        {
            new AgentParameterSchema { Name = "fromDate", Type = "string", Required = false, Description = "Start date YYYY-MM-DD (defaults today - 7d)" },
            new AgentParameterSchema { Name = "toDate", Type = "string", Required = false, Description = "End date YYYY-MM-DD (defaults today)" },
            new AgentParameterSchema { Name = "meterCode", Type = "string", Required = false, Description = "Optional meter code" }
        }
    };

    public async Task<AgentToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, AgentExecutionContext context)
    {
        var today = DateTime.Today;
        var from = ConfigUiToolHelper.GetDateOrFallback(arguments, "fromDate", today.AddDays(-7));
        var to = ConfigUiToolHelper.GetDateOrFallback(arguments, "toDate", today);
        var meter = ConfigUiToolHelper.GetOptionalString(arguments, "meterCode");

        await using var scope = _scopeFactory.CreateAsyncScope();
        var energy = scope.ServiceProvider.GetRequiredService<EnergyAnalyticsService>();
        var rows = await energy.QueryShiftAnalyticsAsync(from, to, null, null, meter, context.CancellationToken).ConfigureAwait(false);

        var totalKwh = rows.Sum(r => r.ConsumptionKwh);
        var totalCo2 = rows.Sum(r => r.Co2Kg);
        return AgentToolResult.Ok(
            $"Energy analytics ({from:yyyy-MM-dd} to {to:yyyy-MM-dd}): {rows.Count} shift-meter row(s), total {totalKwh:0.##} kWh, {totalCo2:0.##} kg CO2.",
            rows);
    }
}

public sealed class ListTemplatesTool : IAgentTool
{
    private readonly IServiceScopeFactory _scopeFactory;
    public ListTemplatesTool(IServiceScopeFactory scopeFactory) => _scopeFactory = scopeFactory;

    public AgentToolDefinition Definition { get; } = new()
    {
        Name = "templates.list_configured",
        Module = "Templates",
        Category = "Read",
        Description = "List configured ReportTemplate definitions and active revisions.",
        Keywords = new[] { "template", "templates", "report template", "revisions" },
        RequiredPermissions = new[] { CcsPermissions.ReportsView },
        RiskTier = AgentRiskTier.Read,
        IsIdempotentRead = true
    };

    public async Task<AgentToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, AgentExecutionContext context)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CcsDbContext>();

        var templates = await db.ReportTemplate.AsNoTracking()
            .OrderBy(t => t.RecipeType).ThenBy(t => t.Name)
            .Select(t => new { t.Id, t.TemplateKey, t.Name, t.RecipeType, t.Revision, t.IsActive, t.IsDefault })
            .ToListAsync(context.CancellationToken)
            .ConfigureAwait(false);

        return AgentToolResult.Ok($"Found {templates.Count} configured report template(s).", templates);
    }
}

public sealed class ValidateMappingsTool : IAgentTool
{
    private readonly IServiceScopeFactory _scopeFactory;
    public ValidateMappingsTool(IServiceScopeFactory scopeFactory) => _scopeFactory = scopeFactory;

    public AgentToolDefinition Definition { get; } = new()
    {
        Name = "config.validate_mappings",
        Module = "Mappings",
        Category = "Verify",
        Description = "Validate all TagWriteMapping row groups against GMP idempotency and trigger safety rules.",
        Keywords = new[] { "validate mapping", "mappings", "idempotency", "mapping check" },
        RequiredPermissions = new[] { CcsPermissions.ConfigurationView },
        RiskTier = AgentRiskTier.Read,
        IsIdempotentRead = true
    };

    public async Task<AgentToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, AgentExecutionContext context)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CcsDbContext>();
        var validator = scope.ServiceProvider.GetRequiredService<MappingValidator>();

        var enabled = await db.TagWriteMapping.AsNoTracking()
            .Where(m => m.Enabled)
            .ToListAsync(context.CancellationToken)
            .ConfigureAwait(false);

        var allFindings = new List<object>();
        int errorCount = 0;
        foreach (var m in enabled)
        {
            var findings = await validator.ValidateAsync(m, context.CancellationToken).ConfigureAwait(false);
            foreach (var f in findings)
            {
                if (f.IsError) errorCount++;
                allFindings.Add(new { m.Id, m.TargetTable, m.RowGroup, f.Field, f.Message, f.IsError });
            }
        }

        return AgentToolResult.Ok(
            $"Validated {enabled.Count} enabled mapping(s): {errorCount} error(s), {allFindings.Count - errorCount} warning(s).",
            allFindings);
    }
}

public sealed class AcknowledgeWriteFailureTool : IAgentTool
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILicenseService? _license;

    public AcknowledgeWriteFailureTool(IServiceScopeFactory scopeFactory, ILicenseService? license = null)
    {
        _scopeFactory = scopeFactory;
        _license = license;
    }

    public AgentToolDefinition Definition { get; } = new()
    {
        Name = "config.acknowledge_write_failure",
        Module = "WriteFailures",
        Category = "Approve",
        Description = "Acknowledge and clear an open write-failure alarm by AlarmHistory Id with audit event (requires confirmation).",
        Keywords = new[] { "acknowledge", "clear write failure", "ack alarm", "acknowledge fault" },
        RequiredPermissions = new[] { CcsPermissions.AlarmsAcknowledge, CcsPermissions.ConfigurationUpdate },
        RiskTier = AgentRiskTier.Mutating,
        RequiresConfirmation = true,
        IsIdempotentRead = false,
        Parameters = new[]
        {
            new AgentParameterSchema { Name = "alarmId", Type = "int", Required = true, Description = "AlarmHistory row Id to acknowledge" },
            new AgentParameterSchema { Name = "reason", Type = "string", Required = true, Description = "Operator/Engineer justification reason" }
        }
    };

    public async Task<AgentToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, AgentExecutionContext context)
    {
        _license?.EnsureValid();

        var alarmId = ConfigUiToolHelper.GetLong(arguments, "alarmId");
        var reason = ConfigUiToolHelper.GetOptionalString(arguments, "reason");
        if (!alarmId.HasValue || string.IsNullOrWhiteSpace(reason))
            return AgentToolResult.Fail("VALIDATION_ERROR", "Both alarmId and reason are required.");

        await using var scope = _scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CcsDbContext>();

        var alarm = await db.AlarmHistory.FindAsync(new object?[] { alarmId.Value }, context.CancellationToken).ConfigureAwait(false);
        if (alarm == null)
            return AgentToolResult.Fail("NOT_FOUND", $"AlarmHistory #{alarmId.Value} was not found.");

        if (alarm.ClearedUtc != null)
            return AgentToolResult.Fail("ALREADY_CLEARED", $"AlarmHistory #{alarmId.Value} is already cleared.");

        var now = DateTimeOffset.UtcNow;
        var user = context.Principal.UserName;
        alarm.AckedBy = user;
        alarm.AckedUtc = now;
        alarm.ClearedUtc = now;

        var msg = $"Write-failure alarm #{alarm.Id} on {alarm.TagName} acknowledged by {user} via AI Agent. Reason: {reason}";
        db.EventHistory.Add(new EventHistory
        {
            Source = "ConfigUiAgent",
            EventType = "WriteFailureAcknowledged",
            Message = msg.Length <= 512 ? msg : msg[..512],
            Severity = 8,
            OccurredUtc = now,
            CreatedAtUtc = now,
            CreatedBy = user
        });

        await db.SaveChangesAsync(context.CancellationToken).ConfigureAwait(false);
        return AgentToolResult.Ok($"Acknowledged and cleared alarm #{alarm.Id} on '{alarm.TagName}'.", new { alarm.Id, alarm.TagName, alarm.AckedBy, alarm.ClearedUtc });
    }
}

public sealed class ToggleTagEnabledTool : IAgentTool
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILicenseService? _license;

    public ToggleTagEnabledTool(IServiceScopeFactory scopeFactory, ILicenseService? license = null)
    {
        _scopeFactory = scopeFactory;
        _license = license;
    }

    public AgentToolDefinition Definition { get; } = new()
    {
        Name = "config.toggle_tag_enabled",
        Module = "Tags",
        Category = "Update",
        Description = "Enable or disable a tag in TagMaster (requires confirmation).",
        Keywords = new[] { "toggle tag", "enable tag", "disable tag" },
        RequiredPermissions = new[] { CcsPermissions.ConfigurationUpdate },
        RiskTier = AgentRiskTier.Mutating,
        RequiresConfirmation = true,
        IsIdempotentRead = false,
        Parameters = new[]
        {
            new AgentParameterSchema { Name = "tagKey", Type = "string", Required = true, Description = "Exact TagKey" },
            new AgentParameterSchema { Name = "enabled", Type = "bool", Required = true, Description = "true to enable, false to disable" }
        }
    };

    public async Task<AgentToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, AgentExecutionContext context)
    {
        _license?.EnsureValid();

        var tagKey = ConfigUiToolHelper.GetOptionalString(arguments, "tagKey");
        var enabled = ConfigUiToolHelper.GetBool(arguments, "enabled");
        if (string.IsNullOrWhiteSpace(tagKey) || !enabled.HasValue)
            return AgentToolResult.Fail("VALIDATION_ERROR", "Both tagKey and enabled (true/false) are required.");

        await using var scope = _scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CcsDbContext>();

        var tag = await db.TagMaster.FirstOrDefaultAsync(t => t.TagKey == tagKey, context.CancellationToken).ConfigureAwait(false);
        if (tag == null)
            return AgentToolResult.Fail("NOT_FOUND", $"Tag '{tagKey}' was not found.");

        bool previous = tag.Enabled;
        tag.Enabled = enabled.Value;
        await db.SaveChangesAsync(context.CancellationToken).ConfigureAwait(false);

        return AgentToolResult.Ok($"Tag '{tag.TagKey}' Enabled updated from {previous} to {tag.Enabled}.", new { tag.Id, tag.TagKey, tag.Enabled });
    }
}

public static class ConfigUiAgentToolFactory
{
    public static void RegisterConfigUiTools(
        AgentToolRegistry registry,
        IServiceScopeFactory scopeFactory,
        ISecretProtectionService secrets,
        ILicenseService? license = null)
    {
        registry.Register(new ListServersTool(scopeFactory, secrets));
        registry.Register(new SearchTagsTool(scopeFactory));
        registry.Register(new ActiveAlarmsTool(scopeFactory));
        registry.Register(new WriteFailuresDiagnoseTool(scopeFactory));
        registry.Register(new LiveTagSnapshotTool(scopeFactory));
        registry.Register(new ConfigEnergySummaryTool(scopeFactory));
        registry.Register(new ListTemplatesTool(scopeFactory));
        registry.Register(new ValidateMappingsTool(scopeFactory));
        registry.Register(new AcknowledgeWriteFailureTool(scopeFactory, license));
        registry.Register(new ToggleTagEnabledTool(scopeFactory, license));
    }
}
