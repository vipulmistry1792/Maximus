using Maximus.Reporting.Desktop.Data;



namespace Maximus.Reporting.Desktop.Configuration;



/// <summary>

/// Presentation-only options for the reporting head, bound from the

/// <c>"Ccs:Reporting"</c> section of appsettings.json. The database, provider and

/// connection string are read from the shared <c>"Ccs:Database"</c> section, so this

/// app always targets the same database as the Worker and ConfigUI.

///

/// <para>The defaults reproduce the legacy WinCC-generated MP350 batch report exactly:

/// a cover page carrying the equipment identity, a repeating page header with the

/// Printed/Checked/Approved attribution strip, the process-data table, the recipe

/// setpoints page, one trend chart per tag, the Batch Alarms page and the Audit Logs

/// page — in that order, and every section printed even when it has no rows.</para>

/// </summary>

public sealed class ReportingOptions

{







    public const string SectionName = "Ccs:Reporting";



    // ------------------------------------------------------------------ identity

    /// <summary>Printed as "Company Name :" on the cover and on every page header.</summary>

    public string CompanyName { get; set; } = "Granules India Limited";



    /// <summary>Free-text site/line description, printed under the logo on the cover.</summary>

    public string SiteName { get; set; } = "Granules India Ltd. Gagillapur";



    public string SystemName { get; set; } = "Maximus Data Service";



    /// <summary>

    /// When true, batches with database report templates (from 08/09 schema) or non-roller compactor

    /// equipment will be rendered using the DynamicReportDocument engine.

    /// </summary>

    public bool EnableDynamicReporting { get; set; } = true;



    /// <summary>Optional absolute path to a PNG/JPG logo shown on the cover page.</summary>

    public string? LogoPath { get; set; }



    /// <summary>Optional path to a secondary / customer logo shown below the title on the cover page.</summary>

    public string? CustomerLogoPath { get; set; }



    /// <summary>Alias for CustomerLogoPath.</summary>

    public string? SecondaryLogoPath

    {

        get => CustomerLogoPath;

        set => CustomerLogoPath = value;

    }



    /// <summary>

    /// Equipment name printed on the cover. The CCS roller compactor is single-mode, so

    /// there is no per-recipe-type equipment split; this is a single configurable value.

    /// The cover primarily shows Model / Serial Number / Equipment ID (see below), so this

    /// may be left blank.

    /// </summary>

    public string EquipmentName { get; set; } = "Roller Compactor";



    /// <summary>Printed as "Model :" on the cover. Per machine — CCS1025 / CCS320 / CCS720.</summary>

    public string MachineModel { get; set; } = "CCS720";



    /// <summary>Printed as "Serial Number :" on the cover.</summary>

    public string SerialNumber { get; set; } = "CCS720-0101";



    /// <summary>Printed as "EQUIPMENT ID :" on the cover (the plant asset tag).</summary>

    public string EquipmentId { get; set; } = "GMB/MF/320";



    /// <summary>Printed in the cover footer, e.g. "A Unit of IDEX Corporation".</summary>

    public string FooterText { get; set; } = "A Unit of IDEX Corporation";



    /// <summary>

    /// Caption used for the model line inside the repeating page header. The legacy

    /// reports are inconsistent here — some pages print "Machine Model :" and others

    /// "Equipement ID :" — so the label is configurable per site.

    /// </summary>

    public string PageHeaderModelCaption { get; set; } = "Machine Model";



    // ------------------------------------------------------------------ layout

    /// <summary>Print the standalone identity cover page as page 1.</summary>

    public bool PrintCoverPage { get; set; } = true;



    /// <summary>

    /// Print every section (process data, setpoints, trends, alarms, audit) even when it

    /// returned no rows, with its title, column headers and a single "no data" line — so

    /// a reviewer can see that the section was evaluated and was genuinely empty rather

    /// than silently omitted. This is the behaviour of the legacy WinCC reports, where

    /// e.g. the Batch Alarms page still prints its header on a batch with no alarms.

    /// </summary>

    public bool ShowEmptySections { get; set; } = true;



    /// <summary>Text printed on the single placeholder line of an empty section.</summary>

    public string NoDataText { get; set; } = "No data available";



    /// <summary>Start the Batch Alarms and Audit Logs sections on a fresh page.</summary>

    public bool PageBreakBeforeAlarms { get; set; } = true;

    public bool PageBreakBeforeAudit { get; set; } = true;

    public bool PageBreakBeforeSetpoints { get; set; } = true;

    public bool PageBreakBeforeDataLog { get; set; } = true;

    public bool PageBreakBeforeReasonForChange { get; set; } = true;



    /// <summary>Render the one-chart-per-tag trend pages.</summary>

    public bool ShowTrendCharts { get; set; } = true;



    /// <summary>Chart height in report units (1/100 inch). 300 = 3 in.</summary>

    public float TrendChartHeight { get; set; } = 700f;

    public List<TrendSeriesOption> TrendSeries { get; set; } = new();



    /// <summary>

    /// Default data source for trend charts: "Auto", "DataLog", "WinCcArchive", or "Sql".

    /// </summary>

    public string TrendDataSource { get; set; } = "Auto";



    /// <summary>

    /// Dynamic multi-series and multi-page trend charts configured via options / INI.

    /// </summary>

    public List<TrendChartDefinition> DynamicTrendCharts { get; set; } = new();

    /// <summary>

    /// Long descriptions appended to the tag name in the trend chart title, e.g.

    /// <c>"TT-02" -&gt; "Outlet Temperature"</c> prints as "TT-02 Outlet Temperature".

    /// A description supplied by the trend query's <c>[Description]</c> column wins

    /// over this map.

    /// </summary>

    public string? LeftLogoPath { get; set; }

    public string? RightLogoPath { get; set; }

    public Dictionary<string, string> TagDescriptions { get; set; } =

        new(StringComparer.OrdinalIgnoreCase)

        {

            ["HFS"] = "Horizontal Feed Screw",

            ["VFS"] = "Vertical Feed Screw",

            ["IFS"] = "Inclined Feed Screw",

            ["SB"] = "Sheet Breaker",

            ["ROLLS"] = "Rolls",

            ["MILLS"] = "Mills",

            ["ROLLS_FORCE"] = "Roll Force",

            ["ROLLS_GAP"] = "Roll Gap",

        };



    /// <summary>Legend/units strip. CCS roller compactor uses RPM / kN·cm / mm.</summary>

    public string SpeedUnits { get; set; } = "RPM";

    public string CurrentUnits { get; set; } = "A";

    public string ForceUnits { get; set; } = "kN/cm";

    public string GapUnits { get; set; } = "mm";

    public string DurationUnits { get; set; } = "HH:MM:SS";



    // Retained for the DataSet/report pipeline (bound to columns of the same name). Repurposed

    // to the CCS units so any legacy binding still prints a sensible value.

    public string TemperatureUnits { get; set; } = "\u00B0C";

    public string PressureUnits { get; set; } = "kN/cm";

    public string FlowUnits { get; set; } = "RPM";



    /// <summary>Number of value/label pairs per row on the setpoints page (legacy prints 5).</summary>

    public int SetpointColumnsPerRow { get; set; } = 5;



    // ------------------------------------------------------------------ formats

    public string DateFormat { get; set; } = "dd/MM/yyyy";

    public string TimeFormat { get; set; } = "HH:mm:ss";

    public string DateTimeFormat { get; set; } = "dd/MM/yyyy HH:mm:ss";

    public string NumberFormat { get; set; } = "0.0";



    // ------------------------------------------------------------------ chrome

    /// <summary>Skin applied to the shell and the report preview/designer chrome.</summary>

    public string Skin { get; set; } = "The Bezier";



    /// <summary>

    /// Folder holding end-user-designed *.repx templates. When a file named

    /// "{RecipeType}.repx" exists here it overrides the built-in layout for that

    /// recipe type, so designers can iterate without a rebuild.

    /// </summary>

    public string TemplateDirectory { get; set; } = "Templates";



    /// <summary>Default export folder for PDF/XLSX output.</summary>

    public string ExportDirectory { get; set; } = "Reports";



    /// <summary>

    /// Folder that receives the Crystal Reports hand-off artefacts:

    /// <c>BatchReportDataSet.xsd</c> (schema, used as the Crystal ADO.NET DataSet

    /// datasource) and per-batch <c>*.xml</c> data files.

    /// </summary>

    public string DataSetDirectory { get; set; } = "Datasets";



    /// <summary>Write the batch DataSet to <see cref="DataSetDirectory"/> every time a

    /// report is generated. Off by default — turn on while designing Crystal layouts.</summary>

    public bool ExportDataSetOnGenerate { get; set; } = false;



    /// <summary>Paper: A4 | Letter.</summary>

    public string PageSize { get; set; } = "A4";



    /// <summary>

    /// When true (21 CFR Part 11 mode) printing and exporting require an

    /// electronic sign-off that is recorded in the hash-chained AuditHistory.

    /// </summary>

    public bool RequireSignOff { get; set; } = false;



    /// <summary>Stamp a DRAFT watermark until a batch has an ApprovedBy value.</summary>

    public bool DraftWatermarkUntilApproved { get; set; } = false;



    // ------------------------------------------------------------------ helpers

    /// <summary>Single equipment name — CCS is single-mode, so the recipe type is ignored.

    /// Kept for call-site compatibility with the report/dataset builders.</summary>

    public string EquipmentNameFor(string? recipeType) => EquipmentName;



    /// <summary>

    /// Per-machine DataLog / trend visibility. Each CCS model has a different drive set

    /// (CCS320 has no IFS or Sheet Breaker; CCS720's sample report omits IFS; CCS1025 has the

    /// full set), so the columns and trend series shown are chosen per machine here instead of

    /// being fixed in the report. Edit in appsettings.json (Ccs:Reporting:MachineProfiles) or,

    /// once surfaced, on the ConfigUI Reporting page. Machine key = DeviceMaster machine, e.g.

    /// "CCS720".

    /// </summary>

    public Dictionary<string, MachineReportProfile> MachineProfiles { get; set; } =

        new(StringComparer.OrdinalIgnoreCase)

        {

            ["CCS1025"] = new() { Drives = new() { "HFS", "VFS", "IFS", "SB", "ROLLS", "MILL" } },

            ["CCS320"] = new() { Drives = new() { "HFS", "VFS", "ROLLS", "MILL" }, ShowRollGapControl = false },

            ["CCS720"] = new() { Drives = new() { "HFS", "VFS", "ROLLS", "MILL" } },

        };



    /// <summary>Profile for a machine, or an all-drives default when the machine is unmapped.</summary>

    public MachineReportProfile ProfileFor(string? machine) =>

        machine is not null && MachineProfiles.TryGetValue(machine, out var p) ? p : MachineReportProfile.Default;



    /// <summary>DataLog column names to show for a machine, in order: each visible drive's

    /// current + speed column, then Roll Force / Gap when enabled. Honours WinCC's MILL_CURENT

    /// spelling. Use this to build the DataLog table and to hide the unused columns.</summary>

    public IReadOnlyList<string> DataLogColumnsFor(string? machine)

    {

        var p = ProfileFor(machine);

        var cols = new List<string>();

        foreach (var d in p.Drives)

        {

            cols.Add(d.Equals("MILL", StringComparison.OrdinalIgnoreCase) ? "MILL_CURENT" : $"{d}_CURRENT");

            cols.Add($"{d}_SPEED");

        }

        if (p.ShowRollForce) cols.Add("ROLLS_FORCE");

        if (p.ShowRollGap) cols.Add("ROLLS_GAP");

        return cols;

    }



    /// <summary>Column-header caption for a drive key. The legacy report prints "MILLS AMP" /

    /// "MILLS RPM" (plural) for the <c>MILL</c> drive; every other drive prints as-is.</summary>

    public static string DriveCaption(string drive) =>

        drive.Equals("MILL", StringComparison.OrdinalIgnoreCase) ? "MILLS" : drive;



    public string DescriptionFor(string? tag) =>

        !string.IsNullOrWhiteSpace(tag) && TagDescriptions.TryGetValue(tag!, out var d) ? d : string.Empty;

    /// <summary>

    /// Repeat the logo in the page header of every content page, not just the cover. The legacy

    /// WinCC printouts carry it on every page, and a page separated from its cover has to be

    /// identifiable on its own — which is the whole point of a controlled document.

    /// </summary>

    public bool ShowLogoInPageHeader { get; set; } = true;



    /// <summary>Whether to show Batch Size in the repeating page header table.</summary>

    public bool ShowBatchSize { get; set; } = true;



    /// <summary>Whether to show Lot No in the repeating page header table.</summary>

    public bool ShowLotNo { get; set; } = true;



    /// <summary>Logo height inside the repeating page header, in report units (1/100 in).</summary>

    public float LogoHeaderHeight { get; set; } = 28f;



    /// <summary>Logo width inside the repeating page header, in report units (1/100 in).</summary>

    public float LogoHeaderWidth { get; set; } = 110f;



    /// <summary>Logo height on the cover page, in report units. 70 = 0.7 in.</summary>

    public float LogoCoverHeight { get; set; } = 70f;



    /// <summary>Logo width on the cover page, in report units.</summary>

    public float LogoCoverWidth { get; set; } = 260f;



    /// <summary>

    /// Which columns are visible in the Audit Trail section and standalone Audit Report.

    /// </summary>

    public AuditColumnOptions AuditColumns { get; set; } = new AuditColumnOptions();



        public sealed class AuditColumnOptions
    {
        // Standard / formatted columns
        public bool Date { get; set; } = true;
        public bool Time { get; set; } = true;
        public bool Event { get; set; } = true;
        public bool OldValue { get; set; } = true;
        public bool NewValue { get; set; } = true;
        public bool User { get; set; } = true;

        // 33 cl_traildata database columns
        public bool ID { get; set; } = false;
        public bool ProjectID { get; set; } = false;
        public bool ProjectName { get; set; } = false;
        public bool DateTime { get; set; } = false;
        public bool TimeZoneOffset { get; set; } = false;
        public bool WindowsUser { get; set; } = false;
        public bool ApplicationUser { get; set; } = false;
        public bool ComputerName { get; set; } = false;
        public bool CategoryID { get; set; } = false;
        public bool SubCategoryID { get; set; } = false;
        public bool TargetID { get; set; } = false;
        public bool TargetName { get; set; } = false;
        public bool SpecificChangeID { get; set; } = false;
        public bool ModificationID { get; set; } = false;
        public bool OperatorMsgID { get; set; } = false;
        public bool Reason { get; set; } = false;
        public bool AuditType { get; set; } = false;
        public bool Legacy_ProjectGUID { get; set; } = false;
        public bool Legacy_DatabaseName { get; set; } = false;
        public bool Legacy_ApplicationName { get; set; } = false;
        public bool Legacy_TableName { get; set; } = false;
        public bool Legacy_FieldName { get; set; } = false;
        public bool Legacy_EventType { get; set; } = false;
        public bool Legacy_EventItem { get; set; } = false;
        public bool LocalIPAddress { get; set; } = false;
        public bool RemoteIPAddress { get; set; } = false;
        public bool ProductName { get; set; } = false;
        public bool ApplicationName { get; set; } = false;
        public bool TrackingCheckSum { get; set; } = false;
        public bool TrailID { get; set; } = false;
        public bool Misc { get; set; } = false;

        public struct ColumnEntry
        {
            public string Field;
            public string Header;
            public float Weight;
            public ColumnEntry(string field, string header, float weight)
            {
                Field = field;
                Header = header;
                Weight = weight;
            }
        }

        public System.Collections.Generic.List<ColumnEntry> GetActiveEntries()
        {
            var list = new System.Collections.Generic.List<ColumnEntry>();

            if (ID) list.Add(new ColumnEntry(nameof(Data.AuditRow.ID), "ID", 0.8f));
            if (ProjectID) list.Add(new ColumnEntry(nameof(Data.AuditRow.ProjectID), "Project ID", 1.0f));
            if (ProjectName) list.Add(new ColumnEntry(nameof(Data.AuditRow.ProjectName), "Project Name", 1.5f));
            if (DateTime) list.Add(new ColumnEntry(nameof(Data.AuditRow.DateTime), "Date Time", 1.5f));
            if (Date) list.Add(new ColumnEntry(nameof(Data.AuditRow.DateText), "Date", 1.0f));
            if (Time) list.Add(new ColumnEntry(nameof(Data.AuditRow.TimeText), "Time", 0.9f));
            if (TimeZoneOffset) list.Add(new ColumnEntry(nameof(Data.AuditRow.TimeZoneOffset), "Time Zone Offset", 0.8f));
            if (WindowsUser) list.Add(new ColumnEntry(nameof(Data.AuditRow.WindowsUser), "Windows User", 1.2f));
            if (ApplicationUser) list.Add(new ColumnEntry(nameof(Data.AuditRow.ApplicationUser), "Application User", 1.2f));
            if (User) list.Add(new ColumnEntry(nameof(Data.AuditRow.UserName), "User", 1.2f));
            if (ComputerName) list.Add(new ColumnEntry(nameof(Data.AuditRow.ComputerName), "Computer Name", 1.2f));
            if (CategoryID) list.Add(new ColumnEntry(nameof(Data.AuditRow.CategoryID), "Category ID", 0.8f));
            if (SubCategoryID) list.Add(new ColumnEntry(nameof(Data.AuditRow.SubCategoryID), "Sub Category ID", 0.8f));
            if (TargetID) list.Add(new ColumnEntry(nameof(Data.AuditRow.TargetID), "Target ID", 1.0f));
            if (TargetName) list.Add(new ColumnEntry(nameof(Data.AuditRow.TargetName), "Target Name", 2.0f));
            if (Event) list.Add(new ColumnEntry(nameof(Data.AuditRow.Event), "Event", 2.5f));
            if (SpecificChangeID) list.Add(new ColumnEntry(nameof(Data.AuditRow.SpecificChangeID), "Specific Change ID", 0.8f));
            if (ModificationID) list.Add(new ColumnEntry(nameof(Data.AuditRow.ModificationID), "Modification ID", 0.8f));
            if (OldValue) list.Add(new ColumnEntry(nameof(Data.AuditRow.OldValue), "Old Value", 2.0f));
            if (NewValue) list.Add(new ColumnEntry(nameof(Data.AuditRow.NewValue), "New Value", 2.0f));
            if (OperatorMsgID) list.Add(new ColumnEntry(nameof(Data.AuditRow.OperatorMsgID), "Operator Msg ID", 1.0f));
            if (Reason) list.Add(new ColumnEntry(nameof(Data.AuditRow.Reason), "Reason", 2.0f));
            if (AuditType) list.Add(new ColumnEntry(nameof(Data.AuditRow.AuditType), "Audit Type", 1.0f));
            if (Legacy_ProjectGUID) list.Add(new ColumnEntry(nameof(Data.AuditRow.Legacy_ProjectGUID), "Legacy Project GUID", 1.5f));
            if (Legacy_DatabaseName) list.Add(new ColumnEntry(nameof(Data.AuditRow.Legacy_DatabaseName), "Legacy Database Name", 1.5f));
            if (Legacy_ApplicationName) list.Add(new ColumnEntry(nameof(Data.AuditRow.Legacy_ApplicationName), "Legacy Application Name", 1.5f));
            if (Legacy_TableName) list.Add(new ColumnEntry(nameof(Data.AuditRow.Legacy_TableName), "Legacy Table Name", 1.5f));
            if (Legacy_FieldName) list.Add(new ColumnEntry(nameof(Data.AuditRow.Legacy_FieldName), "Legacy Field Name", 1.8f));
            if (Legacy_EventType) list.Add(new ColumnEntry(nameof(Data.AuditRow.Legacy_EventType), "Legacy Event Type", 1.2f));
            if (Legacy_EventItem) list.Add(new ColumnEntry(nameof(Data.AuditRow.Legacy_EventItem), "Legacy Event Item", 1.2f));
            if (LocalIPAddress) list.Add(new ColumnEntry(nameof(Data.AuditRow.LocalIPAddress), "Local IP Address", 1.2f));
            if (RemoteIPAddress) list.Add(new ColumnEntry(nameof(Data.AuditRow.RemoteIPAddress), "Remote IP Address", 1.2f));
            if (ProductName) list.Add(new ColumnEntry(nameof(Data.AuditRow.ProductName), "Product Name", 1.5f));
            if (ApplicationName) list.Add(new ColumnEntry(nameof(Data.AuditRow.ApplicationName), "Application Name", 1.5f));
            if (TrackingCheckSum) list.Add(new ColumnEntry(nameof(Data.AuditRow.TrackingCheckSum), "Tracking CheckSum", 1.5f));
            if (TrailID) list.Add(new ColumnEntry(nameof(Data.AuditRow.TrailID), "Trail ID", 0.8f));
            if (Misc) list.Add(new ColumnEntry(nameof(Data.AuditRow.Misc), "Misc", 1.5f));

            return list;
        }

        public string[] GetHeaders()
        {
            var entries = GetActiveEntries();
            var arr = new string[entries.Count];
            for (int i = 0; i < entries.Count; i++) arr[i] = entries[i].Header;
            return arr;
        }

        public string[] GetFields()
        {
            var entries = GetActiveEntries();
            var arr = new string[entries.Count];
            for (int i = 0; i < entries.Count; i++) arr[i] = entries[i].Field;
            return arr;
        }

        public float[] GetWeights()
        {
            var entries = GetActiveEntries();
            var arr = new float[entries.Count];
            for (int i = 0; i < entries.Count; i++) arr[i] = entries[i].Weight;
            return arr;
        }
    }


    public class DataLogColumnOptions

    {

        public bool Date { get; set; } = true;

        public bool Time { get; set; } = true;



        public bool HFSAmp { get; set; } = true;

        public bool HFSRpm { get; set; } = true;



        public bool VFSAmp { get; set; } = true;

        public bool VFSRpm { get; set; } = true;



        public bool IFSAmp { get; set; } = true;

        public bool IFSRpm { get; set; } = true;



        public bool SBAmp { get; set; } = true;

        public bool SBRpm { get; set; } = true;



        public bool RollsAmp { get; set; } = true;

        public bool RollsRpm { get; set; } = true;



        public bool MillAmp { get; set; } = true;

        public bool MillRpm { get; set; } = true;



        public bool RollForce { get; set; } = true;

        public bool RollGap { get; set; } = true;

    }

    public sealed class DataLogNumberFormatOptions

    {

        public string Amp { get; set; } = "0";

        public string Rpm { get; set; } = "0";

        public string RollForce { get; set; } = "0.0";

        public string RollGap { get; set; } = "0.0";

    }

    public DataLogColumnOptions DataLogColumns { get; set; } = new();

    public DataLogNumberFormatOptions DataLogNumberFormats { get; set; } = new();



    public ThemeOptions Theme { get; set; } = new();

    public SectionLabelOptions Sections { get; set; } = new();

    public SecurityOptions Security { get; set; } = new();

    public string WatermarkText { get; set; } = "DRAFT";



    public sealed class ThemeOptions

    {

        public string PrimaryColor { get; set; } = "#1e293b";

        public string AccentColor { get; set; } = "#2563eb";

        public string HeaderFillColor { get; set; } = "#f1f5f9";

        public string ZebraRowColor { get; set; } = "#f8fafc";

        public string LineColor { get; set; } = "#e2e8f0";

        public string AlarmColor { get; set; } = "#dc2626";

        public string FontFamily { get; set; } = "Segoe UI";

        public float CoverTitleFontSize { get; set; } = 20f;

        public float SectionHeadingFontSize { get; set; } = 10.5f;

        public float BodyFontSize { get; set; } = 8.5f;

        public float ColumnHeaderFontSize { get; set; } = 8f;

        public int MarginLeft { get; set; } = 40;

        public int MarginRight { get; set; } = 40;

        public int MarginTop { get; set; } = 40;

        public int MarginBottom { get; set; } = 40;

    }



    public sealed class SectionLabelOptions

    {

        public string BatchSummaryTitle { get; set; } = "Batch Summary";

        public string RecipeParametersTitle { get; set; } = "Recipe Parameters";

        public string DataLogTitle { get; set; } = "Batch DataLog";

        public string AlarmsTitle { get; set; } = "Batch Alarms";

        public string ReasonForChangeTitle { get; set; } = "Reason For Change";

        public string AuditTitle { get; set; } = "Audit Logs";

    }



    public sealed class SecurityOptions
    {
        public string DesignerPassword { get; set; } = string.Empty;
        public bool AllowReportDesign { get; set; } = false;
    }



    public sealed class TrendChartDefinition

    {

        public string Title { get; set; } = string.Empty;

        public List<string> Tags { get; set; } = new List<string>();

        public string YAxisTitle { get; set; } = string.Empty;

        public float Height { get; set; } = 450f;

        public bool PageBreakBefore { get; set; } = true;

        public string Source { get; set; } = "Auto"; // "Auto" | "DataLog" | "WinCcArchive" | "Sql"

    }

}



/// <summary>

/// Which drives and trend charts a given CCS machine shows in its batch report. Lets one report

/// serve all three models: CCS320 (no IFS / Sheet Breaker), CCS720 and CCS1025 each show their own

/// drive set. Bound from <c>Ccs:Reporting:MachineProfiles:{machine}</c>.

/// </summary>

public sealed class MachineReportProfile

{

    /// <summary>Drives whose AMP/RPM columns and Load/Speed trend series appear.

    /// Valid names: HFS, VFS, IFS, SB, ROLLS, MILL.</summary>

    public List<string> Drives { get; set; } = new() { "HFS", "VFS", "IFS", "SB", "ROLLS", "MILL" };



    public bool ShowRollForce { get; set; } = true;

    public bool ShowRollGap { get; set; } = true;

    public bool ShowRollGapControl { get; set; } = true;

    public bool ShowLoadTrend { get; set; } = true;

    public bool ShowSpeedTrend { get; set; } = true;



    /// <summary>Fallback shown when a machine has no profile: every drive and chart.</summary>

    public static readonly MachineReportProfile Default = new();

}



