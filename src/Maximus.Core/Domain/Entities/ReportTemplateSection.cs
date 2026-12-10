namespace Maximus.Core.Domain.Entities;

/// <summary>
/// Defines a dynamic section within a ReportTemplate (e.g. Cover Page, Batch Header,
/// Process DataLog Table, Alarms, Audit Trail, Trend Charts, Signatures).
/// </summary>
public class ReportTemplateSection : EntityBase
{
    public long ReportTemplateId { get; set; }
    public ReportTemplate? ReportTemplate { get; set; }

    /// <summary>Unique section key within template, e.g. "Cover", "DataLog", "Alarms", "Signatures".</summary>
    public string SectionKey { get; set; } = string.Empty;

    /// <summary>Display heading for the section, e.g. "BATCH DATALOG", "BATCH ALARMS", "PROCESS PARAMETERS".</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>
    /// Section kind: CoverPage | HeaderIdentity | RecipeParameters | ProcessDataLog |
    /// Alarms | AuditTrail | TrendCharts | Signatures | CustomText.
    /// </summary>
    public string SectionType { get; set; } = "ProcessDataLog";

    /// <summary>Display order index within the generated report document.</summary>
    public int SortOrder { get; set; }

    /// <summary>Whether to force a page break before this section starts.</summary>
    public bool PageBreakBefore { get; set; }

    /// <summary>Whether to print title and "No data available" when the underlying source has zero rows.</summary>
    public bool ShowIfEmpty { get; set; } = true;

    /// <summary>Optional custom explanatory text or HTML banner printed above section content.</summary>
    public string? Description { get; set; }

    public bool Visible { get; set; } = true;

    /// <summary>Fields / columns belonging to this section.</summary>
    public List<ReportTemplateField> Fields { get; set; } = new();

    /// <summary>Charts belonging to this section (for TrendCharts section type).</summary>
    public List<ReportTemplateChart> Charts { get; set; } = new();
}
