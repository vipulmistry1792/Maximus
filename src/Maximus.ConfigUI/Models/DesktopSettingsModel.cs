namespace Maximus.ConfigUI.Models;

/// <summary>
/// An editable view of <c>Maximus.Reporting.Desktop\appsettings.json</c>.
///
/// <para><b>Why this is a hand-written mirror rather than a reference to the real options
/// classes.</b> <c>Maximus.Reporting.Desktop</c> targets <c>net8.0-windows</c> and pulls in
/// DevExpress WinForms. Referencing it from this <c>net8.0</c> web project would drag a WinForms
/// UI stack into the configuration site and break the build on any non-Windows build agent. The
/// three sections below therefore restate the shape of <c>BatchDataOptions</c>,
/// <c>AuditDatabaseOptions</c> and <c>ReportingOptions</c> — and the writer preserves any key it
/// does not know about, so a property added to the desktop app later survives a round trip
/// through this page untouched.</para>
/// </summary>
public sealed class DesktopSettingsModel
{
    /// <summary>Absolute path of the file being edited.</summary>
    public string FilePath { get; set; } = string.Empty;

    /// <summary>False when the path resolved but no file is there yet (Save will create it).</summary>
    public bool FileExists { get; set; }

    public DateTimeOffset? LastWriteUtc { get; set; }

    /// <summary>Paths that were probed, shown when nothing could be found.</summary>
    public List<string> ProbedPaths { get; set; } = new();

    /// <summary>Non-fatal observations raised by the validator (missing aliases, odd offsets…).</summary>
    public List<string> Warnings { get; set; } = new();

    /// <summary>The most recent backups written next to the file, newest first.</summary>
    public List<string> Backups { get; set; } = new();

    public DesktopDatabaseSection Database { get; set; } = new();
    public DesktopAuditSection Audit { get; set; } = new();
    public DesktopReportingSection Reporting { get; set; } = new();
}

/// <summary>Mirrors <c>Ccs:Database</c> as the reporting head consumes it (BatchDataOptions).</summary>
public sealed class DesktopDatabaseSection
{
    public string Provider { get; set; } = "SqlServer";
    public string ConnectionString { get; set; } = string.Empty;
    public int CommandTimeoutSeconds { get; set; } = 60;

    /// <summary>0 = AlarmHistory is already on the operator's local clock (this platform's default).</summary>
    public int AlarmOffsetMinutes { get; set; }
    public string AlarmsQuery { get; set; } = string.Empty;

    public int TrendOffsetMinutes { get; set; }
    public string TrendsQuery { get; set; } = string.Empty;

    public int MaxTrendRows { get; set; } = 5000;
    public int MaxTrendSeries { get; set; } = 12;

    /// <summary>One tag per line. Empty = every logged tag, in whatever order it arrives.</summary>
    public string TrendTagOrderText { get; set; } = string.Empty;
}

/// <summary>Mirrors <c>Ccs:AuditDatabase</c> (the separate WinCC cl_traildata database).</summary>
public sealed class DesktopAuditSection
{
    public bool Enabled { get; set; } = true;
    public string Provider { get; set; } = "SqlServer";
    public string ConnectionString { get; set; } = string.Empty;
    public int CommandTimeoutSeconds { get; set; } = 60;

    /// <summary>-330 for IST: cl_traildata stores UTC, the operator picks local wall-clock.</summary>
    public int UtcOffsetMinutes { get; set; } = -330;

    public string AuditQuery { get; set; } = string.Empty;
    public string AlarmsQuery { get; set; } = string.Empty;
    public string TrendsQuery { get; set; } = string.Empty;
    public int MaxTrendRows { get; set; } = 500;
}

/// <summary>Mirrors <c>Ccs:Reporting</c> (ReportingOptions).</summary>
public sealed class DesktopReportingSection
{
    // identity
    public string CompanyName { get; set; } = string.Empty;
    public string SiteName { get; set; } = string.Empty;
    public string SystemName { get; set; } = "Maximus Data Service";
    public string? LogoPath { get; set; }

    /// <summary>One <c>RecipeType=Equipment name</c> per line.</summary>
    public string EquipmentNamesText { get; set; } = string.Empty;
    public string DefaultEquipmentName { get; set; } = string.Empty;
    public string MachineModel { get; set; } = string.Empty;
    public string SerialNumber { get; set; } = string.Empty;
    public string PageHeaderModelCaption { get; set; } = "Machine Model";

    // layout
    public bool PrintCoverPage { get; set; } = true;
    public bool ShowEmptySections { get; set; } = true;
    public string NoDataText { get; set; } = "No data available";
    public bool PageBreakBeforeAlarms { get; set; } = true;
    public bool PageBreakBeforeAudit { get; set; } = true;
    public bool PageBreakBeforeSetpoints { get; set; } = true;
    public bool ShowTrendCharts { get; set; } = true;
    public float TrendChartHeight { get; set; } = 300f;

    /// <summary>One <c>TAG=Description</c> per line.</summary>
    public string TagDescriptionsText { get; set; } = string.Empty;

    // units
    public string TemperatureUnits { get; set; } = "\u00B0C";
    public string PressureUnits { get; set; } = "BAR";
    public string FlowUnits { get; set; } = "L/m";
    public string DurationUnits { get; set; } = "HH:MM:SS";
    public int SetpointColumnsPerRow { get; set; } = 5;

    // formats
    public string DateFormat { get; set; } = "dd/MM/yyyy";
    public string TimeFormat { get; set; } = "HH:mm:ss";
    public string DateTimeFormat { get; set; } = "dd/MM/yyyy HH:mm:ss";
    public string NumberFormat { get; set; } = "0.0";

    // chrome / folders
    public string Skin { get; set; } = "The Bezier";
    public string TemplateDirectory { get; set; } = "Templates";
    public string ExportDirectory { get; set; } = "Reports";
    public string DataSetDirectory { get; set; } = "Datasets";
    public bool ExportDataSetOnGenerate { get; set; }
    public string PageSize { get; set; } = "A4";

    // Part 11
    public bool RequireSignOff { get; set; } = true;
    public bool DraftWatermarkUntilApproved { get; set; } = true;

    public bool ShowLogoInPageHeader { get; set; } = true;
    public float LogoHeaderHeight { get; set; } = 28f;
    public float LogoHeaderWidth { get; set; } = 110f;
    public float LogoCoverHeight { get; set; } = 70f;
    public float LogoCoverWidth { get; set; } = 260f;
}
