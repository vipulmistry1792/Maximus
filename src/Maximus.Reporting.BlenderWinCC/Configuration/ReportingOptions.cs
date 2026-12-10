using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.IO;

using Maximus.Reporting.BlenderWinCC.Data;

namespace Maximus.Reporting.BlenderWinCC.Configuration
{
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
    public sealed partial class ReportingOptions
    {



        public const string SectionName = "Ccs:Reporting";

        // ------------------------------------------------------------------ identity
        /// <summary>Printed as "Company Name :" on the cover and on every page header.</summary>
        public string CompanyName { get; set; } = "Granules India Limited";

        /// <summary>Free-text site/line description, printed under the logo on the cover.</summary>
        public string SiteName { get; set; } = "Granules India Ltd. Gagillapur";

        public string SystemName { get; set; } = "Maximus Data Service";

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
        /// Blender report layout format:
        /// "Aurobindo" (WO_74 Aurobindo Production Report style), "ProductionReport" (Octagonal Blender style),
        /// "IbcBlender" (IBC Blender style), or "CcsStandard".
        /// </summary>
        public string BlenderReportFormat { get; set; } = "ProductionReport";

        /// <summary>Optional explicit report title override (e.g. "PRODUCTION REPORT" or "IBC BLENDER BATCH REPORT").</summary>
        public string ReportTitle { get; set; } = string.Empty;

        /// <summary>Optional Product Code (e.g. "31000082") printed under Recipe Details in IBC Blender format.</summary>
        public string ProductCode { get; set; } = string.Empty;

        /// <summary>Print Interval (Min) displayed in Production Report Batch Details (e.g. "1").</summary>
        public string PrintIntervalMin { get; set; } = "1";

        /// <summary>
        /// Caption used for the model line inside the repeating page header. The legacy
        /// reports are inconsistent here — some pages print "Machine Model :" and others
        /// "Equipement ID :" — so the label is configurable per site.
        /// </summary>
        public string PageHeaderModelCaption { get; set; } = "Machine Model";

        /// <summary>
        /// When true, batches with database report templates (from 08/09 schema) or non-roller compactor
        /// equipment will be rendered using the DynamicReportDocument engine.
        /// </summary>
        public bool EnableDynamicReporting { get; set; } = false;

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
        /// Dynamic multi-series and multi-page trend charts configured via [TrendCharts] in INI.
        /// When configured, both BatchReportDocument and DynamicReportDocument render these charts dynamically.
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
        public string DateFormat { get; set; } = "dd.MM.yyyy";
        public string TimeFormat { get; set; } = "HH:mm:ss";
        public string DateTimeFormat { get; set; } = "dd.MM.yyyy HH:mm:ss";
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
        //public IReadOnlyList<string> DataLogColumnsFor(string? machine)
        //{
        //    var p = ProfileFor(machine);
        //    var cols = new List<string>();
        //    foreach (var d in p.Drives)
        //    {
        //        cols.Add(d.Equals("MILL", StringComparison.OrdinalIgnoreCase) ? "MILL_CURENT" : $"{d}_CURRENT");
        //        cols.Add($"{d}_SPEED");
        //    }
        //    if (p.ShowRollForce) cols.Add("ROLLS_FORCE");
        //    if (p.ShowRollGap) cols.Add("ROLLS_GAP");
        //    return cols;
        //}
        public IReadOnlyList<string> DataLogColumnsFor(string? machine)
        {
            var c = DataLogColumns;
            var cols = new List<string>();

            if (c.Date)
                cols.Add("Date");

            if (c.Time)
                cols.Add("Time");

            if (c.HFSAmp)
                cols.Add("HFS_CURRENT");

            if (c.HFSRpm)
                cols.Add("HFS_SPEED");

            if (c.VFSAmp)
                cols.Add("VFS_CURRENT");

            if (c.VFSRpm)
                cols.Add("VFS_SPEED");

            if (c.IFSAmp)
                cols.Add("IFS_CURRENT");

            if (c.IFSRpm)
                cols.Add("IFS_SPEED");

            if (c.SBAmp)
                cols.Add("SB_CURRENT");

            if (c.SBRpm)
                cols.Add("SB_SPEED");

            if (c.RollsAmp)
                cols.Add("ROLLS_CURRENT");

            if (c.RollsRpm)
                cols.Add("ROLLS_SPEED");

            if (c.MillAmp)
                cols.Add("MILL_CURRENT");

            if (c.MillRpm)
                cols.Add("MILL_SPEED");

            if (c.RollForce)
                cols.Add("ROLLS_FORCE");

            if (c.RollGap)
                cols.Add("ROLLS_GAP");

            if (c.WaterInlet)
                cols.Add("WATER_INLET");

            if (c.WaterOutlet)
                cols.Add("WATER_OUTLET");

            if (c.VacuumDeaeration)
                cols.Add("VACUUM_DE_AERATION");

            if (c.ShowCustomColumns && c.CustomColumns != null)
            {
                foreach (var cc in c.CustomColumns)
                {
                    if (cc.Visible && !string.IsNullOrWhiteSpace(cc.Name) && !cols.Contains(cc.Name, StringComparer.OrdinalIgnoreCase))
                        cols.Add(cc.Name);
                }
            }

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

        public sealed class DataLogCustomColumn
        {
            public string Name { get; set; } = string.Empty;
            public string Caption { get; set; } = string.Empty;
            public string Format { get; set; } = "0.0";
            public float Width { get; set; } = 1.10f;
            public bool Visible { get; set; } = true;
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

            public bool WaterInlet { get; set; } = true;
            public bool WaterOutlet { get; set; } = true;
            public bool VacuumDeaeration { get; set; } = true;

            public bool ShowCustomColumns { get; set; } = true;

            public string WaterInletCaption { get; set; } = "Water Inlet";
            public string WaterOutletCaption { get; set; } = "Water Outlet";
            public string VacuumDeaerationCaption { get; set; } = "Vacuum De-aeration";

            /// <summary>Dynamic arbitrary columns configured via INI: Name:Caption:Format:Width:Visible</summary>
            public List<DataLogCustomColumn> CustomColumns { get; set; } = new List<DataLogCustomColumn>();
        }
        public sealed class DataLogNumberFormatOptions
        {
            public string Amp { get; set; } = "0";
            public string Rpm { get; set; } = "0";
            public string RollForce { get; set; } = "0.0";
            public string RollGap { get; set; } = "0.0";
            public string WaterInlet { get; set; } = "0.0";
            public string WaterOutlet { get; set; } = "0.0";
            public string VacuumDeaeration { get; set; } = "0.0";
        }
        public DataLogColumnOptions DataLogColumns { get; set; } = new();
        public DataLogNumberFormatOptions DataLogNumberFormats { get; set; } = new();
        /// <summary>
        /// Which drives and trend charts a given CCS machine shows in its batch report. Lets one report
        /// serve all three models: CCS320 (no IFS / Sheet Breaker), CCS720 and CCS1025 each show their own
        /// drive set. Bound from <c>Ccs:Reporting:MachineProfiles:{machine}</c>.
        /// </summary>

        // ------------------------------------------------------------------ batch popup
        /// <summary>
        /// Controls whether a band-selection popup is shown before Preview / Print / Export
        /// of a Batch Report. Loaded from <c>[BatchReport]</c> in the INI.
        /// </summary>
        public BatchPopupOptions BatchPopup { get; set; } = new BatchPopupOptions();

        // ------------------------------------------------------------------ audit columns
        /// <summary>
        /// Which columns are visible in the Audit Trail Report.
        /// Loaded from <c>[AuditColumns]</c> in the INI.
        /// </summary>
        public AuditColumnOptions AuditColumns { get; set; } = new AuditColumnOptions();

        /// <summary>
        /// Controls which metadata fields are shown in repeating headers / cover pages
        /// across all report templates. Loaded from <c>[ReportHeader]</c> in the INI.
        /// </summary>
        public ReportHeaderOptions HeaderColumns { get; set; } = new ReportHeaderOptions();

        /// <summary>
        /// Controls when the band-selection popup appears before a Batch Report action.
        /// All three flags are <c>false</c> by default so existing sites see no change.
        /// </summary>
        public sealed class BatchPopupOptions
        {
            /// <summary>Show band selector before Preview.</summary>
            public bool AskOnPreview { get; set; } = false;

            /// <summary>Show band selector before Print.</summary>
            public bool AskOnPrint { get; set; } = false;

            /// <summary>Show band selector before Export PDF.</summary>
            public bool AskOnExport { get; set; } = false;

            // ── default tick-state for every checkbox in the popup ──────────
            public bool DefaultCoverPage { get; set; } = true;
            public bool DefaultBatchSummary { get; set; } = true;
            public bool DefaultRecipeParameters { get; set; } = true;
            public bool DefaultDataLog { get; set; } = true;
            public bool DefaultAlarms { get; set; } = true;
            public bool DefaultReasonForChange { get; set; } = true;
            public bool DefaultAuditTrail { get; set; } = true;
            public bool DefaultTrendCharts { get; set; } = true;
            public bool DefaultElectronicSignatures { get; set; } = true;

            /// <summary>
            /// Builds a <see cref="ReportOptions"/> pre-filled from the INI defaults.
            /// Passed to <c>BatchBandSelectorForm</c> as its initial tick-state.
            /// </summary>
            public ReportOptions ToDefaultReportOptions() => new ReportOptions
            {
                IncludeCoverPage = DefaultCoverPage,
                IncludeBatchSummary = DefaultBatchSummary,
                IncludeRecipeParameters = DefaultRecipeParameters,
                IncludeDataLog = DefaultDataLog,
                IncludeAlarms = DefaultAlarms,
                IncludeReasonForChange = DefaultReasonForChange,
                IncludeAuditTrail = DefaultAuditTrail,
                IncludeTrendCharts = DefaultTrendCharts,
                IncludeElectronicSignatures = DefaultElectronicSignatures,
            };
        }

        /// <summary>
        /// Which columns are rendered in the standalone Audit Trail Report.
        /// Loaded from <c>[AuditColumns]</c> in the INI. All visible by default so
        /// existing deployments are unaffected.
        /// </summary>
                public sealed class AuditColumnOptions
        {
            // Standard / formatted columns
            public bool Date { get; set; } = true;
            public bool Time { get; set; } = true;
            public bool OldValue { get; set; } = true;
            public bool NewValue { get; set; } = true;
            public bool Comment { get; set; } = true;
            public bool Tags { get; set; } = true;
            public bool Event { get; set; } = false;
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
                public bool Centered;
                public ColumnEntry(string field, string header, float weight, bool centered = false)
                {
                    Field = field;
                    Header = header;
                    Weight = weight;
                    Centered = centered;
                }
            }

            public System.Collections.Generic.List<ColumnEntry> GetActiveEntries()
            {
                var list = new System.Collections.Generic.List<ColumnEntry>();

                if (ID) list.Add(new ColumnEntry(nameof(Data.AuditRow.ID), "ID", 0.8f, true));
                if (ProjectID) list.Add(new ColumnEntry(nameof(Data.AuditRow.ProjectID), "Project ID", 1.0f, true));
                if (ProjectName) list.Add(new ColumnEntry(nameof(Data.AuditRow.ProjectName), "Project Name", 1.5f));
                if (DateTime) list.Add(new ColumnEntry(nameof(Data.AuditRow.DateTime), "Date Time", 1.5f, true));
                if (Date) list.Add(new ColumnEntry(nameof(Data.AuditRow.DateText), "DATE", 0.85f, true));
                if (Time) list.Add(new ColumnEntry(nameof(Data.AuditRow.TimeText), "TIME", 0.75f, true));
                if (OldValue) list.Add(new ColumnEntry(nameof(Data.AuditRow.OldValue), "OLD VALUE", 0.80f));
                if (NewValue) list.Add(new ColumnEntry(nameof(Data.AuditRow.NewValue), "NEW VALUE", 0.80f));
                if (Comment) list.Add(new ColumnEntry(nameof(Data.AuditRow.Message), "COMMENT / REASON", 1.90f));
                if (Tags) list.Add(new ColumnEntry(nameof(Data.AuditRow.Tags), "TAGS / EVENT", 1.60f));
                if (Event) list.Add(new ColumnEntry(nameof(Data.AuditRow.Event), "EVENT", 2.00f));
                if (User) list.Add(new ColumnEntry(nameof(Data.AuditRow.UserName), "USER", 0.85f, true));

                // Remaining extended cl_traildata columns
                if (TimeZoneOffset) list.Add(new ColumnEntry(nameof(Data.AuditRow.TimeZoneOffset), "Time Zone Offset", 0.8f, true));
                if (WindowsUser) list.Add(new ColumnEntry(nameof(Data.AuditRow.WindowsUser), "Windows User", 1.2f));
                if (ApplicationUser) list.Add(new ColumnEntry(nameof(Data.AuditRow.ApplicationUser), "Application User", 1.2f));
                if (ComputerName) list.Add(new ColumnEntry(nameof(Data.AuditRow.ComputerName), "Computer Name", 1.2f));
                if (CategoryID) list.Add(new ColumnEntry(nameof(Data.AuditRow.CategoryID), "Category ID", 0.8f, true));
                if (SubCategoryID) list.Add(new ColumnEntry(nameof(Data.AuditRow.SubCategoryID), "Sub Category ID", 0.8f, true));
                if (TargetID) list.Add(new ColumnEntry(nameof(Data.AuditRow.TargetID), "Target ID", 1.0f, true));
                if (TargetName) list.Add(new ColumnEntry(nameof(Data.AuditRow.TargetName), "Target Name", 2.0f));
                if (SpecificChangeID) list.Add(new ColumnEntry(nameof(Data.AuditRow.SpecificChangeID), "Specific Change ID", 0.8f, true));
                if (ModificationID) list.Add(new ColumnEntry(nameof(Data.AuditRow.ModificationID), "Modification ID", 0.8f, true));
                if (OperatorMsgID) list.Add(new ColumnEntry(nameof(Data.AuditRow.OperatorMsgID), "Operator Msg ID", 1.0f, true));
                if (Reason) list.Add(new ColumnEntry(nameof(Data.AuditRow.Reason), "Reason", 2.0f));
                if (AuditType) list.Add(new ColumnEntry(nameof(Data.AuditRow.AuditType), "Audit Type", 1.0f, true));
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
                if (TrailID) list.Add(new ColumnEntry(nameof(Data.AuditRow.TrailID), "Trail ID", 0.8f, true));
                if (Misc) list.Add(new ColumnEntry(nameof(Data.AuditRow.Misc), "Misc", 1.5f));

                if (list.Count == 0)
                {
                    list.Add(new ColumnEntry(nameof(Data.AuditRow.DateText), "DATE", 0.85f, true));
                    list.Add(new ColumnEntry(nameof(Data.AuditRow.Message), "COMMENT / REASON", 1.90f));
                }

                return list;
            }

            // ── derived helpers used by AuditReportDocument ─────────────────

            /// <summary>Column header captions in display order, for visible columns only.</summary>
            public string[] GetHeaders()
            {
                var entries = GetActiveEntries();
                var arr = new string[entries.Count];
                for (int i = 0; i < entries.Count; i++) arr[i] = entries[i].Header;
                return arr;
            }

            /// <summary>Bound field names matching <see cref="GetHeaders"/> order.</summary>
            public string[] GetFields()
            {
                var entries = GetActiveEntries();
                var arr = new string[entries.Count];
                for (int i = 0; i < entries.Count; i++) arr[i] = entries[i].Field;
                return arr;
            }

            /// <summary>
            /// Proportional column widths (relative units) in display order.
            /// Total is normalised by the report to fill the page width.
            /// </summary>
            public float[] GetWeights()
            {
                var entries = GetActiveEntries();
                var arr = new float[entries.Count];
                for (int i = 0; i < entries.Count; i++) arr[i] = entries[i].Weight;
                return arr;
            }
        }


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
    }

    // ===========================================================================
    //  Partial class extension — keeps the additions in a separate logical block
    //  so the original file stays unmodified above the marker line.
    // ===========================================================================

    // ===========================================================================
    //  OEM configuration extensions — all driven from INI sections below
    // ===========================================================================

    public sealed partial class ReportingOptions
    {
        // ─── [Filter] ─────────────────────────────────────────────────────────
        public FilterOptions Filter { get; set; } = new FilterOptions();

        // ─── [BatchGrid] ──────────────────────────────────────────────────────
        public BatchGridOptions BatchGrid { get; set; } = new BatchGridOptions();

        // ─── [AlarmGrid] ──────────────────────────────────────────────────────
        public AlarmGridOptions AlarmGrid { get; set; } = new AlarmGridOptions();

        // ─── [AlarmReport] ────────────────────────────────────────────────────
        public AlarmReportColumnOptions AlarmReportColumns { get; set; } = new AlarmReportColumnOptions();

        // ─── [SignOff] ────────────────────────────────────────────────────────
        public SignOffLabelOptions SignOff { get; set; } = new SignOffLabelOptions();

        // ─── [Export] ─────────────────────────────────────────────────────────
        public ExportOptions Export { get; set; } = new ExportOptions();

        // ─── [UI] ─────────────────────────────────────────────────────────────
        public UiOptions UI { get; set; } = new UiOptions();

        // ─── [Sections] ───────────────────────────────────────────────────────
        public SectionLabelOptions Sections { get; set; } = new SectionLabelOptions();

        // ─── [Watermark] ──────────────────────────────────────────────────────
        /// <summary>Text stamped as watermark when <see cref="DraftWatermarkUntilApproved"/> is on.</summary>
        public string WatermarkText { get; set; } = "DRAFT \u2013 NOT APPROVED";

        // ======================================================================
        //  Nested option classes
        // ======================================================================

        public sealed class FilterOptions
        {
            /// <summary>How many days back the From-date initialises to. Default 30.</summary>
            public int DefaultDaysBack { get; set; } = 30;
            /// <summary>Max rows returned from the batch list query. Default 1000.</summary>
            public int MaxBatchRows { get; set; } = 1000;
        }

        // ── Batch browser grid ────────────────────────────────────────────────
        public sealed class BatchGridColumn
        {
            public bool Visible { get; set; }
            public string Caption { get; set; }
            public int Width { get; set; }
            public BatchGridColumn(bool visible, string caption, int width)
            { Visible = visible; Caption = caption; Width = width; }
        }

        public sealed class BatchGridOptions
        {
            public BatchGridColumn BatchNumber { get; set; } = new BatchGridColumn(true, "Batch ID", 140);
            public BatchGridColumn RecipeName { get; set; } = new BatchGridColumn(true, "Recipe Name", 180);
            public BatchGridColumn ProductName { get; set; } = new BatchGridColumn(true, "Product Name", 180);
            public BatchGridColumn StartUser { get; set; } = new BatchGridColumn(true, "Started By", 120);
            public BatchGridColumn BatchStart { get; set; } = new BatchGridColumn(true, "Batch Start", 170);
            public BatchGridColumn EndUser { get; set; } = new BatchGridColumn(true, "Ended By", 120);
            public BatchGridColumn BatchEnd { get; set; } = new BatchGridColumn(true, "Batch End", 170);
            public BatchGridColumn CheckedBy { get; set; } = new BatchGridColumn(true, "Checked By", 120);
            public BatchGridColumn ApprovedBy { get; set; } = new BatchGridColumn(true, "Approved By", 120);
            public BatchGridColumn CheckedDate { get; set; } = new BatchGridColumn(true, "Checked Date", 160);
            public BatchGridColumn ApprovedDate { get; set; } = new BatchGridColumn(true, "Approved Date", 160);
        }

        // ── Alarm workspace grid ──────────────────────────────────────────────
        public sealed class AlarmGridOptions
        {
            public bool ShowDate; public string DateCaption = "Date"; public int DateWidth = 100;
            public bool ShowTime; public string TimeCaption = "Time"; public int TimeWidth = 90;
            public bool ShowType; public string TypeCaption = "Type"; public int TypeWidth = 90;
            public bool ShowStatus; public string StatusCaption = "Status"; public int StatusWidth = 70;
            public bool ShowMessage; public string MessageCaption = "Message text"; public int MessageWidth = 420;
            public bool ShowSource; public string SourceCaption = "Source"; public int SourceWidth = 140;
            public bool ShowPriority; public string PriorityCaption = "Priority"; public int PriorityWidth = 80;
            public bool ShowUser; public string UserCaption = "User"; public int UserWidth = 120;
            // Defaults — all visible
            public AlarmGridOptions()
            {
                ShowDate = ShowTime = ShowType = ShowStatus = ShowMessage =
                ShowSource = ShowPriority = ShowUser = true;
            }
        }

        // ── Printed & batch alarm report columns ──────────────────────────────
        public sealed class AlarmReportColumnOptions
        {
            public bool ShowSr { get; set; } = false;
            public bool ShowDate { get; set; } = true;
            public bool ShowTime { get; set; } = true;
            public bool ShowType { get; set; } = false;
            public bool ShowSource { get; set; } = true;
            public bool ShowMessage { get; set; } = true;
            public bool ShowDuration { get; set; } = true;
            public bool ShowPriority { get; set; } = false;
            public bool ShowUser { get; set; } = true;
            public bool ShowStatus { get; set; } = true;

            public struct ColumnEntry
            {
                public string Field;
                public string Header;
                public float Weight;
                public bool Centered;
                public ColumnEntry(string field, string header, float weight, bool centered = false)
                {
                    Field = field;
                    Header = header;
                    Weight = weight;
                    Centered = centered;
                }
            }

            public System.Collections.Generic.List<ColumnEntry> GetActiveEntries()
            {
                var list = new System.Collections.Generic.List<ColumnEntry>();
                if (ShowSr) list.Add(new ColumnEntry("Sr", "SR", 0.40f, true));
                if (ShowDate) list.Add(new ColumnEntry("Date", "DATE", 0.85f, true));
                if (ShowTime) list.Add(new ColumnEntry("Time", "TIME", 0.75f, true));
                if (ShowType) list.Add(new ColumnEntry("Type", "TYPE", 0.80f, true));
                if (ShowSource) list.Add(new ColumnEntry("Source", "SOURCE", 0.90f, false));
                if (ShowMessage) list.Add(new ColumnEntry("MessageText", "EVENT / MESSAGE", 2.25f, false));
                if (ShowDuration) list.Add(new ColumnEntry("DurationText", "DURATION", 0.80f, true));
                if (ShowPriority) list.Add(new ColumnEntry("Priority", "PRIORITY", 0.70f, true));
                if (ShowUser) list.Add(new ColumnEntry("User", "USER", 0.90f, true));
                if (ShowStatus) list.Add(new ColumnEntry("Status", "STATUS", 0.65f, true));

                if (list.Count == 0)
                {
                    list.Add(new ColumnEntry("Date", "DATE", 0.85f, true));
                    list.Add(new ColumnEntry("MessageText", "EVENT / MESSAGE", 2.25f, false));
                    list.Add(new ColumnEntry("Status", "STATUS", 0.65f, true));
                }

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

        // ── Report Header metadata field visibility ([ReportHeader]) ────────
        public sealed class ReportHeaderOptions
        {
            public bool ShowEquipmentName { get; set; } = true;
            public bool ShowEquipmentId { get; set; } = true;
            public bool ShowMachineModel { get; set; } = true;
            public bool ShowSerialNumber { get; set; } = true;
            public bool ShowSystemName { get; set; } = true;
            public bool ShowRecipeName { get; set; } = true;
            public bool ShowProductName { get; set; } = true;
            public bool ShowProductCode { get; set; } = true;
            public bool ShowBatchNumber { get; set; } = true;
            public bool ShowStartTime { get; set; } = true;
            public bool ShowEndTime { get; set; } = true;
            public bool ShowStartUser { get; set; } = true;
            public bool ShowEndUser { get; set; } = true;
            public bool ShowDuration { get; set; } = true;
            public bool ShowPrintInterval { get; set; } = true;
            public bool ShowNoOfStages { get; set; } = true;
            public bool ShowPrintedBy { get; set; } = true;
        }

        // ── Sign-off role labels ──────────────────────────────────────────────
        public sealed class SignOffLabelOptions
        {
            /// <summary>Label on the ribbon button and in the printed report strip. Default "Checked By".</summary>
            public string CheckedByLabel { get; set; } = "Checked By";
            /// <summary>Label on the ribbon button and in the printed report strip. Default "Approved By".</summary>
            public string ApprovedByLabel { get; set; } = "Approved By";
        }

        // ── Export behaviour ──────────────────────────────────────────────────
        public sealed class ExportOptions
        {
            /// <summary>
            /// When non-empty, exports are saved directly here without a SaveFileDialog.
            /// Tokens in <see cref="FileNamePattern"/> are substituted at export time.
            /// </summary>
            public string AutoExportDirectory { get; set; } = string.Empty;

            /// <summary>
            /// Filename template (extension is appended automatically).
            /// Supported tokens: <c>{BatchId}</c> <c>{LotNo}</c> <c>{Date}</c>
            /// <c>{Time}</c> <c>{DateTime}</c>.
            /// </summary>
            public string FileNamePattern { get; set; } = "{BatchId}_{DateTime}";

            /// <summary>After a silent auto-export, offer to open the containing folder.</summary>
            public bool OpenFolderAfterExport { get; set; } = true;

            public bool HasAutoExport =>
                !string.IsNullOrWhiteSpace(AutoExportDirectory);

            /// <summary>Resolve a concrete file name for a batch export.</summary>
            public string BuildFileName(string? batchId, string? lotNo, string extension)
            {
                var now = System.DateTime.Now;
                var name = FileNamePattern
                    .Replace("{BatchId}", Sanitise(batchId ?? "batch"))
                    .Replace("{LotNo}", Sanitise(lotNo ?? string.Empty))
                    .Replace("{Date}", now.ToString("yyyyMMdd"))
                    .Replace("{Time}", now.ToString("HHmmss"))
                    .Replace("{DateTime}", now.ToString("yyyyMMdd_HHmmss"));
                // Collapse any double-underscores left by empty LotNo
                while (name.Contains("__")) name = name.Replace("__", "_");
                name = name.TrimEnd('_');
                return name + "." + extension.TrimStart('.');
            }

            /// <summary>Resolve a concrete file name for a non-batch export (alarm / audit).</summary>
            public string BuildFileName(string prefix, string extension)
            {
                var now = System.DateTime.Now;
                return Sanitise(prefix) + "_" + now.ToString("yyyyMMdd_HHmmss")
                       + "." + extension.TrimStart('.');
            }

            private static string Sanitise(string s)
            {
                var sb = new System.Text.StringBuilder(s.Length);
                foreach (var c in s)
                    sb.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_');
                return sb.ToString();
            }
        }

        // ── UI behaviour ──────────────────────────────────────────────────────
        public sealed class UiOptions
        {
            /// <summary>Tab shown on load: "Batches" (default) or "Alarms".</summary>
            public string DefaultTab { get; set; } = "Batches";
            /// <summary>Whether the Alarms tab is shown at all.</summary>
            public bool ShowAlarmTab { get; set; } = true;
        }

        // ── Report section heading labels ─────────────────────────────────────
        
        // ── Security & Designer Options ──────────────────────────────────────
        public SecurityOptions Security { get; set; } = new SecurityOptions();

        // ── Theme Options ────────────────────────────────────────────────────
        public ThemeOptions Theme { get; set; } = new ThemeOptions();

        // ---- WinCC Archive Options ----
        public WinCcArchiveOptions WinCcArchive { get; set; } = new WinCcArchiveOptions();

        public sealed class SecurityOptions
        {
            public string DesignerPassword { get; set; } = string.Empty;
            public bool AllowReportDesign { get; set; } = false;
        }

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
    }

    public enum TrendSourceMode
    {
        Sql,
        WinCcArchive
    }

    public sealed class WinCcArchiveOptions
    {
        public TrendSourceMode Mode { get; set; } = TrendSourceMode.Sql;
        public string ConnectionString { get; set; } = string.Empty;
        public string LinkedServerName { get; set; } = "LnkRtDb_WinCCOLEDB";
        public int IntervalSeconds { get; set; } = 60;
        public int AggregationMode { get; set; } = 1;
        public string Timestep { get; set; } = "TIMESTEP=60,2";
        public string TestTimeBegin { get; set; } = "2026-09-01 00:00:00";
        public string TestTimeEnd { get; set; } = "2026-09-01 01:00:00";

        /// <summary>Global semicolon-delimited ValueIDs from dbo.Archive to query in CCS (no recipe type)</summary>
        public string TagIds { get; set; } = string.Empty;

        /// <summary>Alias for TagIds</summary>
        public string ValueIds { get => TagIds; set => TagIds = value; }

        /// <summary>Recipe-wise ValueID list, e.g. ["Production"] = "348;1;2;3"</summary>
        public Dictionary<string, string> RecipeTagIds { get; set; } =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Cached or configured mapping from ValueID to ValueName</summary>
        public Dictionary<int, string> ValueIdToName { get; set; } = new Dictionary<int, string>();

        /// <summary>Cached or configured mapping from ValueName to ValueID</summary>
        public Dictionary<string, int> TagNameToId { get; set; } =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    }
}