using Maximus.Core.Enums;

namespace Maximus.Core.Abstractions;

/// <summary>Writes an attributable, tamper-evident audit record (21 CFR Part 11).</summary>
public interface IAuditService
{
    Task RecordAsync(AuditEntry entry, CancellationToken ct);
    Task<bool> VerifyChainAsync(CancellationToken ct);
}

public sealed record AuditEntry(
    string UserName, string Action, string? Reason,
    string? OldValue, string? NewValue, string? Comment,
    string? ElectronicSignature);

/// <summary>Generates batch reports directly from SQL (no WinCC).</summary>
public interface IReportService
{
    Task<BatchReportResult> GenerateAsync(BatchReportType type, string batchId, CancellationToken ct);
}

public sealed record BatchReportResult(BatchReportType Type, string BatchId, IReadOnlyDictionary<string, object?> Fields, bool Found);

/// <summary>
/// Custom Report Designer: CRUD for database-driven report layouts (ReportTemplate
/// + ReportTemplateField), plus rendering a template against a live batch via
/// IReportService. This is the "zero recompilation" report engine — designers add,
/// re-order, relabel or reformat fields through this service/API and the next
/// RenderAsync call reflects it, no code change or redeploy required.
/// </summary>
public interface IReportTemplateService
{
    Task<IReadOnlyList<ReportTemplateDto>> ListAsync(string? recipeType, CancellationToken ct);
    Task<ReportTemplateDto?> GetAsync(string templateKey, CancellationToken ct);
    Task<ReportTemplateDto> SaveAsync(ReportTemplateDto template, string modifiedBy, CancellationToken ct);
    Task<bool> DeleteAsync(string templateKey, CancellationToken ct);

    /// <summary>Renders the default (or explicitly keyed) template for a recipe type
    /// against a specific batch's live data.</summary>
    Task<RenderedReport> RenderAsync(BatchReportType type, string batchId, string? templateKey, CancellationToken ct);
}

public sealed record ReportTemplateFieldDto(
    string SourceField, string Label, string Section, int SortOrder,
    string DataType, string? FormatString, string? Units, bool Visible, int Column);

public sealed record ReportTemplateDto(
    string TemplateKey, string Name, string? Description, string RecipeType,
    int Revision, bool IsActive, bool IsDefault, string PageSize, string Orientation,
    IReadOnlyList<ReportTemplateFieldDto> Fields);

public sealed record RenderedReportSection(string Section, IReadOnlyList<RenderedReportField> Fields);
public sealed record RenderedReportField(string Label, string? Units, object? Value, string DisplayValue, int Column);
public sealed record RenderedReport(
    string TemplateKey, string TemplateName, int Revision, string BatchId, string RecipeType,
    bool Found, IReadOnlyList<RenderedReportSection> Sections);

/// <summary>Daily CSV logger (YYYYMMDD.csv).</summary>
public interface ICsvTagLogger
{
    Task WriteAsync(IReadOnlyList<Domain.TagReading> batch, CancellationToken ct);
}

/// <summary>Lightweight metrics facade (System.Diagnostics.Metrics).</summary>
public interface IMetrics
{
    void IncReadings(long n);
    void IncPersisted(long n);
    void IncStoreForward(long n);
    void IncDeadLetter(long n);
    void RecordQueueDepth(int depth);
    void RecordBatchLatency(double ms);
    void SetDeviceStatus(string deviceId, DeviceStatus status);
}
