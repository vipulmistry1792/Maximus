using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Maximus.Core.Abstractions;
using Maximus.Core.Domain.Entities;
using Maximus.Core.Enums;
using Maximus.Infrastructure.Sql.Context;

namespace Maximus.Infrastructure.Sql.Reporting;

/// <summary>
/// Custom Report Designer engine. Owns CRUD for ReportTemplate/ReportTemplateField
/// (the database-driven layout) and renders a template against a live batch by
/// delegating data acquisition to IReportService and mapping each designed field's
/// SourceField onto the resulting field dictionary — the same "zero recompilation"
/// approach used for DynamicFormSystem: change the layout in the DB, not the code.
///
/// SourceField conventions:
///   "BatchId" | "RecipeType" | "RecipeName" | "StartTime" | "EndTime" |
///   "CheckedBy" | "ApprovedBy" | "LotNo" | "ChargeNo" | "ExecStatus" | "AlarmStatus"
///     -> looked up directly in BatchReportResult.Fields
///   "Summary.&lt;Device&gt;.&lt;Min|Max|Avg|Units|Mode&gt;"
///     -> looked up in the Summaries[] collection for the matching Device
/// </summary>
public sealed class ReportTemplateService : IReportTemplateService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IReportService _reportService;

    public ReportTemplateService(IServiceScopeFactory scopeFactory, IReportService reportService)
    {
        _scopeFactory = scopeFactory;
        _reportService = reportService;
    }

    public async Task<IReadOnlyList<ReportTemplateDto>> ListAsync(string? recipeType, CancellationToken ct)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<CcsDbContext>();

        var query = ctx.ReportTemplate.Include(t => t.Fields).AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(recipeType))
            query = query.Where(t => t.RecipeType == recipeType);

        var templates = await query.OrderBy(t => t.RecipeType).ThenBy(t => t.Name).ToListAsync(ct);
        return templates.Select(ToDto).ToList();
    }

    public async Task<ReportTemplateDto?> GetAsync(string templateKey, CancellationToken ct)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<CcsDbContext>();

        var template = await ctx.ReportTemplate.Include(t => t.Fields)
            .AsNoTracking()
            .Where(t => t.TemplateKey == templateKey && t.IsActive)
            .OrderByDescending(t => t.Revision)
            .FirstOrDefaultAsync(ct);

        return template is null ? null : ToDto(template);
    }

    public async Task<ReportTemplateDto> SaveAsync(ReportTemplateDto dto, string modifiedBy, CancellationToken ct)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<CcsDbContext>();

        var existing = await ctx.ReportTemplate.Include(t => t.Fields)
            .FirstOrDefaultAsync(t => t.TemplateKey == dto.TemplateKey, ct);

        if (existing is null)
        {
            existing = new ReportTemplate { TemplateKey = dto.TemplateKey, Revision = 1 };
            ctx.ReportTemplate.Add(existing);
        }
        else
        {
            existing.Revision += 1;                       // every save is a new auditable revision
            ctx.ReportTemplateField.RemoveRange(existing.Fields);
            existing.Fields.Clear();
        }

        existing.Name = dto.Name;
        existing.Description = dto.Description;
        existing.RecipeType = dto.RecipeType;
        existing.IsActive = dto.IsActive;
        existing.IsDefault = dto.IsDefault;
        existing.PageSize = dto.PageSize;
        existing.Orientation = dto.Orientation;
        existing.ModifiedBy = modifiedBy;
        existing.ModifiedAtUtc = DateTimeOffset.UtcNow;

        if (dto.IsDefault)
        {
            // Only one default template per recipe type — demote any others.
            var others = await ctx.ReportTemplate
                .Where(t => t.RecipeType == dto.RecipeType && t.TemplateKey != dto.TemplateKey && t.IsDefault)
                .ToListAsync(ct);
            foreach (var o in others) o.IsDefault = false;
        }

        foreach (var f in dto.Fields)
        {
            existing.Fields.Add(new ReportTemplateField
            {
                SourceField = f.SourceField,
                Label = f.Label,
                Section = f.Section,
                SortOrder = f.SortOrder,
                DataType = f.DataType,
                FormatString = f.FormatString,
                Units = f.Units,
                Visible = f.Visible,
                Column = f.Column
            });
        }

        await ctx.SaveChangesAsync(ct);
        return ToDto(existing);
    }

    public async Task<bool> DeleteAsync(string templateKey, CancellationToken ct)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<CcsDbContext>();

        var rows = await ctx.ReportTemplate.Where(t => t.TemplateKey == templateKey).ToListAsync(ct);
        if (rows.Count == 0) return false;

        ctx.ReportTemplate.RemoveRange(rows);
        await ctx.SaveChangesAsync(ct);
        return true;
    }

    public async Task<RenderedReport> RenderAsync(BatchReportType type, string batchId, string? templateKey, CancellationToken ct)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<CcsDbContext>();

        var recipeType = type.ToString();
        var templateQuery = ctx.ReportTemplate.Include(t => t.Fields).AsNoTracking()
            .Where(t => t.RecipeType == recipeType && t.IsActive);

        var template = templateKey is null
            ? await templateQuery.Where(t => t.IsDefault).OrderByDescending(t => t.Revision).FirstOrDefaultAsync(ct)
              ?? await templateQuery.OrderByDescending(t => t.Revision).FirstOrDefaultAsync(ct)
            : await templateQuery.Where(t => t.TemplateKey == templateKey)
                .OrderByDescending(t => t.Revision).FirstOrDefaultAsync(ct);

        if (template is null)
            return new RenderedReport(templateKey ?? "(none)", "(no template configured)", 0, batchId, recipeType, false,
                Array.Empty<RenderedReportSection>());

        var data = await _reportService.GenerateAsync(type, batchId, ct);

        var sections = template.Fields
            .Where(f => f.Visible)
            .OrderBy(f => f.SortOrder)
            .GroupBy(f => f.Section)
            .Select(g => new RenderedReportSection(
                g.Key,
                g.Select(f => Resolve(f, data)).ToList()))
            .ToList();

        return new RenderedReport(template.TemplateKey, template.Name, template.Revision, batchId, recipeType, data.Found, sections);
    }

    private static RenderedReportField Resolve(ReportTemplateField f, BatchReportResult data)
    {
        object? value = null;

        if (f.SourceField.StartsWith("Summary.", StringComparison.OrdinalIgnoreCase)
            && data.Fields.TryGetValue("Summaries", out var summariesObj)
            && summariesObj is IEnumerable<IDictionary<string, object?>> summaries)
        {
            var parts = f.SourceField.Split('.', 3);
            if (parts.Length == 3)
            {
                var device = parts[1];
                var metric = parts[2];
                var row = summaries.FirstOrDefault(s =>
                    string.Equals(s.TryGetValue("Device", out var d) ? d?.ToString() : null, device, StringComparison.OrdinalIgnoreCase));
                if (row is not null && row.TryGetValue(metric, out var metricVal))
                    value = metricVal;
            }
        }
        else
        {
            data.Fields.TryGetValue(f.SourceField, out value);
        }

        var display = Format(value, f.DataType, f.FormatString);
        return new RenderedReportField(f.Label, f.Units, value, display, f.Column);
    }

    private static string Format(object? value, string dataType, string? formatString)
    {
        if (value is null) return string.Empty;
        try
        {
            return (dataType, value) switch
            {
                ("DateTime", DateTimeOffset dto) => dto.ToString(formatString ?? "dd/MM/yyyy HH:mm:ss"),
                ("Number", IFormattable num) => num.ToString(formatString ?? "0.###", null),
                ("Bool", bool b) => b ? "Yes" : "No",
                _ => value.ToString() ?? string.Empty
            };
        }
        catch
        {
            return value.ToString() ?? string.Empty;   // never let a bad format string break a report
        }
    }

    private static ReportTemplateDto ToDto(ReportTemplate t) => new(
        t.TemplateKey, t.Name, t.Description, t.RecipeType, t.Revision, t.IsActive, t.IsDefault,
        t.PageSize, t.Orientation,
        t.Fields.OrderBy(f => f.SortOrder)
            .Select(f => new ReportTemplateFieldDto(
                f.SourceField, f.Label, f.Section, f.SortOrder, f.DataType, f.FormatString, f.Units, f.Visible, f.Column))
            .ToList());
}
