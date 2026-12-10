using System.Data;
using Dapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Maximus.Configuration;
using Maximus.Core.Domain.Entities;
using Maximus.Core.Enums;
using Maximus.Infrastructure.Sql.Context;
using Maximus.Reporting.Desktop.Configuration;

namespace Maximus.Reporting.Desktop.Data;

/// <summary>
/// Dapper-based reader. Uses the EF Core context only to obtain the live DbConnection,
/// then issues explicit, parameterised SQL so results are provider-portable and the
/// wide external tables can be read with SELECT *. The four external report tables are
/// resolved from a fixed whitelist keyed by recipe type, so the table name is never
/// user-supplied (no injection surface).
///
/// <para><b>Two databases, two clocks.</b> <see cref="LoadAsync"/> establishes the batch
/// window once — <c>[StartTime, EndTime]</c> in local wall-clock time, taken from
/// <c>BatchHistory</c> (or the external <c>Seq_Start_Date</c>/<c>Seq_End_Date</c>) — and
/// then hands that same window to both auxiliary readers:</para>
/// <list type="bullet">
///   <item><description><b>Alarms</b> via <see cref="IAlarmReader"/> against the CCS
///   database, applied in LOCAL time (offset 0).</description></item>
///   <item><description><b>Audit trail</b> via <see cref="IAuditTrailReader"/> against the
///   separate WinCC audit database, shifted by <c>-330</c> minutes inside the SQL to
///   reach the UTC basis of <c>cl_traildata.DateTime</c>.</description></item>
/// </list>
///
/// <para>Every auxiliary source is best-effort. An unreachable audit database, a missing
/// table or a blank query leaves that collection empty and records the failure in the
/// provenance fields — the report still renders, with the empty section printing its
/// title, headers and a "no data" line.</para>
/// </summary>
public sealed class BatchReportReader : IBatchReportReader
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly DatabaseOptions _db;
    private readonly IAuditTrailReader _auditReader;
    private readonly IAlarmReader _alarmReader;
    private readonly ReportingOptions _reporting;

    public BatchReportReader(
        IServiceScopeFactory scopeFactory,
        DatabaseOptions db,
        IAuditTrailReader auditReader,
        IAlarmReader alarmReader,
        ReportingOptions reporting)
    {
        _scopeFactory = scopeFactory;
        _db = db;
        _auditReader = auditReader;
        _alarmReader = alarmReader;
        _reporting = reporting;
    }

    internal static string RecipeTypeName(BatchReportType t) => t switch
    {
        BatchReportType.Production => "Production",
        BatchReportType.Cip => "CIP",
        BatchReportType.Sip => "SIP",
        BatchReportType.Drain => "Drain",
        _ => "Unknown",
    };
    public async Task<bool> MarkBatchCheckedAsync(
        long batchId,
        string username,
        DateTime checkedDate,
        CancellationToken ct)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();

        var conn = scope.ServiceProvider
            .GetRequiredService<CcsDbContext>()
            .Database
            .GetDbConnection();

        const string sql = @"
UPDATE dbo.Batch_Summary
SET
    Checked_By = @Username,
    Checked_By_Date = @CheckedDate
WHERE Id = @BatchId
  AND (
        Checked_By IS NULL
        OR LTRIM(RTRIM(Checked_By)) = ''
        OR UPPER(LTRIM(RTRIM(Checked_By))) = 'PENDING'
      );";

        var affected = await conn.ExecuteAsync(
            new CommandDefinition(
                sql,
                new
                {
                    BatchId = batchId,
                    Username = username,
                    CheckedDate = checkedDate
                },
                cancellationToken: ct));

        return affected == 1;
    }
    public async Task<bool> MarkBatchApprovedAsync(
    long batchId,
    string username,
    DateTime approvedDate,
    CancellationToken ct)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();

        var conn = scope.ServiceProvider
            .GetRequiredService<CcsDbContext>()
            .Database
            .GetDbConnection();

        const string sql = @"
UPDATE dbo.Batch_Summary
SET
    Approved_By = @Username,
    Approved_By_Date = @ApprovedDate
WHERE Id = @BatchId
  AND Checked_By IS NOT NULL
  AND LTRIM(RTRIM(Checked_By)) <> ''
  AND UPPER(LTRIM(RTRIM(Checked_By))) <> 'PENDING'
  AND (
        Approved_By IS NULL
        OR LTRIM(RTRIM(Approved_By)) = ''
        OR UPPER(LTRIM(RTRIM(Approved_By))) = 'PENDING'
      );";

        var affected = await conn.ExecuteAsync(
            new CommandDefinition(
                sql,
                new
                {
                    BatchId = batchId,
                    Username = username,
                    ApprovedDate = approvedDate
                },
                cancellationToken: ct));

        return affected == 1;
    }
    private static string ExternalTableBase(BatchReportType t) => t switch
    {
        BatchReportType.Production => "DataLog",
        BatchReportType.Cip => "DataLog",
        BatchReportType.Sip => "DataLog",
        BatchReportType.Drain => "DataLog",
        _ => "DataLog",
    };

    private string Quote(string table) => _db.Provider.Trim().ToLowerInvariant() switch
    {
        "sqlserver" or "mssql" => $"[dbo].[{table}]",
        "postgresql" or "postgres" or "npgsql" => $"\"{table}\"",
        "mysql" or "mariadb" => $"`{table}`",
        _ => table,
    };

    // ---------------------------------------------------------------- list
    public async Task<IReadOnlyList<BatchListItem>> ListBatchesAsync(
        BatchReportType? recipeType, DateTime? fromLocal, DateTime? toLocal,
        string? search, int take, CancellationToken ct)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var conn = scope.ServiceProvider.GetRequiredService<CcsDbContext>().Database.GetDbConnection();

        // CCS single-mode: batches live in Batch_Summary (WinCC UA shape). RecipeType is cosmetic.
        var where = new List<string>();
        var p = new DynamicParameters();

        p.Add(
            "search",
            string.IsNullOrWhiteSpace(search)
                ? null
                : $"%{search.Trim()}%");
        if (!string.IsNullOrWhiteSpace(search)) { where.Add("Batch_Number LIKE @search"); p.Add("search", $"%{search.Trim()}%"); }

        var sql = _db.BatchListQuery;

        var rows = await conn.QueryAsync(new CommandDefinition(sql, p, cancellationToken: ct));

        var list = (await conn.QueryAsync<BatchListItem>(
            new CommandDefinition(sql, p, cancellationToken: ct)))
            .ToList();
        return list;
    }

    public async Task<IReadOnlyList<string>> ListRecipeTypesAsync(CancellationToken ct)
    {
        // CCS is single-mode; the combo just needs one entry so the filter is a no-op.
        await Task.CompletedTask;
        return new List<string> { "Prod" };
    }

    // ---------------------------------------------------------------- load one
    public async Task<BatchReportModel?> LoadAsync(
        BatchReportType recipeType, string batchId, string? lotNo, CancellationToken ct)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var conn = scope.ServiceProvider.GetRequiredService<CcsDbContext>().Database.GetDbConnection();
        var recipe = RecipeTypeName(recipeType);

        var model = new BatchReportModel { BatchId = batchId, RecipeType = recipe };

        var headerFound = await LoadHeaderAsync(conn, model, recipe, batchId, lotNo, ct);
        await LoadEquipmentAndTemplateAsync(conn, model, ct);
        await LoadRecipeParametersAsync(conn, model, batchId, lotNo, ct);
        // await LoadSummariesAsync(conn, model, batchId, lotNo, chargeNo, ct);
        await LoadDataLogAsync(conn, model, batchId, lotNo, ct);


        //await TryLoadExternalAsync(conn, recipeType, batchId, lotNo, model, ct);

        //// If no source produced anything, the batch genuinely doesn't exist.
        //if (!headerFound && !model.HasExternalRow && model.Summaries.Count == 0)
        //    return null;

        // One window, established once, handed to both auxiliary readers.
        var (from, to) = ResolveWindow(model);
        await LoadAlarmsAsync(model, from, to, lotNo, ct);
        await LoadAuditAsync(model, from, to, ct);
        await LoadTrendsAsync(model, from, to, lotNo, ct);

        model.DataSet = BatchReportDataSetBuilder.Build(model, _reporting);
        return model;
    }

    /// <summary>
    /// The batch's own [start, end] in LOCAL wall-clock time. A batch that is still
    /// running (no end time) is windowed to "now" so a mid-batch preview still shows the
    /// alarms and audit entries recorded so far.
    /// </summary>
    private static (DateTime From, DateTime To) ResolveWindow(BatchReportModel model)
    {
        var from = model.StartTime ?? DateTime.Now.Date;
        var to = model.EndTime ?? DateTime.Now;
        if (to < from) to = from;
        return (from, to);
    }

    // ---------------------------------------------------------------- header
    /// <summary>
    /// Reads the CCS <c>Batch_Summary</c> header (WinCC UA shape) with <c>SELECT *</c> so optional
    /// sign-off date columns are picked up when present. Dates are WinCC strings, parsed via the
    /// projection helpers.
    /// </summary>
    private  async Task<bool> LoadHeaderAsync(
        IDbConnection conn, BatchReportModel model, string recipe,
        string batchId, string? lotNo, CancellationToken ct)
    {
        var sql = _db.BatchHeaderQuery;

        var row = await conn.QueryFirstOrDefaultAsync(new CommandDefinition(
            sql, new { batchId,lotNo }, cancellationToken: ct));
        if (row is null) return false;

        var h = (IDictionary<string, object?>)row;
        model.RecipeName = ExternalBatchProjection.ToStringVal(Get(h, "Recipe_Name"));
        model.ProductName = ExternalBatchProjection.ToStringVal(Get(h, "Product_Name"));
        model.StartTime = ExternalBatchProjection.ToDateTime(Get(h, "Batch_Start"));
        model.EndTime = ExternalBatchProjection.ToDateTime(Get(h, "Batch_End"));
        model.StartUser = ExternalBatchProjection.ToStringVal(Get(h, "B_Start_Sec_Name"));
        model.EndUser = ExternalBatchProjection.ToStringVal(Get(h, "B_End_Sec_Name"));
        model.TotalTime = ExternalBatchProjection.ToStringVal(Get(h, "Batch_Total_Time"));
        model.CheckedBy = ExternalBatchProjection.ToStringVal(Get(h, "Checked_By"));
        model.CheckedOn = ExternalBatchProjection.ToDateTime(Get(h, "Checked_By_Date", "CheckedDateUtc"));
        model.ApprovedBy = ExternalBatchProjection.ToStringVal(Get(h, "Approved_By"));
        model.ApprovedOn = ExternalBatchProjection.ToDateTime(Get(h, "Approved_By_Date", "ApprovedDateUtc"));
        model.LotNo = ExternalBatchProjection.ToStringVal(Get(h, "LotNo"));
        model.BatchSize = ExternalBatchProjection.ToStringVal(Get(h, "Batch_Size"));
        model.Machine = ExternalBatchProjection.ToStringVal(Get(h, "Machine"));
        return true;
    }

    // ---------------------------------------------------------------- process data (CCS DataLog)
    /// <summary>
    /// Per-drive Min/Max/Avg computed from the CCS <c>DataLog</c> rows for the batch (there is no
    /// pre-aggregated BatchSummary in the CCS model). One <see cref="SummaryRow"/> per process column.
    /// </summary>
    private  async Task LoadSummariesAsync(
        IDbConnection conn, BatchReportModel model,
        string batchId, string? lotNo, CancellationToken ct)
    {
        var cols = new (string Col, string Device, string Units)[]
        {
            ("HFS_CURRENT","HFS Current","A"), ("HFS_SPEED","HFS Speed","RPM"),
            ("VFS_CURRENT","VFS Current","A"), ("VFS_SPEED","VFS Speed","RPM"),
            ("ROLLS_CURRENT","Rolls Current","A"), ("ROLLS_SPEED","Rolls Speed","RPM"),
            ("MILL_CURENT","Mills Current","A"), ("MILL_SPEED","Mills Speed","RPM"),
            ("IFS_CURRENT","IFS Current","A"), ("IFS_SPEED","IFS Speed","RPM"),
            ("ROLLS_PRESSURE","Rolls Pressure","Bar"), ("ROLLS_FORCE","Rolls Force","kN/cm"),
            ("ROLLS_GAP","Rolls Gap","mm"),
        };
        var sql = string.Join(" UNION ALL ", cols.Select(c =>
            $"SELECT '{c.Device}' AS Device, '{c.Units}' AS Units, " +
            $"MIN([{c.Col}]) AS Minimum, MAX([{c.Col}]) AS Maximum, AVG([{c.Col}]) AS Average " +
            "FROM DataLog WHERE Batch_ID = @batchId and LotNo=@lotNo"));

        var rows = await conn.QueryAsync(new CommandDefinition(
            sql, new { batchId }, cancellationToken: ct));

        foreach (var row in rows)
        {
            var d = (IDictionary<string, object?>)row;

            model.DataLogs.Add(new DataLogRow
            {
                TimeStamp = ExternalBatchProjection.ToDateTime(Get(d, "SampleTimeUtc")),
                DateText = ExternalBatchProjection.ToStringVal(Get(d, "Date_DT")),
                TimeText = ExternalBatchProjection.ToStringVal(Get(d, "Time_TM")),
                HfsAmp = ExternalBatchProjection.ToDouble(Get(d, "HFS_CURRENT")),
                VfsAmp = ExternalBatchProjection.ToDouble(Get(d, "VFS_CURRENT")),
                IfsAmp = ExternalBatchProjection.ToDouble(Get(d, "IFS_CURRENT")),
                SbAmp = ExternalBatchProjection.ToDouble(Get(d, "SB_CURRENT")),
                RollsAmp = ExternalBatchProjection.ToDouble(Get(d, "ROLLS_CURRENT")),
                MillAmp = ExternalBatchProjection.ToDouble(Get(d, "MILL_CURRENT")),
                HfsRpm = ExternalBatchProjection.ToDouble(Get(d, "HFS_SPEED")),
                VfsRpm = ExternalBatchProjection.ToDouble(Get(d, "VFS_SPEED")),
                IfsRpm = ExternalBatchProjection.ToDouble(Get(d, "IFS_SPEED")),
                SbRpm = ExternalBatchProjection.ToDouble(Get(d, "SB_SPEED")),
                RollsRpm = ExternalBatchProjection.ToDouble(Get(d, "ROLLS_SPEED")),
                MillRpm = ExternalBatchProjection.ToDouble(Get(d, "MILL_SPEED")),
                RollsPressure = ExternalBatchProjection.ToDouble(Get(d, "ROLLS_PRESSURE")),
                RollsForce = ExternalBatchProjection.ToDouble(Get(d, "ROLLS_FORCE")),
                RollsGap = ExternalBatchProjection.ToDouble(Get(d, "ROLLS_GAP")),
                LotNo = ExternalBatchProjection.ToStringVal(Get(d, "LotNo")),
                BatchName = ExternalBatchProjection.ToStringVal(Get(d, "BatchName")),
                Machine = ExternalBatchProjection.ToStringVal(Get(d, "Machine")),
                BatchId = ExternalBatchProjection.ToStringVal(Get(d, "Batch_ID"))
            });
        }
        await LoadRecipeParametersAsync(conn, model, batchId,lotNo, ct);
    }

    /// <summary>
    /// The raw, per-sample <c>DataLog</c> rows for the batch — docs/10 §3 ("Batch DataLog")
    /// and the source for the five fixed trend chart pages. Unlike <see cref="LoadSummariesAsync"/>
    /// (Min/Max/Avg), this keeps every 900 s sample so the report can print the row-by-row
    /// table and draw the Load/Speed/Roll Gap/Roll Force charts from the same data.
    /// </summary>
    private  async Task LoadDataLogAsync(
        IDbConnection conn, BatchReportModel model, string batchId,string lotNo, CancellationToken ct)
    {
        var sql = _db.DataLogQuery;

        IEnumerable<dynamic> rows;
        try
        {
            rows = await conn.QueryAsync(new CommandDefinition(sql, new { batchId, lotNo }, cancellationToken: ct));
        }
        catch
        {
            // No DataLog rows for this deployment/provider — Section 3 and the five trend
            // pages simply print empty, the same "no data" behaviour as every other section.
            return;
        }

        foreach (var row in rows)
        {
            var d = (IDictionary<string, object?>)row;
            var dt = ExternalBatchProjection.ToDateTime(Get(d, "SampleTimeUtc"));
            var dateTxt = ExternalBatchProjection.ToStringVal(Get(d, "Date_DT", "Date"));
            var timeTxt = ExternalBatchProjection.ToStringVal(Get(d, "Time_TM", "Time"));

            if (!dt.HasValue && !string.IsNullOrWhiteSpace(dateTxt) && !string.IsNullOrWhiteSpace(timeTxt))
            {
                var combined = $"{dateTxt.Trim()} {timeTxt.Trim()}";
                if (DateTime.TryParse(combined, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var parsed) ||
                    DateTime.TryParse(combined, System.Globalization.CultureInfo.CurrentCulture, System.Globalization.DateTimeStyles.None, out parsed))
                {
                    dt = parsed;
                }
            }

            var item = new DataLogRow
            {
                TimeStamp = dt,
                DateText = dateTxt,
                TimeText = timeTxt,
                HfsAmp = ExternalBatchProjection.ToDouble(Get(d, "HFS_CURRENT")),
                VfsAmp = ExternalBatchProjection.ToDouble(Get(d, "VFS_CURRENT")),
                IfsAmp = ExternalBatchProjection.ToDouble(Get(d, "IFS_CURRENT")),
                SbAmp = ExternalBatchProjection.ToDouble(Get(d, "SB_CURRENT")),
                RollsAmp = ExternalBatchProjection.ToDouble(Get(d, "ROLLS_CURRENT")),
                MillAmp = ExternalBatchProjection.ToDouble(Get(d, "MILL_CURRENT")),
                HfsRpm = ExternalBatchProjection.ToDouble(Get(d, "HFS_SPEED")),
                VfsRpm = ExternalBatchProjection.ToDouble(Get(d, "VFS_SPEED")),
                IfsRpm = ExternalBatchProjection.ToDouble(Get(d, "IFS_SPEED")),
                SbRpm = ExternalBatchProjection.ToDouble(Get(d, "SB_SPEED")),
                RollsRpm = ExternalBatchProjection.ToDouble(Get(d, "ROLLS_SPEED")),
                MillRpm = ExternalBatchProjection.ToDouble(Get(d, "MILL_SPEED")),
                RollsPressure = ExternalBatchProjection.ToDouble(Get(d, "ROLLS_PRESSURE")),
                RollsForce = ExternalBatchProjection.ToDouble(Get(d, "ROLLS_FORCE")),
                RollsGap = ExternalBatchProjection.ToDouble(Get(d, "ROLLS_GAP")),
                LotNo = ExternalBatchProjection.ToStringVal(Get(d, "LotNo")),
                BatchName = ExternalBatchProjection.ToStringVal(Get(d, "BatchName")),
                Machine = ExternalBatchProjection.ToStringVal(Get(d, "Machine")),
                BatchId = ExternalBatchProjection.ToStringVal(Get(d, "Batch_ID"))
            };
            foreach (var kvp in d)
            {
                item.Values[kvp.Key] = kvp.Value;
            }
            model.DataLogs.Add(item);
        }
        //MessageBox.Show($"DataLogs = {model.DataLogs.Count}");
    }

    /// <summary>
    /// The Recipe Parameters (Start / End) table, from <c>EquipmentSettings</c> joined to
    /// <c>Parameters</c> for names / units / order.
    /// </summary>
    private  async Task LoadRecipeParametersAsync(
        IDbConnection conn, BatchReportModel model, string batchId,string lotNo, CancellationToken ct)
    {
        var sql = _db.RecipeParametersQuery;

        var rows = await conn.QueryAsync(
            new CommandDefinition(
                sql,
                new
                {
                    batchId,
                    lotNo,
                    machine = model.Machine ?? "CCS720",
                    MaxRecipeParameterId = _db.MaxRecipeParameterId
                },
                cancellationToken: ct));
        foreach (var r in rows)
        {
            var d = (IDictionary<string, object?>)r;
            model.RecipeParameters.Add(new RecipeParameterRow
            {
                Name = ExternalBatchProjection.ToStringVal(Get(d, "Name")) ?? string.Empty,
                Units = ExternalBatchProjection.ToStringVal(Get(d, "Units")),
                StartValue = ExternalBatchProjection.ToStringVal(Get(d, "StartValue")),
                EndValue = ExternalBatchProjection.ToStringVal(Get(d, "EndValue")),
            });
        }
    }

    // ---------------------------------------------------------------- alarms (CCS DB, local)
    private async Task LoadAlarmsAsync(
        BatchReportModel model, DateTime from, DateTime to,
        string? lotNo, CancellationToken ct)
    {
        model.AlarmOffsetMinutes = _alarmReader.AlarmOffsetMinutes;
        model.AlarmWindowText = WindowText(from, to);

        if (!_alarmReader.HasAlarmQuery)
        {
            model.AlarmSource = "No alarm query configured (Ccs:Database:AlarmsQuery)";
            return;
        }

        try
        {
            var rows = await _alarmReader.QueryAlarmsAsync(from, to, model.BatchId, lotNo, ct);
            model.Alarms.AddRange(rows);
            model.AlarmSource = _alarmReader.AlarmSourceDescription;
            model.ReasonsForChange.AddRange(await _alarmReader.QueryReasonsAsync(model.StartTime!.Value,model.EndTime!.Value,ct));
        }
        catch (Exception ex)
        {
            model.AlarmSource = $"Alarm query failed: {Short(ex)}";
        }
    }

    // ---------------------------------------------------------------- audit (audit DB, -330)
    private async Task LoadAuditAsync(
        BatchReportModel model, DateTime from, DateTime to, CancellationToken ct)
    {
        model.AuditOffsetMinutes = _auditReader.UtcOffsetMinutes;
        model.AuditWindowText = WindowText(from, to);

        if (!_auditReader.IsConfigured)
        {
            model.AuditSource = "Audit database not configured (Ccs:AuditDatabase)";
            return;
        }

        try
        {
            var rows = await _auditReader.QueryAuditAsync(from, to, ct);
            model.AuditTrail.AddRange(rows);
            model.AuditSource = _auditReader.SourceDescription;
        }
        catch (Exception ex)
        {
            model.AuditSource = $"Audit query failed: {Short(ex)}";
        }
    }

    // ---------------------------------------------------------------- trends (CCS DB)
    private async Task LoadTrendsAsync(
        BatchReportModel model, DateTime from, DateTime to,
        string? lotNo, CancellationToken ct)
    {
        if (!_alarmReader.HasTrendQuery) return;

        try
        {
            var rows = await _alarmReader.QueryTrendsAsync(from, to, model.BatchId, lotNo, ct);
            model.Trends.AddRange(rows);
        }
        catch
        {
            // No trend archive on this deployment — the trend pages simply do not print.
        }
    }

    private static string WindowText(DateTime from, DateTime to) =>
        $"{from:dd-MM-yyyy HH:mm:ss} \u2013 {to:dd-MM-yyyy HH:mm:ss}";

    private static string Short(Exception ex) =>
        ex.Message.Length <= 160 ? ex.Message : ex.Message[..160] + "\u2026";

    // ---------------------------------------------------------------- external row
    private static object? Get(IDictionary<string, object?> row, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (row.TryGetValue(key, out var v)) return v;
            // Case-insensitive fallback (PostgreSQL folds unquoted identifiers to lower-case).
            foreach (var kv in row)
                if (string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase))
                    return kv.Value;
        }
        return null;
    }

    private async Task LoadEquipmentAndTemplateAsync(
        IDbConnection conn, BatchReportModel model, CancellationToken ct)
    {
        try
        {
            var machine = model.Machine;
            // 1. Try to load EquipmentProfile
            var epRow = await conn.QueryFirstOrDefaultAsync(new CommandDefinition(
                "SELECT TOP 1 * FROM dbo.EquipmentProfile WHERE EquipmentCode = @machine OR Name LIKE @search",
                new { machine = machine ?? "", search = $"%{machine}%" }, cancellationToken: ct));

            if (epRow != null)
            {
                var d = (IDictionary<string, object?>)epRow;
                model.EquipmentProfile = new EquipmentProfile
                {
                    Id = Convert.ToInt64(d["Id"]),
                    EquipmentCode = d["EquipmentCode"]?.ToString() ?? "",
                    Name = d["Name"]?.ToString() ?? "",
                    Category = d["Category"]?.ToString() ?? "RollerCompactor",
                    Model = d.TryGetValue("Model", out var m) ? m?.ToString() : null,
                    SerialNumber = d.TryGetValue("SerialNumber", out var sn) ? sn?.ToString() : null,
                    AssetId = d.TryGetValue("AssetId", out var a) ? a?.ToString() : null,
                    DefaultTemplateKey = d.TryGetValue("DefaultTemplateKey", out var tk) ? tk?.ToString() : null,
                    ProcessLogTableName = d.TryGetValue("ProcessLogTableName", out var pt) && pt != null ? pt.ToString()! : "DataLog",
                    BatchSummaryTableName = d.TryGetValue("BatchSummaryTableName", out var bt) && bt != null ? bt.ToString()! : "Batch_Summary",
                    SiteConfigurationId = d.TryGetValue("SiteConfigurationId", out var sid) && sid != null ? Convert.ToInt64(sid) : null
                };

                if (model.EquipmentProfile.SiteConfigurationId.HasValue)
                {
                    var siteRow = await conn.QueryFirstOrDefaultAsync(new CommandDefinition(
                        "SELECT TOP 1 * FROM dbo.SiteConfiguration WHERE Id = @id",
                        new { id = model.EquipmentProfile.SiteConfigurationId.Value }, cancellationToken: ct));

                    if (siteRow != null)
                    {
                        var sd = (IDictionary<string, object?>)siteRow;
                        model.SiteConfiguration = new SiteConfiguration
                        {
                            Id = Convert.ToInt64(sd["Id"]),
                            SiteCode = sd["SiteCode"]?.ToString() ?? "",
                            CompanyName = sd["CompanyName"]?.ToString() ?? "",
                            SiteName = sd["SiteName"]?.ToString() ?? "",
                            FacilityCode = sd.TryGetValue("FacilityCode", out var fc) ? fc?.ToString() : null,
                            TimeZoneId = sd.TryGetValue("TimeZoneId", out var tz) && tz != null ? tz.ToString()! : "Asia/Kolkata",
                            DateFormat = sd.TryGetValue("DateFormat", out var df) && df != null ? df.ToString()! : "dd-MMM-yyyy",
                            TimeFormat = sd.TryGetValue("TimeFormat", out var tf) && tf != null ? tf.ToString()! : "HH:mm:ss",
                            FooterText = sd.TryGetValue("FooterText", out var ft) ? ft?.ToString() : null
                        };
                    }
                }
            }

            // Fallback Site if none found
            if (model.SiteConfiguration == null)
            {
                var siteRow = await conn.QueryFirstOrDefaultAsync(new CommandDefinition(
                    "SELECT TOP 1 * FROM dbo.SiteConfiguration WHERE IsActive = 1", cancellationToken: ct));
                if (siteRow != null)
                {
                    var sd = (IDictionary<string, object?>)siteRow;
                    model.SiteConfiguration = new SiteConfiguration
                    {
                        Id = Convert.ToInt64(sd["Id"]),
                        SiteCode = sd["SiteCode"]?.ToString() ?? "",
                        CompanyName = sd["CompanyName"]?.ToString() ?? "",
                        SiteName = sd["SiteName"]?.ToString() ?? "",
                        FacilityCode = sd.TryGetValue("FacilityCode", out var fc) ? fc?.ToString() : null,
                        TimeZoneId = sd.TryGetValue("TimeZoneId", out var tz) && tz != null ? tz.ToString()! : "Asia/Kolkata",
                        DateFormat = sd.TryGetValue("DateFormat", out var df) && df != null ? df.ToString()! : "dd-MMM-yyyy",
                        TimeFormat = sd.TryGetValue("TimeFormat", out var tf) && tf != null ? tf.ToString()! : "HH:mm:ss",
                        FooterText = sd.TryGetValue("FooterText", out var ft) ? ft?.ToString() : null
                    };
                }
            }

            // 2. Load ReportTemplate (by DefaultTemplateKey, or matching recipeType, or CCS-STANDARD)
            var templateKey = model.EquipmentProfile?.DefaultTemplateKey ?? "CCS-STANDARD";
            var tplRow = await conn.QueryFirstOrDefaultAsync(new CommandDefinition(
                "SELECT TOP 1 * FROM dbo.ReportTemplate WHERE (TemplateKey = @key OR RecipeType = @recipe) AND IsActive = 1 ORDER BY Revision DESC",
                new { key = templateKey, recipe = model.RecipeType }, cancellationToken: ct));

            if (tplRow != null)
            {
                var td = (IDictionary<string, object?>)tplRow;
                var tplId = Convert.ToInt64(td["Id"]);
                model.Template = new ReportTemplate
                {
                    Id = tplId,
                    TemplateKey = td["TemplateKey"]?.ToString() ?? "",
                    Name = td["Name"]?.ToString() ?? "",
                    Description = td.TryGetValue("Description", out var desc) ? desc?.ToString() : null,
                    RecipeType = td["RecipeType"]?.ToString() ?? "",
                    Status = td.TryGetValue("Status", out var st) && st != null ? st.ToString()! : "Approved",
                    Revision = td.TryGetValue("Revision", out var rev) && rev != null ? Convert.ToInt32(rev) : 1,
                    PageSize = td.TryGetValue("PageSize", out var ps) && ps != null ? ps.ToString()! : "A4",
                    Orientation = td.TryGetValue("Orientation", out var ornt) && ornt != null ? ornt.ToString()! : "Portrait",
                    RequireSignOff = !td.TryGetValue("RequireSignOff", out var rso) || rso == null || Convert.ToBoolean(rso),
                    ShowEmptySections = !td.TryGetValue("ShowEmptySections", out var ses) || ses == null || Convert.ToBoolean(ses)
                };

                // Load sections
                var secRows = await conn.QueryAsync(new CommandDefinition(
                    "SELECT * FROM dbo.ReportTemplateSection WHERE ReportTemplateId = @tplId ORDER BY SortOrder",
                    new { tplId }, cancellationToken: ct));
                foreach (var s in secRows)
                {
                    var sd = (IDictionary<string, object?>)s;
                    var sec = new ReportTemplateSection
                    {
                        Id = Convert.ToInt64(sd["Id"]),
                        ReportTemplateId = tplId,
                        SectionKey = sd["SectionKey"]?.ToString() ?? "",
                        Title = sd["Title"]?.ToString() ?? "",
                        SectionType = sd.TryGetValue("SectionType", out var stype) && stype != null ? stype.ToString()! : "ProcessDataLog",
                        SortOrder = Convert.ToInt32(sd["SortOrder"]),
                        PageBreakBefore = Convert.ToBoolean(sd["PageBreakBefore"]),
                        ShowIfEmpty = Convert.ToBoolean(sd["ShowIfEmpty"]),
                        Description = sd.TryGetValue("Description", out var sdesc) ? sdesc?.ToString() : null
                    };
                    model.Template.Sections.Add(sec);
                }

                // Load fields
                var fldRows = await conn.QueryAsync(new CommandDefinition(
                    "SELECT * FROM dbo.ReportTemplateField WHERE ReportTemplateId = @tplId ORDER BY SortOrder",
                    new { tplId }, cancellationToken: ct));
                foreach (var f in fldRows)
                {
                    var fd = (IDictionary<string, object?>)f;
                    var fld = new ReportTemplateField
                    {
                        Id = Convert.ToInt64(fd["Id"]),
                        ReportTemplateId = tplId,
                        ReportTemplateSectionId = fd.TryGetValue("ReportTemplateSectionId", out var rtsId) && rtsId != null ? Convert.ToInt64(rtsId) : null,
                        TableSource = fd.TryGetValue("TableSource", out var ts) && ts != null ? ts.ToString()! : "ProcessDataLog",
                        SourceField = fd["SourceField"]?.ToString() ?? "",
                        Label = fd["Label"]?.ToString() ?? "",
                        Section = fd.TryGetValue("Section", out var secN) && secN != null ? secN.ToString()! : "",
                        SortOrder = Convert.ToInt32(fd["SortOrder"]),
                        DataType = fd.TryGetValue("DataType", out var dt) && dt != null ? dt.ToString()! : "Text",
                        FormatString = fd.TryGetValue("FormatString", out var fs) ? fs?.ToString() : null,
                        Units = fd.TryGetValue("Units", out var un) ? un?.ToString() : null,
                        Visible = Convert.ToBoolean(fd["Visible"]),
                        Column = Convert.ToInt32(fd["Column"]),
                        WidthPercentage = fd.TryGetValue("WidthPercentage", out var wp) && wp != null ? Convert.ToSingle(wp) : 100f,
                        Alignment = fd.TryGetValue("Alignment", out var al) && al != null ? al.ToString()! : "Left",
                        AggregationType = fd.TryGetValue("AggregationType", out var at) && at != null ? at.ToString()! : "None"
                    };
                    model.Template.Fields.Add(fld);
                    var matchingSec = model.Template.Sections.FirstOrDefault(sec => sec.Id == fld.ReportTemplateSectionId);
                    if (matchingSec != null) matchingSec.Fields.Add(fld);
                }

                // Load charts and series
                var chartRows = await conn.QueryAsync(new CommandDefinition(
                    "SELECT * FROM dbo.ReportTemplateChart WHERE ReportTemplateId = @tplId ORDER BY SortOrder",
                    new { tplId }, cancellationToken: ct));
                foreach (var c in chartRows)
                {
                    var cd = (IDictionary<string, object?>)c;
                    var chart = new ReportTemplateChart
                    {
                        Id = Convert.ToInt64(cd["Id"]),
                        ReportTemplateId = tplId,
                        ReportTemplateSectionId = cd.TryGetValue("ReportTemplateSectionId", out var rtsId) && rtsId != null ? Convert.ToInt64(rtsId) : null,
                        Title = cd["Title"]?.ToString() ?? "",
                        Height = cd.TryGetValue("Height", out var ch) && ch != null ? Convert.ToSingle(ch) : 600f,
                        SortOrder = Convert.ToInt32(cd["SortOrder"]),
                        PrimaryAxisTitle = cd.TryGetValue("PrimaryAxisTitle", out var pat) ? pat?.ToString() : null,
                        SecondaryAxisTitle = cd.TryGetValue("SecondaryAxisTitle", out var sat) ? sat?.ToString() : null,
                        PrimaryAxisMin = cd.TryGetValue("PrimaryAxisMin", out var pmin) && pmin != null ? Convert.ToDouble(pmin) : null,
                        PrimaryAxisMax = cd.TryGetValue("PrimaryAxisMax", out var pmax) && pmax != null ? Convert.ToDouble(pmax) : null,
                        PageBreakBefore = Convert.ToBoolean(cd["PageBreakBefore"])
                    };

                    var seriesRows = await conn.QueryAsync(new CommandDefinition(
                        "SELECT * FROM dbo.ReportTemplateChartSeries WHERE ReportTemplateChartId = @chartId ORDER BY SortOrder",
                        new { chartId = chart.Id }, cancellationToken: ct));
                    foreach (var sr in seriesRows)
                    {
                        var srd = (IDictionary<string, object?>)sr;
                        chart.Series.Add(new ReportTemplateChartSeries
                        {
                            Id = Convert.ToInt64(srd["Id"]),
                            ReportTemplateChartId = chart.Id,
                            SourceTag = srd["SourceTag"]?.ToString() ?? "",
                            Title = srd["Title"]?.ToString() ?? "",
                            SeriesType = srd.TryGetValue("SeriesType", out var styp) && styp != null ? styp.ToString()! : "Line",
                            ColorHex = srd.TryGetValue("ColorHex", out var chx) && chx != null ? chx.ToString()! : "#1976D2",
                            LineWidth = Convert.ToInt32(srd["LineWidth"]),
                            UseSecondaryAxis = Convert.ToBoolean(srd["UseSecondaryAxis"]),
                            SortOrder = Convert.ToInt32(srd["SortOrder"])
                        });
                    }
                    model.Template.Charts.Add(chart);
                    var matchingSec = model.Template.Sections.FirstOrDefault(sec => sec.Id == chart.ReportTemplateSectionId);
                    if (matchingSec != null) matchingSec.Charts.Add(chart);
                }

                // Load signature workflows
                var sigRows = await conn.QueryAsync(new CommandDefinition(
                    "SELECT * FROM dbo.ReportSignatureWorkflow WHERE ReportTemplateId = @tplId ORDER BY StepNumber",
                    new { tplId }, cancellationToken: ct));
                foreach (var s in sigRows)
                {
                    var sd = (IDictionary<string, object?>)s;
                    var wf = new ReportSignatureWorkflow
                    {
                        Id = Convert.ToInt64(sd["Id"]),
                        ReportTemplateId = tplId,
                        StepNumber = Convert.ToInt32(sd["StepNumber"]),
                        RoleName = sd["RoleName"]?.ToString() ?? "",
                        Caption = sd["Caption"]?.ToString() ?? "",
                        DefaultMeaning = sd.TryGetValue("DefaultMeaning", out var dm) && dm != null ? dm.ToString()! : "",
                        IsMandatory = Convert.ToBoolean(sd["IsMandatory"]),
                        TargetUserColumn = sd.TryGetValue("TargetUserColumn", out var tuc) && tuc != null ? tuc.ToString()! : "Checked_By",
                        TargetDateColumn = sd.TryGetValue("TargetDateColumn", out var tdc) && tdc != null ? tdc.ToString()! : "Checked_By_Date"
                    };
                    model.Template.SignatureWorkflows.Add(wf);
                }
            }

            // 3. Resolve SignOffs
            if (model.Template != null && model.Template.SignatureWorkflows.Count > 0)
            {
                foreach (var wf in model.Template.SignatureWorkflows)
                {
                    string? userVal = wf.StepNumber switch
                    {
                        1 => model.StartUser,
                        2 => model.CheckedBy,
                        3 => model.ApprovedBy,
                        _ => null
                    };
                    DateTime? dateVal = wf.StepNumber switch
                    {
                        1 => model.StartTime,
                        2 => model.CheckedOn,
                        3 => model.ApprovedOn,
                        _ => null
                    };
                    model.SignOffs.Add(new BatchSignOffRecord
                    {
                        StepNumber = wf.StepNumber,
                        RoleName = wf.RoleName,
                        Caption = wf.Caption,
                        Meaning = wf.DefaultMeaning,
                        SignedBy = userVal,
                        SignedOn = dateVal
                    });
                }
            }
            else
            {
                // Default 3-tier signoff for standard pharma compliance
                model.SignOffs.Add(new BatchSignOffRecord
                {
                    StepNumber = 1,
                    RoleName = "Operator",
                    Caption = "Prepared & Executed By:",
                    Meaning = "Batch Execution Complete",
                    SignedBy = model.StartUser,
                    SignedOn = model.StartTime
                });
                model.SignOffs.Add(new BatchSignOffRecord
                {
                    StepNumber = 2,
                    RoleName = "Supervisor",
                    Caption = "Reviewed & Verified By:",
                    Meaning = "Review & Verification",
                    SignedBy = model.CheckedBy,
                    SignedOn = model.CheckedOn
                });
                model.SignOffs.Add(new BatchSignOffRecord
                {
                    StepNumber = 3,
                    RoleName = "QAManager",
                    Caption = "Disposition Approved & Released By:",
                    Meaning = "Approval for Release",
                    SignedBy = model.ApprovedBy,
                    SignedOn = model.ApprovedOn
                });
            }
        }
        catch
        {
            // Best effort; never let dynamic template lookup crash batch loading
        }
    }
}