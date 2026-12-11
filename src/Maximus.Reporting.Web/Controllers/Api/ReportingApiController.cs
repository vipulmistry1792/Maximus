using System.Data;
using Maximus.AI;
using Maximus.DigitalTwin;
using Maximus.Predictive;
using Maximus.Reporting.Engine.Abstractions;
using Maximus.Reporting.Engine.Analytics;
using Maximus.Reporting.Engine.Compliance;
using Maximus.Reporting.Engine.Configuration;
using Maximus.Reporting.Engine.Dashboards;
using Maximus.Reporting.Engine.Data;
using Maximus.Reporting.Engine.Documents;
using Maximus.Reporting.Engine.Import;
using Maximus.Reporting.Engine.Logbooks;
using Maximus.Reporting.Engine.Mobile;
using Maximus.Reporting.Engine.Packaging;
using Maximus.Reporting.Engine.Reports;
using Maximus.Reporting.Engine.Scheduling;
using Maximus.Reporting.Engine.Security;
using Microsoft.AspNetCore.Mvc;

namespace Maximus.Reporting.Web.Controllers.Api;

[ApiController]
[Route("api")]
public sealed class ReportingApiController : ControllerBase
{
    private readonly UnifiedReportingConfig _config;
    private readonly IDataSourceRegistry _registry;
    private readonly CatalogLoader _catalogLoader;
    private readonly UniversalReportExecutor _executor;
    private readonly DashboardDataExecutor _dashboardExecutor;
    private readonly UniversalReportFactory _factory;
    private readonly TemplateImportService _importer;
    private readonly AuditChainService _auditChain;
    private readonly SignatureAndSnapshotService _signService;
    private readonly LogbookService _logbookService;
    private readonly TenantIsolationService _isolation;
    private readonly DocumentManagementService _docs;

    public ReportingApiController(
        UnifiedReportingConfig config,
        IDataSourceRegistry registry,
        CatalogLoader catalogLoader,
        UniversalReportExecutor executor,
        DashboardDataExecutor dashboardExecutor,
        UniversalReportFactory factory,
        TemplateImportService importer,
        AuditChainService auditChain,
        SignatureAndSnapshotService signService,
        LogbookService logbookService,
        TenantIsolationService? isolation = null,
        DocumentManagementService? docs = null)
    {
        _config = config;
        _registry = registry;
        _catalogLoader = catalogLoader;
        _executor = executor;
        _dashboardExecutor = dashboardExecutor;
        _factory = factory;
        _importer = importer;
        _auditChain = auditChain;
        _signService = signService;
        _logbookService = logbookService;
        _isolation = isolation ?? new TenantIsolationService();
        _docs = docs ?? new DocumentManagementService();
    }

    private TenantContext ResolveTenantContext()
    {
        if (User?.Identity?.IsAuthenticated == true)
        {
            var roles = User.Claims.Where(c => c.Type == System.Security.Claims.ClaimTypes.Role).Select(c => c.Value);
            var ctx = new TenantContext
            {
                UserName = User.Identity.Name ?? "user",
                IsAuthenticated = true,
                Roles = new HashSet<string>(roles, StringComparer.OrdinalIgnoreCase)
            };
            if (long.TryParse(Request?.Headers["X-Maximus-SiteId"].FirstOrDefault(), out var sid))
            {
                ctx.ActiveSiteId = sid;
                ctx.AllowedSiteIds.Add(sid);
            }
            return ctx;
        }

        // Support explicit test/header context when auth middleware is disabled in local dev,
        // defaulting to authenticated local Viewer unless explicit roles/site headers are supplied.
        var hdrUser = Request?.Headers["X-Maximus-User"].FirstOrDefault();
        var hdrRoles = Request?.Headers["X-Maximus-Roles"].FirstOrDefault();
        var hdrSite = Request?.Headers["X-Maximus-SiteId"].FirstOrDefault();

        var resolved = new TenantContext
        {
            UserName = string.IsNullOrWhiteSpace(hdrUser) ? "local-operator" : hdrUser!,
            IsAuthenticated = true,
            Roles = string.IsNullOrWhiteSpace(hdrRoles)
                ? new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Operator" }
                : new HashSet<string>(hdrRoles!.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()), StringComparer.OrdinalIgnoreCase)
        };

        if (long.TryParse(hdrSite, out var siteId))
        {
            resolved.ActiveSiteId = siteId;
            resolved.AllowedSiteIds.Add(siteId);
        }
        return resolved;
    }

    [HttpGet("reports/catalog")]
    public async Task<IActionResult> GetCatalog(CancellationToken ct)
    {
        var ctx = ResolveTenantContext();
        var items = (await _catalogLoader.LoadReportCatalogAsync(_config, ct))
            .Where(r => r.ShowInWeb && _isolation.AuthorizeReportAccess(ctx, r, ReportActionPermission.View).Allowed)
            .OrderBy(r => r.SortOrder)
            .ToList();
        return Ok(items);
    }

    [HttpGet("datasources")]
    public IActionResult GetDataSources()
    {
        var ctx = ResolveTenantContext();
        var list = _registry.GetAll()
            .Where(d => _isolation.AuthorizeDataSourceAccess(ctx, d).Allowed)
            .Select(d => new
            {
                d.DataSourceKey,
                d.DisplayName,
                ProviderType = d.ProviderType.ToString(),
                d.UtcOffsetMinutes,
                d.CommandTimeoutSeconds,
                d.SiteConfigurationId,
                d.IsReadOnly,
                d.IsActive
            });
        return Ok(list);
    }

    [HttpPost("datasources/{key}/test")]
    public async Task<IActionResult> TestDataSource(string key, CancellationToken ct)
    {
        if (!_registry.TryGet(key, out _))
            return NotFound(new { error = $"DataSource '{key}' not found." });

        var result = await _registry.TestAsync(key, ct);
        return Ok(result);
    }

    [HttpGet("datasources/{key}/tables")]
    public async Task<IActionResult> DiscoverTables(string key, CancellationToken ct)
    {
        if (!_registry.TryGet(key, out _))
            return NotFound(new { error = $"DataSource '{key}' not found." });

        var tables = await _registry.DiscoverTablesAsync(key, ct);
        return Ok(tables);
    }

    [HttpGet("datasources/{key}/columns")]
    public async Task<IActionResult> DiscoverColumns(string key, [FromQuery] string table, CancellationToken ct)
    {
        if (!_registry.TryGet(key, out _))
            return NotFound(new { error = $"DataSource '{key}' not found." });

        var cols = await _registry.DiscoverColumnsAsync(key, table, ct);
        return Ok(cols);
    }

    [HttpPost("reports/{key}/query")]
    public async Task<IActionResult> QueryReportList(
        string key,
        [FromBody] Dictionary<string, object?>? parameters,
        CancellationToken ct)
    {
        var report = _config.Reports.FirstOrDefault(r =>
            r.ReportKey.Equals(key, StringComparison.OrdinalIgnoreCase));
        if (report == null)
            return NotFound(new { error = $"Report '{key}' not found." });

        if (string.IsNullOrWhiteSpace(report.ListQuerySql))
            return Ok(new { columns = report.GridColumns, rows = Array.Empty<object>() });

        var res = await _registry.ExecuteAsync(new QueryExecutionRequest
        {
            DataSourceKey = report.ListDataSourceKey,
            QueryText = report.ListQuerySql!,
            Parameters = parameters ?? new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
        }, ct);

        var rows = new List<Dictionary<string, object?>>(res.Table.Rows.Count);
        foreach (DataRow dr in res.Table.Rows)
        {
            var dict = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            foreach (DataColumn col in res.Table.Columns)
                dict[col.ColumnName] = dr[col] is DBNull ? null : dr[col];
            rows.Add(dict);
        }

        return Ok(new
        {
            reportKey = report.ReportKey,
            dataSourceKey = res.DataSourceKey,
            usedFailover = res.UsedFailover,
            elapsedMs = res.ElapsedMs,
            columns = report.GridColumns,
            rows
        });
    }

    [HttpPost("reports/{key}/payload")]
    public async Task<IActionResult> LoadReportPayload(
        string key,
        [FromBody] Dictionary<string, object?>? parameters,
        [FromQuery] string? templateKey,
        CancellationToken ct)
    {
        var payload = await _executor.LoadPayloadAsync(key, parameters, templateKey, User.Identity?.Name, ct);
        var tables = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        foreach (var kv in payload.DynamicTables)
            tables[kv.Key] = ToRows(kv.Value);

        return Ok(new
        {
            payload.ReportKey,
            payload.DisplayTitle,
            payload.TemplateKey,
            payload.BatchId,
            payload.LotNo,
            payload.Machine,
            payload.IsApproved,
            header = payload.Raw,
            diagnostics = payload.Diagnostics,
            tables
        });
    }

    [HttpGet("dashboards")]
    public async Task<IActionResult> GetDashboards(CancellationToken ct)
    {
        var list = await _catalogLoader.LoadDashboardsAsync(ct);
        return Ok(list);
    }

    [HttpPost("dashboards/execute")]
    public async Task<IActionResult> ExecuteDashboard(
        [FromBody] DashboardDefinition dashboard,
        CancellationToken ct)
    {
        var exec = await _dashboardExecutor.ExecuteAsync(dashboard, null, ct);
        var widgets = exec.Widgets.Select(w => new
        {
            w.WidgetKey,
            w.Title,
            widgetType = w.WidgetType.ToString(),
            w.ElapsedMs,
            w.UsedFailover,
            w.Error,
            rows = ToRows(w.Data)
        });
        return Ok(new { exec.DashboardKey, exec.Title, exec.ExecutedUtc, widgets });
    }

    [HttpPost("reports/{key}/export")]
    public async Task<IActionResult> ExportReport(
        string key,
        [FromBody] Dictionary<string, object?>? parameters,
        [FromQuery] string format = "pdf",
        [FromQuery] string? templateKey = null,
        CancellationToken ct = default)
    {
        var ctx = ResolveTenantContext();
        var reportEntry = (await _catalogLoader.LoadReportCatalogAsync(_config, ct))
            .FirstOrDefault(r => r.ReportKey.Equals(key, StringComparison.OrdinalIgnoreCase));
        if (reportEntry != null)
        {
            var decision = _isolation.AuthorizeReportAccess(ctx, reportEntry, ReportActionPermission.Export);
            if (!decision.Allowed)
                return StatusCode(403, new { error = decision.Reason });
        }

        var payload = await _executor.LoadPayloadAsync(key, parameters, templateKey, ctx.UserName, ct);
        var doc = _factory.CreateReport(payload);
        var res = UniversalReportFactory.Export(doc, format);
        Response.Headers["X-Report-Sha256"] = res.Sha256Hex;
        return File(res.Bytes, res.ContentType, $"{key}{res.FileExtension}");
    }

    [HttpPost("studio/import-sample")]
    public async Task<IActionResult> ImportSample(
        IFormFile file,
        [FromForm] string? dataSourceKey,
        [FromForm] string? tableName,
        CancellationToken ct)
    {
        if (file == null || file.Length == 0)
            return BadRequest(new { error = "Please upload an Excel (.xlsx), PDF (.pdf), or Image (.jpg/.png) file." });

        using var stream = file.OpenReadStream();
        var result = await _importer.ImportSampleAsync(
            stream,
            file.FileName,
            file.ContentType,
            dataSourceKey,
            tableName,
            _factory.TemplateDirectory,
            ct);

        return Ok(new
        {
            result.Blueprint,
            result.DraftTemplate,
            result.SavedRepxPath
        });
    }

    [HttpPost("reports/{key}/sign")]
    public IActionResult SignReport(string key, [FromBody] SignatureRequest request)
    {
        request.ReportKey = key;
        if (string.IsNullOrWhiteSpace(request.SignedByUser))
            request.SignedByUser = User.Identity?.Name ?? string.Empty;

        var record = _signService.ApplySignature(request);
        return Ok(record);
    }

    [HttpPost("logbooks/{key}/entries")]
    public async Task<IActionResult> CreateLogbookEntry(
        string key,
        [FromBody] LogbookEntryInput input,
        CancellationToken ct)
    {
        input.LogbookKey = key;
        if (string.IsNullOrWhiteSpace(input.EnteredBy))
            input.EnteredBy = User.Identity?.Name ?? string.Empty;

        var saved = await _logbookService.CreateSignedEntrySqlAsync(input, ct);
        return Ok(saved);
    }

    [HttpGet("compliance/verify-audit")]
    public async Task<IActionResult> VerifyAuditChain(CancellationToken ct)
    {
        var result = await _auditChain.VerifySqlChainAsync(ct);
        return Ok(result);
    }

    public sealed class TestQueryRequest
    {
        public string DataSourceKey { get; set; } = "Maximus_Primary";
        public string QuerySql { get; set; } = string.Empty;
    }

    [HttpPost("studio/test-query")]
    public async Task<IActionResult> TestQuery([FromBody] TestQueryRequest req, CancellationToken ct)
    {
        var check = ReadOnlySqlValidator.Validate(req.QuerySql);
        if (!check.IsValid)
            return BadRequest(new { error = check.ErrorMessage });

        var res = await _registry.ExecuteAsync(new QueryExecutionRequest
        {
            DataSourceKey = req.DataSourceKey,
            QueryText = req.QuerySql
        }, ct);

        var columns = res.Table.Columns.Cast<DataColumn>()
            .Select(c => new { c.ColumnName, DataType = c.DataType.Name });

        return Ok(new
        {
            res.DataSourceKey,
            res.ElapsedMs,
            res.UsedFailover,
            res.RowCount,
            columns,
            rows = ToRows(res.Table).Take(50)
        });
    }

    [HttpGet("studio/package/export")]
    public async Task<IActionResult> ExportPackage(CancellationToken ct)
    {
        var dashboards = await _catalogLoader.LoadDashboardsAsync(ct);
        var bytes = PackageBundleService.ExportPackage(
            _config,
            dashboards: dashboards,
            repxDirectory: _factory.TemplateDirectory,
            exportedBy: User.Identity?.Name);

        return File(bytes, "application/zip", $"maximus_{DateTime.UtcNow:yyyyMMdd_HHmm}.maxpkg");
    }

    [HttpPost("studio/package/import")]
    public IActionResult ImportPackage(IFormFile file)
    {
        if (file == null || file.Length == 0)
            return BadRequest(new { error = "Please upload a .maxpkg or .zip file." });

        using var stream = file.OpenReadStream();
        var imported = PackageBundleService.ImportPackage(stream, _factory.TemplateDirectory);
        return Ok(imported);
    }

    [HttpPost("analytics/oee")]
    public IActionResult CalculateOee([FromBody] OeeRunInput input) =>
        Ok(EnergyAndOeeCalculator.ComputeOee(input));

    [HttpPost("scheduler/run-now")]
    public async Task<IActionResult> RunScheduleNow(
        [FromBody] ReportScheduleDefinition schedule,
        [FromServices] ReportSchedulerEngine? scheduler = null,
        CancellationToken ct = default)
    {
        var runner = scheduler ?? new ReportSchedulerEngine(_executor, _factory);
        var windowKey = DateTime.UtcNow.ToString("yyyyMMdd_HHmm");
        var res = await runner.ExecuteScheduleAsync(schedule, windowKey, "WebPortal", ct: ct);
        return Ok(res);
    }

    [HttpGet("documents")]
    public IActionResult ListDocuments()
    {
        var ctx = ResolveTenantContext();
        var list = _docs.ListAll(ctx.IsSuperAdmin ? null : ctx.ActiveSiteId)
            .Select(d => new { d.DocumentKey, d.Title, d.Category, d.EquipmentCode, d.Revision, Status = d.Status.ToString(), d.Sha256Hex, d.EffectiveFromUtc, d.RetainUntilUtc });
        return Ok(list);
    }

    [HttpPost("documents/{key}/approve")]
    public IActionResult ApproveDocument(string key, [FromQuery] int revision = 1)
    {
        var ctx = ResolveTenantContext();
        var approved = _docs.ApproveAndMakeEffective(key, revision, ctx.UserName);
        return Ok(new { approved.DocumentKey, approved.Revision, Status = approved.Status.ToString(), approved.EffectiveFromUtc, approved.RetainUntilUtc });
    }

    [HttpGet("documents/{key}/download")]
    public IActionResult DownloadDocument(string key, [FromQuery] int? revision = null)
    {
        var ctx = ResolveTenantContext();
        var doc = _docs.AccessVerifiedDocument(key, revision, ctx.UserName, "Download", "Web");
        Response.Headers["X-Document-Sha256"] = doc.Sha256Hex;
        return File(doc.FileBytes, doc.ContentType, doc.FileName);
    }

    [HttpGet("mobile/qr/{equipmentCode}")]
    public async Task<IActionResult> MobileQrLookup(string equipmentCode, CancellationToken ct)
    {
        var ctx = ResolveTenantContext();
        var docs = _docs.LookupByEquipment(equipmentCode)
            .Select(d => new { d.DocumentKey, d.Title, d.Category, d.Revision, d.Sha256Hex });
        var reports = (await _catalogLoader.LoadReportCatalogAsync(_config, ct))
            .Where(r => _isolation.AuthorizeReportAccess(ctx, r, ReportActionPermission.View).Allowed)
            .Select(r => new { r.ReportKey, r.DisplayName, r.Category });

        return Ok(new { equipmentCode, documents = docs, reports });
    }

    public sealed class MfaVerifyRequest
    {
        public string SecretBase64 { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
    }

    [HttpPost("mobile/mfa/verify")]
    public IActionResult VerifyMobileMfa([FromBody] MfaVerifyRequest req)
    {
        var secret = Convert.FromBase64String(req.SecretBase64);
        var valid = MobileSecurityService.ValidateTotpCode(secret, req.Code, DateTimeOffset.UtcNow);
        return Ok(new { valid });
    }

    [HttpGet("ai/search")]
    public async Task<IActionResult> AiNaturalLanguageSearch(
        [FromQuery] string q,
        [FromServices] AiReportingAssistantService? ai = null,
        CancellationToken ct = default)
    {
        var ctx = ResolveTenantContext();
        var assistant = ai ?? new AiReportingAssistantService();
        var catalog = (await _catalogLoader.LoadReportCatalogAsync(_config, ct))
            .Where(r => _isolation.AuthorizeReportAccess(ctx, r, ReportActionPermission.View).Allowed);

        var matches = assistant.SearchReportsByNaturalLanguage(q, catalog, ctx.UserName);
        return Ok(new { query = q, isAdvisoryOnly = true, matches });
    }

    [HttpPost("ai/summarize/{key}")]
    public async Task<IActionResult> AiSummarizeReport(
        string key,
        [FromBody] Dictionary<string, object?>? parameters,
        [FromServices] AiReportingAssistantService? ai = null,
        CancellationToken ct = default)
    {
        var ctx = ResolveTenantContext();
        var payload = await _executor.LoadPayloadAsync(key, parameters, null, ctx.UserName, ct);
        var assistant = ai ?? new AiReportingAssistantService();
        var summary = await assistant.SummarizePayloadAsync(payload, ctx.UserName, ct);
        return Ok(summary);
    }

    [HttpPost("predictive/risk")]
    public IActionResult EvaluateEquipmentRisk(
        [FromQuery] string equipmentCode,
        [FromQuery] double currentRatio,
        [FromQuery] double tempRatio,
        [FromQuery] double alarmsPerShift,
        [FromServices] PredictiveAnalyticsEngine? predictive = null)
    {
        var engine = predictive ?? new PredictiveAnalyticsEngine();
        var output = engine.EvaluateFailureRisk("RISK-DEFAULT", 1, equipmentCode, currentRatio, tempRatio, alarmsPerShift);
        return Ok(output);
    }

    [HttpGet("twin/tree")]
    public IActionResult GetDigitalTwinTree([FromServices] DigitalTwinService twin)
    {
        var ctx = ResolveTenantContext();
        return Ok(twin.GetHierarchyTree(ctx.IsSuperAdmin ? null : ctx.ActiveSiteId));
    }

    [HttpGet("twin/{twinKey}/state")]
    public IActionResult GetDigitalTwinState(string twinKey, [FromServices] DigitalTwinService twin) =>
        Ok(twin.GetLiveSnapshot(twinKey));

    [HttpGet("twin/{twinKey}/playback")]
    public IActionResult GetDigitalTwinPlayback(
        string twinKey,
        [FromQuery] DateTimeOffset fromUtc,
        [FromQuery] DateTimeOffset toUtc,
        [FromServices] DigitalTwinService twin) =>
        Ok(twin.BuildHistoricalPlayback(twinKey, fromUtc, toUtc));

    private static List<Dictionary<string, object?>> ToRows(DataTable table)
    {
        var rows = new List<Dictionary<string, object?>>(table.Rows.Count);
        foreach (DataRow dr in table.Rows)
        {
            var dict = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            foreach (DataColumn col in table.Columns)
                dict[col.ColumnName] = dr[col] is DBNull ? null : dr[col];
            rows.Add(dict);
        }
        return rows;
    }
}
