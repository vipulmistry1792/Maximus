using System;
using System.Collections.Generic;

namespace Maximus.Reporting.BlenderWinCC.Data
{
    /// <summary>
    /// Site configuration entity model for 21 CFR Part 11 plant-wide header/footer branding.
    /// Maps to dbo.SiteConfiguration.
    /// </summary>
    public sealed class SiteConfigurationModel
    {
        public long Id { get; set; }
        public string SiteCode { get; set; } = string.Empty;
        public string CompanyName { get; set; } = string.Empty;
        public string SiteName { get; set; } = string.Empty;
        public string? FacilityCode { get; set; }
        public string TimeZoneId { get; set; } = "Asia/Kolkata";
        public string DateFormat { get; set; } = "dd-MMM-yyyy";
        public string TimeFormat { get; set; } = "HH:mm:ss";
        public string? LogoPath { get; set; }
        public string? FooterText { get; set; }
        public bool IsActive { get; set; } = true;
    }

    /// <summary>
    /// Archetype/profile definition for equipment (CCS series or generic OSD pharma machines).
    /// Maps to dbo.EquipmentProfile.
    /// </summary>
    public sealed class EquipmentProfileModel
    {
        public long Id { get; set; }
        public string EquipmentCode { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Category { get; set; } = "RollerCompactor";
        public string? Model { get; set; }
        public string? SerialNumber { get; set; }
        public string? AssetId { get; set; }
        public long? SiteConfigurationId { get; set; }
        public string? DefaultTemplateKey { get; set; }
        public string ProcessLogTableName { get; set; } = "DataLog";
        public string BatchSummaryTableName { get; set; } = "Batch_Summary";
        public bool IsActive { get; set; } = true;
    }

    /// <summary>
    /// Dynamic report template definition from 08/09 database schema.
    /// Maps to dbo.ReportTemplate.
    /// </summary>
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

        public List<ReportTemplateSectionModel> Sections { get; set; } = new List<ReportTemplateSectionModel>();
        public List<ReportTemplateFieldModel> Fields { get; set; } = new List<ReportTemplateFieldModel>();
        public List<ReportTemplateChartModel> Charts { get; set; } = new List<ReportTemplateChartModel>();
    }

    /// <summary>
    /// A section in a dynamic report template (e.g. CoverPage, ProcessDataLog, Alarms, etc.).
    /// Maps to dbo.ReportTemplateSection.
    /// </summary>
    public sealed class ReportTemplateSectionModel
    {
        public long Id { get; set; }
        public long ReportTemplateId { get; set; }
        public string SectionKey { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string SectionType { get; set; } = "ProcessDataLog";
        public int SortOrder { get; set; }
        public bool PageBreakBefore { get; set; }
        public bool ShowIfEmpty { get; set; } = true;
        public bool Visible { get; set; } = true;

        public List<ReportTemplateFieldModel> Fields { get; set; } = new List<ReportTemplateFieldModel>();
        public List<ReportTemplateChartModel> Charts { get; set; } = new List<ReportTemplateChartModel>();
    }

    /// <summary>
    /// Column/field definition for dynamic data tables in reports.
    /// Maps to dbo.ReportTemplateField.
    /// </summary>
    public sealed class ReportTemplateFieldModel
    {
        public long Id { get; set; }
        public long ReportTemplateId { get; set; }
        public long? ReportTemplateSectionId { get; set; }
        public string TableSource { get; set; } = "ProcessDataLog";
        public string SourceField { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public string Section { get; set; } = "ProcessDataLog";
        public int SortOrder { get; set; }
        public string DataType { get; set; } = "Number";
        public string FormatString { get; set; } = "0.0";
        public string? Units { get; set; }
        public bool Visible { get; set; } = true;
        public int Column { get; set; }
        public string Alignment { get; set; } = "Right";
        public string AggregationType { get; set; } = "Average";
    }

    /// <summary>
    /// Multi-series trend chart definition within dynamic template.
    /// Maps to dbo.ReportTemplateChart.
    /// </summary>
    public sealed class ReportTemplateChartModel
    {
        public long Id { get; set; }
        public long ReportTemplateId { get; set; }
        public long? ReportTemplateSectionId { get; set; }
        public string Title { get; set; } = string.Empty;
        public float Height { get; set; } = 450f;
        public int SortOrder { get; set; }
        public string? PrimaryAxisTitle { get; set; }
        public string? SecondaryAxisTitle { get; set; }
        public double? PrimaryAxisMin { get; set; }
        public double? PrimaryAxisMax { get; set; }
        public bool PageBreakBefore { get; set; } = true;
        public bool Visible { get; set; } = true;
        public string DataSource { get; set; } = "Auto"; // "Auto" | "DataLog" | "WinCcArchive" | "Sql"

        public List<ReportTemplateChartSeriesModel> Series { get; set; } = new List<ReportTemplateChartSeriesModel>();
    }

    /// <summary>
    /// Individual series for a trend chart in dynamic template.
    /// Maps to dbo.ReportTemplateChartSeries.
    /// </summary>
    public sealed class ReportTemplateChartSeriesModel
    {
        public long Id { get; set; }
        public long ReportTemplateChartId { get; set; }
        public string SourceTag { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string SeriesType { get; set; } = "Line";
        public string ColorHex { get; set; } = "#1976D2";
        public int LineWidth { get; set; } = 2;
        public bool UseSecondaryAxis { get; set; }
        public int SortOrder { get; set; }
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
}
