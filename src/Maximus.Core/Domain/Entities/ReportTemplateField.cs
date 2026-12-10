namespace Maximus.Core.Domain.Entities;

/// <summary>
/// A single designed field on a ReportTemplate: maps a source data key (as produced
/// by IReportService.GenerateAsync — "BatchId", "StartTime", a Summaries[] row, a
/// dynamic tag key, or a column in DataLog) to a display label, position, section and format string.
/// </summary>
public class ReportTemplateField : EntityBase
{
    public long ReportTemplateId { get; set; }
    public ReportTemplate? ReportTemplate { get; set; }

    public long? ReportTemplateSectionId { get; set; }
    public ReportTemplateSection? ReportTemplateSection { get; set; }

    /// <summary>Source table: BatchHeader | ProcessDataLog | RecipeParameters | Alarms | AuditTrail | Custom.</summary>
    public string TableSource { get; set; } = "ProcessDataLog";

    /// <summary>Key into the data dictionary or column name in the source table (e.g. "ROLLS_FORCE", "HFS_CURRENT", "BatchId").</summary>
    public string SourceField { get; set; } = string.Empty;

    public string Label { get; set; } = string.Empty;

    /// <summary>Header | BatchInfo | ProcessSummary | ProcessDataLog | Signatures | Footer — grouping for layout.</summary>
    public string Section { get; set; } = "Header";

    public int SortOrder { get; set; }

    /// <summary>Text | Number | DateTime | Bool | Table.</summary>
    public string DataType { get; set; } = "Text";

    /// <summary>.NET format string applied at render time, e.g. "0.00", "dd/MM/yyyy HH:mm:ss".</summary>
    public string? FormatString { get; set; }

    public string? Units { get; set; }

    public bool Visible { get; set; } = true;

    /// <summary>1-based column position for multi-column layouts within a section.</summary>
    public int Column { get; set; } = 1;

    /// <summary>Column width percentage or relative weight for dynamic table layout (default 100).</summary>
    public float WidthPercentage { get; set; } = 100f;

    /// <summary>Text alignment: Left | Center | Right.</summary>
    public string Alignment { get; set; } = "Left";

    /// <summary>Aggregation for summary rows: None | Min | Max | Average | First | Last | Delta.</summary>
    public string AggregationType { get; set; } = "None";

    /// <summary>Optional out-of-spec rule or min/max limit formula for alert highlighting.</summary>
    public string? OutOfSpecRule { get; set; }
}
