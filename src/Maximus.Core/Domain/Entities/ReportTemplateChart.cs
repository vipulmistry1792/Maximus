namespace Maximus.Core.Domain.Entities;

/// <summary>
/// Defines a dynamic trend chart embedded in a report section. Enables arbitrary analog
/// and digital telemetry tags to be plotted without writing compiled C# code.
/// </summary>
public class ReportTemplateChart : EntityBase
{
    public long ReportTemplateId { get; set; }
    public ReportTemplate? ReportTemplate { get; set; }

    public long? ReportTemplateSectionId { get; set; }
    public ReportTemplateSection? ReportTemplateSection { get; set; }

    /// <summary>Chart heading, e.g. "MAIN COMPRESSION FORCE & TURRET SPEED TRENDS".</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Chart height in report units (1/100 inch). Default 600f (6 inches).</summary>
    public float Height { get; set; } = 600f;

    /// <summary>Order within the charts section.</summary>
    public int SortOrder { get; set; }

    /// <summary>Y-Axis caption / primary units, e.g. "Force (kN)", "Temperature (°C)".</summary>
    public string? PrimaryAxisTitle { get; set; }

    /// <summary>Optional secondary Y-axis title, e.g. "Speed (RPM)", "Airflow (CFM)".</summary>
    public string? SecondaryAxisTitle { get; set; }

    /// <summary>Optional fixed minimum value for primary Y-axis (auto-scaled if null).</summary>
    public double? PrimaryAxisMin { get; set; }

    /// <summary>Optional fixed maximum value for primary Y-axis (auto-scaled if null).</summary>
    public double? PrimaryAxisMax { get; set; }

    public bool PageBreakBefore { get; set; } = true;

    public bool Visible { get; set; } = true;

    /// <summary>Telemetry source: Auto | DataLog | WinCcArchive | Sql.</summary>
    public string DataSource { get; set; } = "Auto";

    /// <summary>Plotted telemetry series.</summary>
    public List<ReportTemplateChartSeries> Series { get; set; } = new();
}

/// <summary>
/// A single plotted line/spline/step series on a dynamic chart.
/// </summary>
public class ReportTemplateChartSeries : EntityBase
{
    public long ReportTemplateChartId { get; set; }
    public ReportTemplateChart? ReportTemplateChart { get; set; }

    /// <summary>Source column or tag identifier, e.g. "ROLLS_FORCE", "MainCompressionForce".</summary>
    public string SourceTag { get; set; } = string.Empty;

    /// <summary>Legend display title, e.g. "Main Compression Force (kN)".</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Series plot kind: Line | Spline | StepLine | Area.</summary>
    public string SeriesType { get; set; } = "Line";

    /// <summary>Hex color code, e.g. "#1976D2", "#D32F2F", "#388E3C".</summary>
    public string ColorHex { get; set; } = "#1976D2";

    /// <summary>Line thickness in pixels (default 2).</summary>
    public int LineWidth { get; set; } = 2;

    /// <summary>Whether to bind to secondary (right) Y-axis.</summary>
    public bool UseSecondaryAxis { get; set; }

    /// <summary>Optional upper threshold limit tag or constant to draw as horizontal reference line.</summary>
    public double? HighLimit { get; set; }

    /// <summary>Optional lower threshold limit tag or constant to draw as horizontal reference line.</summary>
    public double? LowLimit { get; set; }

    public int SortOrder { get; set; }
}
