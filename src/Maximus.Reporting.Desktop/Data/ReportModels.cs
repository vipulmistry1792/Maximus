namespace Maximus.Reporting.Desktop.Data;

/// <summary>
/// A row in the batch browser grid. Sourced from BatchHistory (the service table
/// that is always populated) so the operator can pick a batch even before the rich
/// external Batch_Data_* row exists.
/// </summary>
public sealed class BatchListItem
{
    public int Id { get; set; }

    public string? Batch_Number { get; set; }
    public string? Batch_ID { get; set; }
    public string? Recipe_Name { get; set; }
    public string? Product_Name { get; set; }

    public string? StartUser { get; set; }
    public string? Enduser { get; set; }

    public DateTime? Batch_Start { get; set; }
    public DateTime? Batch_End { get; set; }

    public string? Checked_By { get; set; }
    public string? Approved_By { get; set; }
    public string? Checked_By_Date { get; set; }

    public string? Approved_By_Date { get; set; }
    public string? LotNo { get; set; }
    public string? Machine { get; set; }
}
public class TrendSeriesOption
{
    public string Tag { get; set; } = "";

    public string Title { get; set; } = "";

    public string Color { get; set; } = "#1976D2";
}
/// <summary>
/// One process parameter, projected out of the flat external Batch_Data_* columns
/// (e.g. "Outlet_Temp" with its _SP/_LL/_L/_H/_HH limits and _Min/_Max/_Avg values).
/// This is what turns 60/125/175 unstructured columns into a clean report table.
/// </summary>
public sealed class ParameterRow
{
    public string Phase { get; set; } = string.Empty;   // "", "Path1", "Warmup", ...
    public string Name { get; set; } = string.Empty;    // pretty label, e.g. "Outlet Temp"
    public string? Units { get; set; }
    public double? SetPoint { get; set; }
    public double? LowLow { get; set; }
    public double? Low { get; set; }
    public double? High { get; set; }
    public double? HighHigh { get; set; }
    public double? Minimum { get; set; }
    public double? Maximum { get; set; }
    public double? Average { get; set; }

    /// <summary>True when Average sits outside the [LowLow, HighHigh] envelope.</summary>
    public bool OutOfLimits =>
        Average is { } a &&
        ((LowLow is { } ll && a < ll) || (HighHigh is { } hh && a > hh));
}

/// <summary>
/// A sequence phase / flow path with its timing, projected from the
/// "{Phase}_Start_Date / _End_Date / _ET / _PT / _Duration" column families.
/// </summary>
public sealed class PhaseRow
{
    public string Name { get; set; } = string.Empty;    // "Warmup", "Path 1", "Prime", "Run", ...
    public DateTime? StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public string? ElapsedTime { get; set; }            // ET (HH:mm:ss)
    public string? ProcessTime { get; set; }            // PT (HH:mm:ss)
    public string? Duration { get; set; }
}

/// <summary>
/// Simple per-device min/max/avg row from the service BatchSummary table. This is the
/// source of the report's first data page — the "Mode / Device Path / Start Time /
/// Min / Max / Avg / Units" table printed by the legacy WinCC reports.
/// </summary>
public sealed class SummaryRow
{
    public string Device { get; set; } = string.Empty;
    public string Mode { get; set; } = string.Empty;
    /// <summary>When the device started logging in this mode.</summary>
    public DateTime? StartTime { get; set; }
    public double? Minimum { get; set; }
    public double? Maximum { get; set; }
    public double? Average { get; set; }
    public string? Units { get; set; }
}

/// <summary>
/// One recipe setpoint/limit entry, flattened out of the Parameters and Phases
/// collections into the label/value form used by the legacy "Setpoints" page
/// (e.g. "SIP Setpoints" / "CIP Setpoints" / "Cell lysis Setpoints") — one row per
/// Duration and per SP/LD/HD/LLD/HHD deviation limit, grouped by phase.
/// </summary>
public sealed class SetpointRow
{
    public string Phase { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
}

/// <summary>
/// The complete, report-ready view of one batch. It is projected into a
/// <see cref="BatchReportDataSet"/> before rendering, so DevExpress, a .repx override
/// and Crystal Reports all print from one identical set of rows.
/// </summary>
/// <summary>One recipe parameter with its captured Start and End values (from EquipmentSettings).</summary>
public sealed class RecipeParameterRow
{
    public string Name { get; set; } = string.Empty;
    public string? Units { get; set; }
    public string? StartValue { get; set; }
    public string? EndValue { get; set; }
}

/// <summary>
/// One sampled row from the CCS <c>DataLog</c> table (900 s cadence, per docs/10 §3) — the
/// "Batch DataLog" page. Carries every drive's current/speed even for machines that don't show
/// them; <see cref="ReportingOptions.DataLogColumnsFor"/> decides which columns a given
/// machine's report actually prints, and the same row set feeds the Load/Speed/Roll trend
/// charts (docs/10 §"Trend charts") so the table and the charts are always in sync.
/// </summary>
/// 
public sealed class DataLogRow
{
    public DateTime? TimeStamp { get; set; }
    public string? DateText { get; set; }
    public string? TimeText { get; set; }
    public string? Date { get; set; }
    public string? Time { get; set; }

    public string? Machine { get; set; }
    public string? BatchId { get; set; }
    public string? LotNo { get; set; }
    public string? BatchName { get; set; }
    public double? HfsAmp { get; set; }
    public double? HfsRpm { get; set; }
    public double? VfsAmp { get; set; }
    public double? VfsRpm { get; set; }
    public double? IfsAmp { get; set; }
    public double? IfsRpm { get; set; }
    public double? SbAmp { get; set; }
    public double? SbRpm { get; set; }
    public double? RollsAmp { get; set; }
    public double? RollsRpm { get; set; }
    public double? MillAmp { get; set; }
    public double? MillRpm { get; set; }

    public double? RollsForce { get; set; }
    public double? RollsGap { get; set; }
    public double? RollGapControl { get; set; }
    public double? RollsPressure { get; set; }

    /// <summary>Dynamic metric values keyed by column name (e.g. "MainCompressionForce", "TurretSpeed", "InletAirTemp").</summary>
    public Dictionary<string, object?> Values { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public object? GetValue(string column)
    {
        if (Values.TryGetValue(column, out var val) && val != null && val != DBNull.Value) return val;
        return column.ToUpperInvariant() switch
        {
            "DATE" or "DATETEXT" => DateText ?? Date ?? (TimeStamp.HasValue ? TimeStamp.Value.ToString("dd/MM/yyyy") : null),
            "TIME" or "TIMETEXT" => TimeText ?? Time ?? (TimeStamp.HasValue ? TimeStamp.Value.ToString("HH:mm:ss") : null),
            "HFS_CURRENT" or "HFS_AMP" => HfsAmp,
            "HFS_SPEED" or "HFS_RPM" => HfsRpm,
            "VFS_CURRENT" or "VFS_AMP" => VfsAmp,
            "VFS_SPEED" or "VFS_RPM" => VfsRpm,
            "IFS_CURRENT" or "IFS_AMP" => IfsAmp,
            "IFS_SPEED" or "IFS_RPM" => IfsRpm,
            "SB_CURRENT" or "SB_AMP" => SbAmp,
            "SB_SPEED" or "SB_RPM" => SbRpm,
            "ROLLS_CURRENT" or "ROLLS_AMP" => RollsAmp,
            "ROLLS_SPEED" or "ROLLS_RPM" => RollsRpm,
            "MILL_CURENT" or "MILL_CURRENT" or "MILL_AMP" => MillAmp,
            "MILL_SPEED" or "MILL_RPM" => MillRpm,
            "ROLLS_FORCE" => RollsForce,
            "ROLLS_GAP" => RollsGap,
            "ROLL_GAP_CONTROL" => RollGapControl,
            "ROLLS_PRESSURE" => RollsPressure,
            _ => null
        };
    }
}

public sealed class BatchReportModel
{
    // ---- identity / header ----
    public string BatchId { get; set; } = string.Empty;
    public string RecipeType { get; set; } = string.Empty;   // Production | CIP | SIP | Drain
    public string? RecipeName { get; set; }
    public string? ProductName { get; set; }
    public string? StartUser { get; set; }
    public string? EndUser { get; set; }
    public string? TotalTime { get; set; }
    public string? Machine { get; set; }
    public int? BatchNo { get; set; }
    public string? LotNo { get; set; }
    public string? BatchSize { get; set; }
    public DateTime? StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public string? Duration { get; set; }

    // ---- attribution (21 CFR Part 11) ----
    public string? Operator { get; set; }     // User_Logon — printed as "Start User"
    public string? CheckedBy { get; set; }
    /// <summary>Optional BatchHistory.CheckedDateUtc — printed as "Checked Date:".
    /// Null renders blank, exactly like the legacy "Checked By: Pending" pages.</summary>
    public DateTime? CheckedOn { get; set; }
    public string? ApprovedBy { get; set; }
    /// <summary>Optional BatchHistory.ApprovedDateUtc — printed as "Approved Date:".</summary>
    public DateTime? ApprovedOn { get; set; }
    public string? PrintedBy { get; set; }
    public DateTime PrintedOn { get; set; } = DateTime.Now;

    // ---- detail collections ----
    public List<ParameterRow> Parameters { get; set; } = new();
    public List<RecipeParameterRow> RecipeParameters { get; set; } = new();

    // ---- auxiliary collections, each from an explicitly named source ----
    /// <summary>Audit-trail entries from the SEPARATE WinCC audit database (cl_traildata),
    /// windowed on the batch start/end shifted by the configured UTC offset (-330 for IST).</summary>
    public List<AuditRow> AuditTrail { get; set; } = new();

    /// <summary>Alarms from the CCS data-service database (dbo.AlarmHistory), windowed on
    /// the batch start/end in LOCAL time.</summary>
    public List<AlarmRow> Alarms { get; set; } = new();

    /// <summary>Sampled process values from the CCS data-service database, driving the
    /// one-chart-per-tag trend pages.</summary>
    public List<TrendRow> Trends { get; set; } = new();

    /// <summary>Raw <c>DataLog</c> rows for the batch (900 s cadence), ordered by
    /// <c>SampleTimeUtc</c> — drives the "Batch DataLog" table and the five fixed
    /// Load/Speed/Roll trend chart pages (docs/10 §3, §"Trend charts").</summary>
    public List<DataLogRow> DataLogs { get; set; } = new();

    // ---- provenance, printed on the report and stored in the dataset ----
    public string? AlarmSource { get; set; }
    public string? AlarmWindowText { get; set; }
    public int AlarmOffsetMinutes { get; set; }
    public string? AuditSource { get; set; }
    public string? AuditWindowText { get; set; }
    public int AuditOffsetMinutes { get; set; }

    /// <summary>Every raw column from the external table, for the dynamic template path.</summary>
    public Dictionary<string, object?> Raw { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>True when the rich external Batch_Data_* row was found.</summary>
    public bool HasExternalRow { get; set; }

    /// <summary>
    /// The flattened dataset built from this model. Populated by the reader so that the
    /// UI, the DevExpress report and the Crystal hand-off all share one instance rather
    /// than each re-projecting the model.
    /// </summary>
    public BatchReportDataSet? DataSet { get; set; }

    public string DisplayTitle => $"{RecipeType} Batch Report \u2014 {BatchId}";
    public bool IsApproved => !string.IsNullOrWhiteSpace(ApprovedBy) &&
                              !ApprovedBy!.Equals("Pending", StringComparison.OrdinalIgnoreCase);
    public List<ReasonForChangeRow> ReasonsForChange { get; set; } = new();

    // ---- Global Pharma & Dynamic Reporting Extensions ----
    public Maximus.Core.Domain.Entities.EquipmentProfile? EquipmentProfile { get; set; }
    public Maximus.Core.Domain.Entities.SiteConfiguration? SiteConfiguration { get; set; }
    public Maximus.Core.Domain.Entities.ReportTemplate? Template { get; set; }
    public List<BatchSignOffRecord> SignOffs { get; set; } = new();
}

/// <summary>
/// A single 21 CFR Part 11 sign-off status entry for a batch.
/// </summary>
public sealed class BatchSignOffRecord
{
    public int StepNumber { get; set; }
    public string RoleName { get; set; } = string.Empty;
    public string Caption { get; set; } = string.Empty;
    public string Meaning { get; set; } = string.Empty;
    public string? SignedBy { get; set; }
    public DateTime? SignedOn { get; set; }
    public bool IsSigned => !string.IsNullOrWhiteSpace(SignedBy) && !SignedBy.Equals("Pending", StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// One audit-trail entry projected verbatim from the separate audit database's
/// <c>cl_traildata</c> query. The Date/Time text columns are produced by SQL Server's
/// SWITCHOFFSET conversion (stored UTC -> local wall clock), so they are display-ready
/// and match the site's existing audit report exactly.
/// </summary>
public sealed class AuditRow
{
    // 33 cl_traildata fields
    public string? ID { get; set; }
    public string? ProjectID { get; set; }
    public string? ProjectName { get; set; }
    public string? DateTime { get; set; }
    public string? TimeZoneOffset { get; set; }
    public string? WindowsUser { get; set; }
    public string? ApplicationUser { get; set; }
    public string? ComputerName { get; set; }
    public string? CategoryID { get; set; }
    public string? SubCategoryID { get; set; }
    public string? TargetID { get; set; }
    public string? TargetName { get; set; }
    public string? SpecificChangeID { get; set; }
    public string? ModificationID { get; set; }
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public string? OperatorMsgID { get; set; }
    public string? Reason { get; set; }
    public string? AuditType { get; set; }
    public string? Legacy_ProjectGUID { get; set; }
    public string? Legacy_DatabaseName { get; set; }
    public string? Legacy_ApplicationName { get; set; }
    public string? Legacy_TableName { get; set; }
    public string? Legacy_FieldName { get; set; }
    public string? Legacy_EventType { get; set; }
    public string? Legacy_EventItem { get; set; }
    public string? LocalIPAddress { get; set; }
    public string? RemoteIPAddress { get; set; }
    public string? ProductName { get; set; }
    public string? ApplicationName { get; set; }
    public string? TrackingCheckSum { get; set; }
    public string? TrailID { get; set; }
    public string? Misc { get; set; }

    // Formatted Date & Time (timezone-adjusted local)
    public string? DateText { get; set; }
    public string? TimeText { get; set; }

    // Standard / legacy aliases
    public string? Date => DateText ?? DateTime;
    public string? Time => TimeText;
    public string? Event { get; set; }
    public string? Action => Reason;
    public string? UserName { get; set; }
    public string? User => UserName ?? ApplicationUser ?? WindowsUser;
}
public enum ReportSection
{
    CoverPage,
    BatchSummary,
    RecipeParameters,
    DataLog,
    Alarms,
    ReasonForChange,
    AuditTrail,
    TrendCharts,
    ElectronicSignatures
}
/// <summary>
/// One alarm row from the CCS database's alarm query. Column meanings follow the
/// legacy "Batch Alarms" page: <see cref="AlarmType"/> is the "Type" column and
/// <see cref="State"/> is the "Status" column carrying WinCC's <c>+</c> (came in) /
/// <c>-</c> (went out) convention.
/// </summary>
public sealed class AlarmRow
{
    public string? DateText { get; set; }
    public string? TimeText { get; set; }
    /// <summary>"Alarm" / "Warning" / alarm class — the report's "Type" column.</summary>
    public string? AlarmType { get; set; }
    /// <summary>"+" or "-" — the report's "Status" column.</summary>
    public string? State { get; set; }
    public string? Message { get; set; }
    public string? Source { get; set; }
    public string? Priority { get; set; }
    public string? UserName { get; set; }
}

/// <summary>One sampled trend point from the CCS database's tag-log query.</summary>
public sealed class TrendRow
{
    public string? TimeText { get; set; }
    public string? Tag { get; set; }
    public double? Value { get; set; }
    public string? Units { get; set; }
    /// <summary>Optional long name (e.g. "Outlet Temperature") used in the chart title.</summary>
    public string? Description { get; set; }
}

/// <summary>
/// The report-ready view of a standalone audit report over an operator-chosen window.
/// </summary>
public sealed class AuditReportModel
{
    public DateTime FromLocal { get; set; }
    public DateTime ToLocal { get; set; }
    public string? PrintedBy { get; set; }
    public DateTime PrintedOn { get; set; } = DateTime.Now;
    public string? DateTimeFormat { get; set; }
    public List<AuditRow> Rows { get; set; } = new();

    public string WindowText
    {
        get
        {
            var fmt = !string.IsNullOrWhiteSpace(DateTimeFormat) ? DateTimeFormat : "dd-MMM-yyyy HH:mm:ss";
            return $"{FromLocal.ToString(fmt, System.Globalization.CultureInfo.InvariantCulture)} \u2013 {ToLocal.ToString(fmt, System.Globalization.CultureInfo.InvariantCulture)}";
        }
    }
}
public sealed class ReasonForChangeRow
{
    public string? Date { get; set; }
    public string? Time { get; set; }
    public string? Parameter { get; set; }
    public string? Reason { get; set; }
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public string? User { get; set; }
}
/// <summary>
/// The report-ready view of a standalone alarm report over an operator-chosen window,
/// fed by the Alarms ribbon page. Same rows as the batch report's Batch Alarms section,
/// just not scoped to a single batch.
/// </summary>
public sealed class AlarmReportModel
{
    public DateTime FromLocal { get; set; }
    public DateTime ToLocal { get; set; }
    public string? PrintedBy { get; set; }
    public DateTime PrintedOn { get; set; } = DateTime.Now;
    public string? BatchId { get; set; }
    public string? Lotno { get; set; }
    public List<AlarmRow> Rows { get; set; } = new();

    public string WindowText =>
        $"{FromLocal:dd-MMM-yyyy HH:mm:ss} \u2013 {ToLocal:dd-MMM-yyyy HH:mm:ss}";

    public string SubjectText =>
        string.IsNullOrWhiteSpace(BatchId) ? WindowText : $"Batch {BatchId} \u00B7 {WindowText}";
}
public sealed class ReportHostOptions
{
    public bool EnableBatch { get; set; } = true;
    public bool EnableAlarm { get; set; } = true;
    public bool EnableAudit { get; set; } = true;

    public bool AllowPreview { get; set; } = true;
    public bool AllowPrint { get; set; } = true;
    public bool AllowExportPdf { get; set; } = true;
    public bool AllowExportExcel { get; set; } = true;

    public string UserName { get; set; } = Environment.UserName;
}