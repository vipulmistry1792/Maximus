using System;
using System.Collections.Generic;
using System.Data;

namespace Maximus.Reporting.Engine.Models
{
    public sealed class SiteConfigurationModel
    {
        public long Id { get; set; }
        public string SiteCode { get; set; } = string.Empty;
        public string CompanyName { get; set; } = string.Empty;
        public string SiteName { get; set; } = string.Empty;
        public string? FacilityCode { get; set; }
        public string TimeZoneId { get; set; } = "UTC";
        public string DateFormat { get; set; } = "dd-MMM-yyyy";
        public string TimeFormat { get; set; } = "HH:mm:ss";
        public string? LogoPath { get; set; }
        public string? FooterText { get; set; }
        public bool IsActive { get; set; } = true;
    }

    public sealed class EquipmentProfileModel
    {
        public long Id { get; set; }
        public string EquipmentCode { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Category { get; set; } = "General";
        public string? Model { get; set; }
        public string? SerialNumber { get; set; }
        public string? AssetId { get; set; }
        public long? SiteConfigurationId { get; set; }
        public string? DefaultTemplateKey { get; set; }
        public string ProcessLogTableName { get; set; } = "DataLog";
        public string BatchSummaryTableName { get; set; } = "Batch_Summary";
        public bool IsActive { get; set; } = true;
    }

    public sealed class ReportTemplateModel
    {
        public long Id { get; set; }
        public string TemplateKey { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string RecipeType { get; set; } = "Production";
        public long? EquipmentProfileId { get; set; }
        public long? SiteConfigurationId { get; set; }
        public string Status { get; set; } = "Approved";
        public int Revision { get; set; } = 1;
        public bool IsActive { get; set; } = true;
        public bool IsDefault { get; set; }
        public string PageSize { get; set; } = "A4";
        public string Orientation { get; set; } = "Portrait";
        public bool RequireSignOff { get; set; } = true;
        public bool ShowEmptySections { get; set; } = true;

        public List<ReportTemplateSectionModel> Sections { get; set; } = new();
        public List<ReportTemplateFieldModel> Fields { get; set; } = new();
        public List<ReportTemplateChartModel> Charts { get; set; } = new();
        public List<ReportSignatureWorkflowModel> SignatureWorkflows { get; set; } = new();
    }

    public sealed class ReportTemplateSectionModel
    {
        public long Id { get; set; }
        public long ReportTemplateId { get; set; }
        public string SectionKey { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string SectionType { get; set; } = "DataTable";
        public string TableSource { get; set; } = string.Empty;
        public string? DataSourceKey { get; set; }
        public string? QuerySql { get; set; }
        public string? SectionConfigJson { get; set; }
        public string? Description { get; set; }
        public int SortOrder { get; set; }
        public bool PageBreakBefore { get; set; }
        public bool ShowIfEmpty { get; set; } = true;
        public bool Visible { get; set; } = true;

        public List<ReportTemplateFieldModel> Fields { get; set; } = new();
        public List<ReportTemplateChartModel> Charts { get; set; } = new();
    }

    public sealed class ReportTemplateFieldModel
    {
        public long Id { get; set; }
        public long ReportTemplateId { get; set; }
        public long? ReportTemplateSectionId { get; set; }
        public string TableSource { get; set; } = "DataLog";
        public string SourceField { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public string Section { get; set; } = "Body";
        public string Location { get; set; } = "Body"; // Cover | PageHeader | Both | Body | Footer
        public int SortOrder { get; set; }
        public string DataType { get; set; } = "Text";
        public string? FormatString { get; set; }
        public string? Units { get; set; }
        public bool Visible { get; set; } = true;
        public int Column { get; set; } = 1;
        public float WidthPercentage { get; set; } = 100f;
        public string Alignment { get; set; } = "Left";
        public string AggregationType { get; set; } = "None";
        public string? OutOfSpecRule { get; set; }
        public string? ExpressionFormula { get; set; }
    }

    public sealed class ReportTemplateChartModel
    {
        public long Id { get; set; }
        public long ReportTemplateId { get; set; }
        public long? ReportTemplateSectionId { get; set; }
        public string Title { get; set; } = string.Empty;
        public float Height { get; set; } = 500f;
        public int SortOrder { get; set; }
        public string? PrimaryAxisTitle { get; set; }
        public string? SecondaryAxisTitle { get; set; }
        public double? PrimaryAxisMin { get; set; }
        public double? PrimaryAxisMax { get; set; }
        public bool PageBreakBefore { get; set; } = true;
        public bool Visible { get; set; } = true;
        public string DataSource { get; set; } = "Auto";
        public string? TableSource { get; set; }
        public string? ArgumentField { get; set; }

        public List<ReportTemplateChartSeriesModel> Series { get; set; } = new();
    }

    public sealed class ReportTemplateChartSeriesModel
    {
        public long Id { get; set; }
        public long ReportTemplateChartId { get; set; }
        public string SourceTag { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string SeriesType { get; set; } = "Line"; // Line | Bar | StackedBar | Area | Pie
        public string ColorHex { get; set; } = "#2563EB";
        public int LineWidth { get; set; } = 2;
        public bool UseSecondaryAxis { get; set; }
        public double? HighLimit { get; set; }
        public double? LowLimit { get; set; }
        public int SortOrder { get; set; }
    }

    public sealed class ReportSignatureWorkflowModel
    {
        public long Id { get; set; }
        public long ReportTemplateId { get; set; }
        public int StepNumber { get; set; } = 1;
        public string RoleName { get; set; } = "Operator";
        public string Caption { get; set; } = "Checked By:";
        public string DefaultMeaning { get; set; } = "Review & Verification";
        public bool IsMandatory { get; set; } = true;
        public string TargetUserColumn { get; set; } = "Checked_By";
        public string TargetDateColumn { get; set; } = "Checked_By_Date";
        public bool IsActive { get; set; } = true;
    }

    public sealed class TableExecutionDiagnostic
    {
        public string TableKey { get; set; } = string.Empty;
        public string DataSourceKey { get; set; } = string.Empty;
        public int RowCount { get; set; }
        public long ElapsedMs { get; set; }
        public bool UsedFailover { get; set; }
        public string? Error { get; set; }
    }

    /// <summary>
    /// Universal report payload supporting any report type (Batch BMR, Logbook, Energy, OEE,
    /// Alarm, Audit, Comparison, LiveSnapshot) across WinCC, Desktop, and Web.
    /// </summary>
    public sealed class UniversalReportPayload
    {
        public string ReportKey { get; set; } = "BATCH_BMR";
        public string DisplayTitle { get; set; } = "Maximus Report";
        public string TemplateKey { get; set; } = string.Empty;
        public string RecipeType { get; set; } = "Production";
        public string BatchId { get; set; } = string.Empty;
        public string? LotNo { get; set; }
        public string? Machine { get; set; }
        public DateTime? FromTime { get; set; }
        public DateTime? ToTime { get; set; }
        public string? PrintedBy { get; set; }
        public DateTime PrintedOn { get; set; } = DateTime.Now;
        public string? CheckedBy { get; set; }
        public DateTime? CheckedOn { get; set; }
        public string? ApprovedBy { get; set; }
        public DateTime? ApprovedOn { get; set; }

        public bool IsApproved =>
            !string.IsNullOrWhiteSpace(ApprovedBy) &&
            !ApprovedBy!.Trim().Equals("Pending", StringComparison.OrdinalIgnoreCase);

        /// <summary>Header row / summary scalar fields (case-insensitive).</summary>
        public Dictionary<string, object?> Raw { get; set; } =
            new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

        /// <summary>All dynamic tables loaded across one or more DataSources.</summary>
        public Dictionary<string, DataTable> DynamicTables { get; set; } =
            new Dictionary<string, DataTable>(StringComparer.OrdinalIgnoreCase);

        public List<TableExecutionDiagnostic> Diagnostics { get; set; } = new();

        public ReportTemplateModel? Template { get; set; }
        public EquipmentProfileModel? EquipmentProfile { get; set; }
        public SiteConfigurationModel? SiteConfiguration { get; set; }
        public DataSet? DataSet { get; set; }
    }
}
