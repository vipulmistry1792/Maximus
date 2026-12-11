using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Maximus.AI.Agent;
using Maximus.Core.Security;
using Maximus.DigitalTwin;
using Maximus.Predictive;
using Maximus.Reporting.Engine.Abstractions;
using Maximus.Reporting.Engine.Analytics;
using Maximus.Reporting.Engine.Compliance;
using Maximus.Reporting.Engine.Configuration;
using Maximus.Reporting.Engine.Dashboards;
using Maximus.Reporting.Engine.Data;
using Maximus.Reporting.Engine.Documents;
using Maximus.Reporting.Engine.Logbooks;
using Maximus.Reporting.Engine.Reports;
using Maximus.Reporting.Engine.Scheduling;
using Maximus.Reporting.Engine.Security;

namespace Maximus.AI.Tools;

internal static class ToolTenantHelper
{
    public static TenantContext BuildEffectiveTenant(AgentExecutionContext ctx)
    {
        if (ctx.Tenant != null) return ctx.Tenant;
        return new TenantContext
        {
            UserName = ctx.Principal.UserName,
            IsAuthenticated = ctx.Principal.IsAuthenticated,
            Roles = new HashSet<string>(ctx.Principal.Roles, StringComparer.OrdinalIgnoreCase)
        };
    }

    public static string? GetOptionalString(IReadOnlyDictionary<string, object?> args, string key) =>
        args.TryGetValue(key, out var val) && val != null && !string.IsNullOrWhiteSpace(val.ToString())
            ? val.ToString()!.Trim()
            : null;

    public static int GetInt(IReadOnlyDictionary<string, object?> args, string key, int fallback) =>
        args.TryGetValue(key, out var val) && val != null && int.TryParse(Convert.ToString(val, CultureInfo.InvariantCulture), out var parsed)
            ? parsed
            : fallback;

    public static double GetDouble(IReadOnlyDictionary<string, object?> args, string key, double fallback) =>
        args.TryGetValue(key, out var val) && val != null && double.TryParse(Convert.ToString(val, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : fallback;

    public static IReadOnlyList<Dictionary<string, object?>> ToRows(DataTable table, int maxRows = 50)
    {
        var list = new List<Dictionary<string, object?>>();
        int limit = Math.Min(maxRows, table.Rows.Count);
        for (int i = 0; i < limit; i++)
        {
            var row = table.Rows[i];
            var dict = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            foreach (DataColumn col in table.Columns)
                dict[col.ColumnName] = row[col] == DBNull.Value ? null : row[col];
            list.Add(dict);
        }
        return list;
    }
}

public sealed class SearchReportsTool : IAgentTool
{
    private readonly UnifiedReportingConfig _config;
    private readonly CatalogLoader _catalogLoader;
    private readonly AiReportingAssistantService _assistant;
    private readonly TenantIsolationService _isolation;

    public SearchReportsTool(
        UnifiedReportingConfig config,
        CatalogLoader catalogLoader,
        AiReportingAssistantService assistant,
        TenantIsolationService? isolation = null)
    {
        _config = config;
        _catalogLoader = catalogLoader;
        _assistant = assistant;
        _isolation = isolation ?? new TenantIsolationService();
    }

    public AgentToolDefinition Definition { get; } = new()
    {
        Name = "reports.search",
        Module = "Reports",
        Category = "Search",
        Description = "Search configured reports using natural-language keywords.",
        Keywords = new[] { "find report", "search report", "reports", "catalog", "bmr", "cleaning", "pending" },
        RequiredPermissions = new[] { CcsPermissions.ReportsView },
        RiskTier = AgentRiskTier.Read,
        IsIdempotentRead = true,
        Parameters = new[]
        {
            new AgentParameterSchema { Name = "query", Type = "string", Required = true, Description = "Natural language search phrase or keyword" }
        }
    };

    public async Task<AgentToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, AgentExecutionContext context)
    {
        var query = ToolTenantHelper.GetOptionalString(arguments, "query") ?? string.Empty;
        var catalog = await _catalogLoader.LoadReportCatalogAsync(_config, context.CancellationToken).ConfigureAwait(false);
        var tenant = ToolTenantHelper.BuildEffectiveTenant(context);

        var permitted = catalog
            .Where(r => _isolation.AuthorizeReportAccess(tenant, r, ReportActionPermission.View).Allowed)
            .ToList();

        var matches = _assistant.SearchReportsByNaturalLanguage(query, permitted, context.Principal.UserName);
        if (matches.Count == 0 && permitted.Count > 0 && query.Contains("all", StringComparison.OrdinalIgnoreCase))
        {
            var all = permitted.Select(r => new NaturalLanguageSearchMatch
            {
                ReportKey = r.ReportKey,
                DisplayName = r.DisplayName,
                Category = r.Category,
                Score = 1.0,
                MatchedReason = "Catalog listing"
            }).ToList();
            return AgentToolResult.Ok($"Found {all.Count} permitted report(s).", all);
        }

        return AgentToolResult.Ok(
            matches.Count > 0
                ? $"Found {matches.Count} matching report(s): {string.Join(", ", matches.Take(5).Select(m => m.ReportKey))}."
                : "No permitted reports matched that query.",
            matches);
    }
}

public sealed class QueryReportRecordsTool : IAgentTool
{
    private readonly UnifiedReportingConfig _config;
    private readonly CatalogLoader _catalogLoader;
    private readonly UniversalReportExecutor _executor;
    private readonly TenantIsolationService _isolation;

    public QueryReportRecordsTool(
        UnifiedReportingConfig config,
        CatalogLoader catalogLoader,
        UniversalReportExecutor executor,
        TenantIsolationService? isolation = null)
    {
        _config = config;
        _catalogLoader = catalogLoader;
        _executor = executor;
        _isolation = isolation ?? new TenantIsolationService();
    }

    public AgentToolDefinition Definition { get; } = new()
    {
        Name = "reports.query_records",
        Module = "Reports",
        Category = "Read",
        Description = "Query batch/shift/logbook records for a specific reportKey.",
        Keywords = new[] { "query records", "list batches", "filter records", "report rows", "pending transactions" },
        RequiredPermissions = new[] { CcsPermissions.ReportsView },
        RiskTier = AgentRiskTier.Read,
        IsIdempotentRead = true,
        Parameters = new[]
        {
            new AgentParameterSchema { Name = "reportKey", Type = "string", Required = true, Description = "Report catalog key" },
            new AgentParameterSchema { Name = "batchId", Type = "string", Required = false, Description = "Optional Batch ID filter" },
            new AgentParameterSchema { Name = "machine", Type = "string", Required = false, Description = "Optional machine code filter" }
        }
    };

    public async Task<AgentToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, AgentExecutionContext context)
    {
        var key = ToolTenantHelper.GetOptionalString(arguments, "reportKey")!;
        var catalog = await _catalogLoader.LoadReportCatalogAsync(_config, context.CancellationToken).ConfigureAwait(false);
        var entry = catalog.FirstOrDefault(r => r.ReportKey.Equals(key, StringComparison.OrdinalIgnoreCase));
        if (entry == null)
            return AgentToolResult.Fail("NOT_FOUND", $"Report '{key}' was not found in the catalog.");

        var tenant = ToolTenantHelper.BuildEffectiveTenant(context);
        var decision = _isolation.AuthorizeReportAccess(tenant, entry, ReportActionPermission.View);
        if (!decision.Allowed)
            return AgentToolResult.Fail("TENANT_DENIED", decision.Reason);

        var p = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        _isolation.BindTenantParameters(tenant, p);
        var batchId = ToolTenantHelper.GetOptionalString(arguments, "batchId");
        if (batchId != null) p["batchId"] = batchId;
        var machine = ToolTenantHelper.GetOptionalString(arguments, "machine");
        if (machine != null) p["machine"] = machine;

        var res = await _executor.QueryListAsync(key, p, context.CancellationToken).ConfigureAwait(false);
        var rows = ToolTenantHelper.ToRows(res.Rows, 50);
        return AgentToolResult.Ok($"Queried '{key}': {res.Rows.Rows.Count} row(s) returned in {res.ElapsedMs} ms.", rows);
    }
}

public sealed class GenerateAndSummarizeReportTool : IAgentTool
{
    private readonly UnifiedReportingConfig _config;
    private readonly CatalogLoader _catalogLoader;
    private readonly UniversalReportExecutor _executor;
    private readonly AiReportingAssistantService _assistant;
    private readonly TenantIsolationService _isolation;

    public GenerateAndSummarizeReportTool(
        UnifiedReportingConfig config,
        CatalogLoader catalogLoader,
        UniversalReportExecutor executor,
        AiReportingAssistantService assistant,
        TenantIsolationService? isolation = null)
    {
        _config = config;
        _catalogLoader = catalogLoader;
        _executor = executor;
        _assistant = assistant;
        _isolation = isolation ?? new TenantIsolationService();
    }

    public AgentToolDefinition Definition { get; } = new()
    {
        Name = "reports.generate_and_summarize",
        Module = "Reports",
        Category = "Generate",
        Description = "Load full report payload and generate an advisory redacted summary.",
        Keywords = new[] { "generate report", "summarize report", "summary", "batch report", "payload" },
        RequiredPermissions = new[] { CcsPermissions.ReportsView },
        RiskTier = AgentRiskTier.Compute,
        IsIdempotentRead = true,
        Parameters = new[]
        {
            new AgentParameterSchema { Name = "reportKey", Type = "string", Required = true, Description = "Report catalog key" },
            new AgentParameterSchema { Name = "batchId", Type = "string", Required = false, Description = "Batch ID for BatchScoped reports" }
        }
    };

    public async Task<AgentToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, AgentExecutionContext context)
    {
        var key = ToolTenantHelper.GetOptionalString(arguments, "reportKey")!;
        var catalog = await _catalogLoader.LoadReportCatalogAsync(_config, context.CancellationToken).ConfigureAwait(false);
        var entry = catalog.FirstOrDefault(r => r.ReportKey.Equals(key, StringComparison.OrdinalIgnoreCase));
        var tenant = ToolTenantHelper.BuildEffectiveTenant(context);

        if (entry != null)
        {
            var decision = _isolation.AuthorizeReportAccess(tenant, entry, ReportActionPermission.View);
            if (!decision.Allowed)
                return AgentToolResult.Fail("TENANT_DENIED", decision.Reason);
        }

        var p = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        _isolation.BindTenantParameters(tenant, p);
        var batchId = ToolTenantHelper.GetOptionalString(arguments, "batchId");
        if (batchId != null) p["batchId"] = batchId;

        var payload = await _executor.LoadPayloadAsync(key, p, null, context.Principal.UserName, context.CancellationToken).ConfigureAwait(false);
        var insight = await _assistant.SummarizePayloadAsync(payload, context.Principal.UserName, context.CancellationToken).ConfigureAwait(false);

        return AgentToolResult.Ok(insight.SummaryText, new
        {
            payload.ReportKey,
            payload.DisplayTitle,
            payload.BatchId,
            payload.IsApproved,
            insight.AuditId,
            insight.Highlights,
            insight.Disclaimer
        });
    }
}

public sealed class ExportReportDocumentTool : IAgentTool
{
    private readonly UnifiedReportingConfig _config;
    private readonly CatalogLoader _catalogLoader;
    private readonly UniversalReportExecutor _executor;
    private readonly UniversalReportFactory _factory;
    private readonly TenantIsolationService _isolation;

    public ExportReportDocumentTool(
        UnifiedReportingConfig config,
        CatalogLoader catalogLoader,
        UniversalReportExecutor executor,
        UniversalReportFactory factory,
        TenantIsolationService? isolation = null)
    {
        _config = config;
        _catalogLoader = catalogLoader;
        _executor = executor;
        _factory = factory;
        _isolation = isolation ?? new TenantIsolationService();
    }

    public AgentToolDefinition Definition { get; } = new()
    {
        Name = "reports.export_document",
        Module = "Reports",
        Category = "Export",
        Description = "Render and export a report to PDF, XLSX, CSV, or schema.",
        Keywords = new[] { "export", "pdf", "excel", "xlsx", "download report" },
        RequiredPermissions = new[] { CcsPermissions.ReportsView, CcsPermissions.ReportsExport },
        RiskTier = AgentRiskTier.Read,
        IsIdempotentRead = true,
        Parameters = new[]
        {
            new AgentParameterSchema { Name = "reportKey", Type = "string", Required = true, Description = "Report catalog key" },
            new AgentParameterSchema { Name = "format", Type = "string", Required = false, DefaultValue = "pdf", AllowedValues = new[] { "pdf", "xlsx", "csv" }, Description = "Export format" },
            new AgentParameterSchema { Name = "batchId", Type = "string", Required = false, Description = "Optional Batch ID" }
        }
    };

    public async Task<AgentToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, AgentExecutionContext context)
    {
        var key = ToolTenantHelper.GetOptionalString(arguments, "reportKey")!;
        var format = ToolTenantHelper.GetOptionalString(arguments, "format") ?? "pdf";
        var tenant = ToolTenantHelper.BuildEffectiveTenant(context);

        var catalog = await _catalogLoader.LoadReportCatalogAsync(_config, context.CancellationToken).ConfigureAwait(false);
        var entry = catalog.FirstOrDefault(r => r.ReportKey.Equals(key, StringComparison.OrdinalIgnoreCase));
        if (entry != null)
        {
            var decision = _isolation.AuthorizeReportAccess(tenant, entry, ReportActionPermission.Export);
            if (!decision.Allowed)
                return AgentToolResult.Fail("TENANT_DENIED", decision.Reason);
        }

        var p = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        _isolation.BindTenantParameters(tenant, p);
        var batchId = ToolTenantHelper.GetOptionalString(arguments, "batchId");
        if (batchId != null) p["batchId"] = batchId;

        var payload = await _executor.LoadPayloadAsync(key, p, null, context.Principal.UserName, context.CancellationToken).ConfigureAwait(false);
        using var doc = _factory.CreateReport(payload);
        var export = UniversalReportFactory.Export(doc, format);

        return AgentToolResult.Ok(
            $"Exported '{key}' as {format.ToUpperInvariant()} ({export.Bytes.Length} bytes, SHA-256: {export.Sha256Hex[..Math.Min(12, export.Sha256Hex.Length)]}...).",
            new
            {
                payload.ReportKey,
                export.ContentType,
                export.FileExtension,
                export.Sha256Hex,
                ByteCount = export.Bytes.Length
            });
    }
}

public sealed class InspectDataSourcesTool : IAgentTool
{
    private readonly IDataSourceRegistry _registry;
    private readonly TenantIsolationService _isolation;

    public InspectDataSourcesTool(IDataSourceRegistry registry, TenantIsolationService? isolation = null)
    {
        _registry = registry;
        _isolation = isolation ?? new TenantIsolationService();
    }

    public AgentToolDefinition Definition { get; } = new()
    {
        Name = "datasources.inspect_schema",
        Module = "DataSources",
        Category = "Read",
        Description = "List authorized DataSources or discover tables/columns on a named DataSource.",
        Keywords = new[] { "datasource", "schema", "tables", "columns", "database" },
        RequiredPermissions = new[] { CcsPermissions.ConfigurationView },
        RiskTier = AgentRiskTier.Read,
        IsIdempotentRead = true,
        Parameters = new[]
        {
            new AgentParameterSchema { Name = "dataSourceKey", Type = "string", Required = false, Description = "Optional DataSource key to discover tables" },
            new AgentParameterSchema { Name = "tableName", Type = "string", Required = false, Description = "Optional table name to inspect columns" }
        }
    };

    public async Task<AgentToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, AgentExecutionContext context)
    {
        var tenant = ToolTenantHelper.BuildEffectiveTenant(context);
        var dsKey = ToolTenantHelper.GetOptionalString(arguments, "dataSourceKey");
        var table = ToolTenantHelper.GetOptionalString(arguments, "tableName");

        if (string.IsNullOrWhiteSpace(dsKey))
        {
            var permitted = _registry.GetAll()
                .Where(ds => _isolation.AuthorizeDataSourceAccess(tenant, ds).Allowed)
                .Select(ds => new { ds.DataSourceKey, ds.DisplayName, ProviderType = ds.ProviderType.ToString(), ds.SiteConfigurationId })
                .ToList();
            return AgentToolResult.Ok($"Found {permitted.Count} authorized DataSource(s).", permitted);
        }

        if (!_registry.TryGet(dsKey, out var def) || def == null)
            return AgentToolResult.Fail("NOT_FOUND", $"DataSource '{dsKey}' not found.");

        var decision = _isolation.AuthorizeDataSourceAccess(tenant, def);
        if (!decision.Allowed)
            return AgentToolResult.Fail("TENANT_DENIED", decision.Reason);

        if (!string.IsNullOrWhiteSpace(table))
        {
            var cols = await _registry.DiscoverColumnsAsync(dsKey, table, context.CancellationToken).ConfigureAwait(false);
            return AgentToolResult.Ok($"Discovered {cols.Count} column(s) on '{dsKey}.{table}'.", cols);
        }

        var tables = await _registry.DiscoverTablesAsync(dsKey, context.CancellationToken).ConfigureAwait(false);
        return AgentToolResult.Ok($"Discovered {tables.Count} table(s) on '{dsKey}'.", tables);
    }
}

public sealed class ExecuteDashboardTool : IAgentTool
{
    private readonly CatalogLoader _catalogLoader;
    private readonly DashboardDataExecutor _dashboardExecutor;

    public ExecuteDashboardTool(CatalogLoader catalogLoader, DashboardDataExecutor dashboardExecutor)
    {
        _catalogLoader = catalogLoader;
        _dashboardExecutor = dashboardExecutor;
    }

    public AgentToolDefinition Definition { get; } = new()
    {
        Name = "dashboards.get_kpis",
        Module = "Dashboards",
        Category = "Read",
        Description = "List or execute configured operational dashboards and widget KPIs.",
        Keywords = new[] { "dashboard", "kpi", "kpis", "metrics", "overview", "performance" },
        RequiredPermissions = new[] { CcsPermissions.ReportsView },
        RiskTier = AgentRiskTier.Compute,
        IsIdempotentRead = true,
        Parameters = new[]
        {
            new AgentParameterSchema { Name = "dashboardKey", Type = "string", Required = false, Description = "Optional DashboardKey to execute; lists available dashboards if omitted" }
        }
    };

    public async Task<AgentToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, AgentExecutionContext context)
    {
        var dashboards = await _catalogLoader.LoadDashboardsAsync(context.CancellationToken).ConfigureAwait(false);
        var key = ToolTenantHelper.GetOptionalString(arguments, "dashboardKey");

        if (string.IsNullOrWhiteSpace(key))
        {
            var list = dashboards.Select(d => new { d.DashboardKey, d.Title, WidgetCount = d.Widgets.Count }).ToList();
            return AgentToolResult.Ok($"Found {list.Count} dashboard(s).", list);
        }

        var target = dashboards.FirstOrDefault(d => d.DashboardKey.Equals(key, StringComparison.OrdinalIgnoreCase));
        if (target == null)
            return AgentToolResult.Fail("NOT_FOUND", $"Dashboard '{key}' was not found.");

        var exec = await _dashboardExecutor.ExecuteAsync(target, null, context.CancellationToken).ConfigureAwait(false);
        return AgentToolResult.Ok(
            $"Executed dashboard '{exec.Title}' ({exec.Widgets.Count} widget(s)).",
            new
            {
                exec.DashboardKey,
                exec.Title,
                exec.ExecutedUtc,
                Widgets = exec.Widgets.Select(w => new { w.WidgetKey, w.Title, w.Error, Rows = ToolTenantHelper.ToRows(w.Data, 20) })
            });
    }
}

public sealed class CalculateOeeTool : IAgentTool
{
    public AgentToolDefinition Definition { get; } = new()
    {
        Name = "analytics.calculate_oee",
        Module = "EnergyAndOEE",
        Category = "Calculate",
        Description = "Calculate OEE (Availability, Performance, Quality, OEE %) for a production run.",
        Keywords = new[] { "oee", "availability", "yield", "downtime", "throughput" },
        RequiredPermissions = new[] { CcsPermissions.ReportsView },
        RiskTier = AgentRiskTier.Compute,
        IsIdempotentRead = true,
        Parameters = new[]
        {
            new AgentParameterSchema { Name = "equipmentCode", Type = "string", Required = false, DefaultValue = "LINE-01", Description = "Equipment code" },
            new AgentParameterSchema { Name = "plannedMinutes", Type = "double", Required = true, Description = "Planned production minutes (>0)" },
            new AgentParameterSchema { Name = "downtimeMinutes", Type = "double", Required = false, DefaultValue = 0.0, Description = "Downtime minutes" },
            new AgentParameterSchema { Name = "idealCycleTimeSeconds", Type = "double", Required = true, Description = "Ideal cycle time per unit (seconds)" },
            new AgentParameterSchema { Name = "totalCount", Type = "int", Required = true, Description = "Total produced count" },
            new AgentParameterSchema { Name = "goodCount", Type = "int", Required = true, Description = "Good output count" }
        }
    };

    public Task<AgentToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, AgentExecutionContext context)
    {
        var input = new OeeRunInput
        {
            EquipmentCode = ToolTenantHelper.GetOptionalString(arguments, "equipmentCode") ?? "LINE-01",
            PlannedProductionMinutes = ToolTenantHelper.GetDouble(arguments, "plannedMinutes", 0),
            DowntimeMinutes = ToolTenantHelper.GetDouble(arguments, "downtimeMinutes", 0),
            IdealCycleTimeSeconds = ToolTenantHelper.GetDouble(arguments, "idealCycleTimeSeconds", 0),
            TotalCount = ToolTenantHelper.GetInt(arguments, "totalCount", 0),
            GoodCount = ToolTenantHelper.GetInt(arguments, "goodCount", 0)
        };

        var res = EnergyAndOeeCalculator.ComputeOee(input);
        return Task.FromResult(AgentToolResult.Ok(
            $"OEE for {res.EquipmentCode}: {res.OeePct:0.0}% (Availability {res.AvailabilityPct:0.0}%, Performance {res.PerformancePct:0.0}%, Quality {res.QualityPct:0.0}%).",
            res));
    }
}

public sealed class EvaluatePredictiveRiskTool : IAgentTool
{
    private readonly PredictiveAnalyticsEngine _predictive;

    public EvaluatePredictiveRiskTool(PredictiveAnalyticsEngine predictive) => _predictive = predictive;

    public AgentToolDefinition Definition { get; } = new()
    {
        Name = "predictive.evaluate_risk",
        Module = "Predictive",
        Category = "Calculate",
        Description = "Compute advisory equipment failure risk score (strictly read-only advisory).",
        Keywords = new[] { "predictive", "failure risk", "risk score", "anomaly", "maintenance forecast" },
        RequiredPermissions = new[] { CcsPermissions.ReportsView },
        RiskTier = AgentRiskTier.Compute,
        IsIdempotentRead = true,
        Parameters = new[]
        {
            new AgentParameterSchema { Name = "equipmentCode", Type = "string", Required = true, Description = "Target equipment code" },
            new AgentParameterSchema { Name = "motorCurrentRatio", Type = "double", Required = false, DefaultValue = 1.0, Description = "Ratio of actual/rated current" },
            new AgentParameterSchema { Name = "tempRiseRatio", Type = "double", Required = false, DefaultValue = 1.0, Description = "Ratio of actual/nominal temp rise" },
            new AgentParameterSchema { Name = "alarmFrequencyPerShift", Type = "double", Required = false, DefaultValue = 0.0, Description = "Alarms raised per shift" }
        }
    };

    public Task<AgentToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, AgentExecutionContext context)
    {
        var eq = ToolTenantHelper.GetOptionalString(arguments, "equipmentCode")!;
        var curr = ToolTenantHelper.GetDouble(arguments, "motorCurrentRatio", 1.0);
        var temp = ToolTenantHelper.GetDouble(arguments, "tempRiseRatio", 1.0);
        var alarms = ToolTenantHelper.GetDouble(arguments, "alarmFrequencyPerShift", 0.0);

        var advisory = _predictive.EvaluateFailureRisk("DEFAULT-RISK", 1, eq, curr, temp, alarms);
        return Task.FromResult(AgentToolResult.Ok($"[{advisory.Severity}] {advisory.Summary} {advisory.RecommendedAction}", advisory));
    }
}

public sealed class DigitalTwinStateTool : IAgentTool
{
    private readonly DigitalTwinService _twin;

    public DigitalTwinStateTool(DigitalTwinService twin) => _twin = twin;

    public AgentToolDefinition Definition { get; } = new()
    {
        Name = "twin.get_live_state",
        Module = "DigitalTwin",
        Category = "Read",
        Description = "Read digital twin hierarchy or live snapshot for an equipment node (read-only).",
        Keywords = new[] { "digital twin", "twin", "equipment state", "hierarchy", "live machine" },
        RequiredPermissions = new[] { CcsPermissions.DevicesView },
        RiskTier = AgentRiskTier.Read,
        IsIdempotentRead = true,
        Parameters = new[]
        {
            new AgentParameterSchema { Name = "twinKey", Type = "string", Required = false, Description = "Optional TwinKey; returns hierarchy tree if omitted" }
        }
    };

    public Task<AgentToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, AgentExecutionContext context)
    {
        var twinKey = ToolTenantHelper.GetOptionalString(arguments, "twinKey");
        if (string.IsNullOrWhiteSpace(twinKey))
        {
            var tree = _twin.GetHierarchyTree(context.Tenant?.ActiveSiteId);
            return Task.FromResult(AgentToolResult.Ok($"Retrieved digital twin hierarchy with {tree.Count} root node(s).", tree));
        }

        try
        {
            var snap = _twin.GetLiveSnapshot(twinKey);
            return Task.FromResult(AgentToolResult.Ok(
                $"Twin '{snap.DisplayName}' state: {snap.HealthState} (ActiveAlarms={snap.ActiveAlarmCount}, kW={snap.CurrentKw?.ToString("0.0") ?? "n/a"}, HasStaleData={snap.HasStaleData}).",
                snap));
        }
        catch (KeyNotFoundException ex)
        {
            return Task.FromResult(AgentToolResult.Fail("NOT_FOUND", ex.Message));
        }
    }
}

public sealed class VerifyAuditChainTool : IAgentTool
{
    private readonly AuditChainService _auditChain;

    public VerifyAuditChainTool(AuditChainService auditChain) => _auditChain = auditChain;

    public AgentToolDefinition Definition { get; } = new()
    {
        Name = "compliance.verify_audit_chain",
        Module = "Compliance",
        Category = "Verify",
        Description = "Verify cryptographic SHA-256 hash chain integrity over AuditHistory.",
        Keywords = new[] { "verify audit", "audit chain", "part 11", "integrity", "tamper check" },
        RequiredPermissions = new[] { CcsPermissions.AuditView },
        RiskTier = AgentRiskTier.Read,
        IsIdempotentRead = true,
        Parameters = Array.Empty<AgentParameterSchema>()
    };

    public async Task<AgentToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, AgentExecutionContext context)
    {
        var res = await _auditChain.VerifySqlChainAsync(context.CancellationToken).ConfigureAwait(false);
        return res.IsValid
            ? AgentToolResult.Ok($"Audit chain valid ({res.TotalRecordsChecked} record(s) verified). {res.Message}", res)
            : AgentToolResult.Fail("AUDIT_CHAIN_BROKEN", res.Message);
    }
}

public sealed class ListControlledDocumentsTool : IAgentTool
{
    private readonly DocumentManagementService _docs;

    public ListControlledDocumentsTool(DocumentManagementService docs) => _docs = docs;

    public AgentToolDefinition Definition { get; } = new()
    {
        Name = "documents.list_controlled",
        Module = "Documents",
        Category = "Read",
        Description = "List controlled SOP and validation documents accessible to the user's site.",
        Keywords = new[] { "sop", "document", "controlled document", "validation doc" },
        RequiredPermissions = new[] { CcsPermissions.ReportsView },
        RiskTier = AgentRiskTier.Read,
        IsIdempotentRead = true,
        Parameters = new[]
        {
            new AgentParameterSchema { Name = "equipmentCode", Type = "string", Required = false, Description = "Optional equipment filter" }
        }
    };

    public Task<AgentToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, AgentExecutionContext context)
    {
        var eq = ToolTenantHelper.GetOptionalString(arguments, "equipmentCode");
        var list = string.IsNullOrWhiteSpace(eq)
            ? _docs.ListAll(context.Tenant?.ActiveSiteId)
            : _docs.LookupByEquipment(eq);

        var summary = list.Select(d => new { d.DocumentKey, d.Title, d.Category, d.Revision, Status = d.Status.ToString(), d.Sha256Hex }).ToList();
        return Task.FromResult(AgentToolResult.Ok($"Found {summary.Count} controlled document(s).", summary));
    }
}

public sealed class CreateLogbookEntryTool : IAgentTool
{
    private readonly LogbookService _logbook;

    public CreateLogbookEntryTool(LogbookService logbook) => _logbook = logbook;

    public AgentToolDefinition Definition { get; } = new()
    {
        Name = "logbooks.create_entry",
        Module = "Logbooks",
        Category = "Create",
        Description = "Create an attributed electronic logbook entry (requires human confirmation).",
        Keywords = new[] { "logbook entry", "create logbook", "add logbook", "record cleaning", "log maintenance" },
        RequiredPermissions = new[] { CcsPermissions.ReportsExport },
        RiskTier = AgentRiskTier.Mutating,
        RequiresConfirmation = true,
        IsIdempotentRead = false,
        Parameters = new[]
        {
            new AgentParameterSchema { Name = "logbookKey", Type = "string", Required = true, Description = "Target logbook key" },
            new AgentParameterSchema { Name = "activityType", Type = "string", Required = true, Description = "Activity type (e.g., Cleaning, Calibration, Operation)" },
            new AgentParameterSchema { Name = "equipmentCode", Type = "string", Required = false, Description = "Equipment code" },
            new AgentParameterSchema { Name = "batchId", Type = "string", Required = false, Description = "Related Batch ID" },
            new AgentParameterSchema { Name = "remarks", Type = "string", Required = false, Description = "Operator remarks" }
        }
    };

    public async Task<AgentToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, AgentExecutionContext context)
    {
        var input = new LogbookEntryInput
        {
            LogbookKey = ToolTenantHelper.GetOptionalString(arguments, "logbookKey")!,
            ActivityType = ToolTenantHelper.GetOptionalString(arguments, "activityType")!,
            EquipmentCode = ToolTenantHelper.GetOptionalString(arguments, "equipmentCode"),
            BatchId = ToolTenantHelper.GetOptionalString(arguments, "batchId"),
            Remarks = ToolTenantHelper.GetOptionalString(arguments, "remarks"),
            EnteredBy = context.Principal.UserName,
            EnteredMeaning = "Entered via Confirmed AI Assistant"
        };

        var saved = await _logbook.CreateSignedEntrySqlAsync(input, context.CancellationToken).ConfigureAwait(false);
        return AgentToolResult.Ok(
            $"Created logbook entry Id={saved.Id} in '{saved.LogbookKey}' by {saved.EnteredBy} (Hash={saved.SignatureHash[..Math.Min(12, saved.SignatureHash.Length)]}...).",
            saved);
    }
}

public sealed class TriggerReportScheduleTool : IAgentTool
{
    private readonly ReportSchedulerEngine _scheduler;

    public TriggerReportScheduleTool(ReportSchedulerEngine scheduler) => _scheduler = scheduler;

    public AgentToolDefinition Definition { get; } = new()
    {
        Name = "scheduler.trigger_job",
        Module = "Scheduler",
        Category = "Process",
        Description = "Execute a scheduled report job immediately with idempotency tracking (requires confirmation).",
        Keywords = new[] { "run schedule", "trigger schedule", "scheduled report", "scheduler run" },
        RequiredPermissions = new[] { CcsPermissions.ConfigurationUpdate },
        RiskTier = AgentRiskTier.Mutating,
        RequiresConfirmation = true,
        IsIdempotentRead = false,
        Parameters = new[]
        {
            new AgentParameterSchema { Name = "scheduleKey", Type = "string", Required = true, Description = "Schedule identifier" },
            new AgentParameterSchema { Name = "reportKey", Type = "string", Required = true, Description = "Target report catalog key" },
            new AgentParameterSchema { Name = "format", Type = "string", Required = false, DefaultValue = "pdf", AllowedValues = new[] { "pdf", "xlsx", "csv" }, Description = "Export format" }
        }
    };

    public async Task<AgentToolResult> ExecuteAsync(IReadOnlyDictionary<string, object?> arguments, AgentExecutionContext context)
    {
        var def = new ReportScheduleDefinition
        {
            ScheduleKey = ToolTenantHelper.GetOptionalString(arguments, "scheduleKey")!,
            ReportKey = ToolTenantHelper.GetOptionalString(arguments, "reportKey")!,
            OutputFormatsCsv = (ToolTenantHelper.GetOptionalString(arguments, "format") ?? "PDF").ToUpperInvariant(),
            IsActive = true
        };

        var windowKey = DateTime.UtcNow.ToString("yyyyMMdd_HHmm", CultureInfo.InvariantCulture);
        var run = await _scheduler.ExecuteScheduleAsync(def, windowKey, $"Agent:{context.Principal.UserName}", ct: context.CancellationToken).ConfigureAwait(false);

        return string.Equals(run.Status, "Failed", StringComparison.OrdinalIgnoreCase)
            ? AgentToolResult.Fail("SCHEDULE_FAILED", run.ErrorMessage ?? "Schedule execution failed.")
            : AgentToolResult.Ok($"Schedule '{run.ScheduleKey}' finished with status '{run.Status}'.", run);
    }
}
