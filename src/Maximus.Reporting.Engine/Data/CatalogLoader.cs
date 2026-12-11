using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Maximus.Reporting.Engine.Abstractions;
using Maximus.Reporting.Engine.Analytics;
using Maximus.Reporting.Engine.Configuration;
using Maximus.Reporting.Engine.Dashboards;
using Maximus.Reporting.Engine.Logbooks;
using Maximus.Reporting.Engine.Models;

namespace Maximus.Reporting.Engine.Data
{
    /// <summary>
    /// Loads DataSources, ReportDefinitions, DashboardDefinitions, and ReportTemplates from SQL
    /// (when present) and merges them cleanly with INI / JSON configuration overrides.
    /// </summary>
    public sealed class CatalogLoader
    {
        private readonly IDataSourceRegistry _registry;
        private readonly string _catalogDataSourceKey;

        public CatalogLoader(IDataSourceRegistry registry, string catalogDataSourceKey = "Maximus_Primary")
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _catalogDataSourceKey = catalogDataSourceKey;
        }

        public async Task<IReadOnlyList<ReportCatalogEntry>> LoadReportCatalogAsync(
            UnifiedReportingConfig config,
            CancellationToken ct = default)
        {
            var merged = new Dictionary<string, ReportCatalogEntry>(StringComparer.OrdinalIgnoreCase);

            foreach (var preset in LogbookPresetCatalog.GetCatalogEntries())
                merged[preset.ReportKey] = preset;

            foreach (var preset in EnergyOeePresetCatalog.GetCatalogEntries())
                merged[preset.ReportKey] = preset;

            if (_registry.TryGet(_catalogDataSourceKey, out var ds) && ds is { IsActive: true })
            {
                try
                {
                    const string sql = @"
IF OBJECT_ID('dbo.ReportDefinition', 'U') IS NOT NULL
    SELECT ReportKey, DisplayName, Category, Description, IconName, ScopeMode,
           ListDataSourceKey, ListQuerySql, GridColumnsJson, DataBindingsJson,
           DefaultTemplateKey, DefaultRepxName, SiteConfigurationId, AllowedRolesCsv,
           RequireESignature, ShowInWinCC, ShowInDesktop, ShowInWeb, SortOrder
    FROM dbo.ReportDefinition
    WHERE IsActive = 1
    ORDER BY SortOrder, DisplayName";

                    var res = await _registry.ExecuteAsync(new QueryExecutionRequest
                    {
                        DataSourceKey = _catalogDataSourceKey,
                        QueryText = sql
                    }, ct).ConfigureAwait(false);

                    foreach (DataRow row in res.Table.Rows)
                    {
                        var entry = MapReportDefinitionRow(row);
                        if (!string.IsNullOrWhiteSpace(entry.ReportKey))
                            merged[entry.ReportKey] = entry;
                    }
                }
                catch
                {
                    // Graceful offline/legacy fallback when DB isn't reachable or Migration 013 isn't applied yet
                }
            }

            // INI / JSON entries override or supplement SQL catalog
            if (config?.Reports != null)
            {
                foreach (var entry in config.Reports)
                {
                    if (!string.IsNullOrWhiteSpace(entry.ReportKey))
                        merged[entry.ReportKey] = entry;
                }
            }

            return merged.Values.OrderBy(r => r.SortOrder).ThenBy(r => r.DisplayName).ToList();
        }

        public async Task<IReadOnlyList<DashboardDefinition>> LoadDashboardsAsync(CancellationToken ct = default)
        {
            var list = new List<DashboardDefinition>();
            if (!_registry.TryGet(_catalogDataSourceKey, out var ds) || ds is not { IsActive: true })
                return list;

            try
            {
                const string sql = @"
IF OBJECT_ID('dbo.DashboardDefinition', 'U') IS NOT NULL
    SELECT DashboardKey, Title, Category, Description, RefreshIntervalSeconds, LayoutJson, IsDefault, IsActive
    FROM dbo.DashboardDefinition
    WHERE IsActive = 1
    ORDER BY IsDefault DESC, Title";

                var res = await _registry.ExecuteAsync(new QueryExecutionRequest
                {
                    DataSourceKey = _catalogDataSourceKey,
                    QueryText = sql
                }, ct).ConfigureAwait(false);

                foreach (DataRow row in res.Table.Rows)
                {
                    var key = Str(row, "DashboardKey") ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(key)) continue;

                    var dash = new DashboardDefinition
                    {
                        DashboardKey = key,
                        Title = Str(row, "Title") ?? key,
                        Category = Str(row, "Category") ?? "Operations",
                        Description = Str(row, "Description"),
                        RefreshIntervalSeconds = Int(row, "RefreshIntervalSeconds", 30),
                        IsDefault = Bool(row, "IsDefault", false),
                        IsActive = Bool(row, "IsActive", true)
                    };

                    var layoutJson = Str(row, "LayoutJson");
                    if (!string.IsNullOrWhiteSpace(layoutJson))
                    {
                        var widgets = JsonHelper.Deserialize<List<DashboardWidgetDefinition>>(layoutJson!);
                        if (widgets != null) dash.Widgets = widgets;
                    }

                    list.Add(dash);
                }
            }
            catch
            {
                // Graceful fallback
            }

            return list;
        }

        public async Task<ReportTemplateModel?> LoadTemplateAsync(
            string? templateKey,
            string? recipeType = null,
            CancellationToken ct = default)
        {
            if (!_registry.TryGet(_catalogDataSourceKey, out var ds) || ds is not { IsActive: true })
                return null;

            try
            {
                const string tplSql = @"
IF OBJECT_ID('dbo.ReportTemplate', 'U') IS NOT NULL
    SELECT TOP 1 Id, TemplateKey, Name, Description, RecipeType, EquipmentProfileId, SiteConfigurationId,
           Status, Revision, IsActive, IsDefault, PageSize, Orientation, RequireSignOff, ShowEmptySections
    FROM dbo.ReportTemplate
    WHERE IsActive = 1
      AND ((@templateKey IS NOT NULL AND TemplateKey = @templateKey)
           OR (@templateKey IS NULL AND @recipeType IS NOT NULL AND RecipeType = @recipeType)
           OR (@templateKey IS NULL AND IsDefault = 1))
    ORDER BY CASE WHEN @templateKey IS NOT NULL AND TemplateKey = @templateKey THEN 0
                  WHEN IsDefault = 1 THEN 1 ELSE 2 END, Revision DESC";

                var tplRes = await _registry.ExecuteAsync(new QueryExecutionRequest
                {
                    DataSourceKey = _catalogDataSourceKey,
                    QueryText = tplSql,
                    Parameters = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["templateKey"] = string.IsNullOrWhiteSpace(templateKey) ? null : templateKey!.Trim(),
                        ["recipeType"] = string.IsNullOrWhiteSpace(recipeType) ? null : recipeType!.Trim()
                    }
                }, ct).ConfigureAwait(false);

                if (tplRes.Table.Rows.Count == 0) return null;
                var tr = tplRes.Table.Rows[0];
                var templateId = Long(tr, "Id", 0);

                var model = new ReportTemplateModel
                {
                    Id = templateId,
                    TemplateKey = Str(tr, "TemplateKey") ?? string.Empty,
                    Name = Str(tr, "Name") ?? string.Empty,
                    Description = Str(tr, "Description"),
                    RecipeType = Str(tr, "RecipeType") ?? "Production",
                    EquipmentProfileId = NullableLong(tr, "EquipmentProfileId"),
                    SiteConfigurationId = NullableLong(tr, "SiteConfigurationId"),
                    Status = Str(tr, "Status") ?? "Approved",
                    Revision = Int(tr, "Revision", 1),
                    IsActive = Bool(tr, "IsActive", true),
                    IsDefault = Bool(tr, "IsDefault", false),
                    PageSize = Str(tr, "PageSize") ?? "A4",
                    Orientation = Str(tr, "Orientation") ?? "Portrait",
                    RequireSignOff = Bool(tr, "RequireSignOff", true),
                    ShowEmptySections = Bool(tr, "ShowEmptySections", true)
                };

                await LoadTemplateChildrenAsync(model, ct).ConfigureAwait(false);
                return model;
            }
            catch
            {
                return null;
            }
        }

        private async Task LoadTemplateChildrenAsync(ReportTemplateModel model, CancellationToken ct)
        {
            var p = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase) { ["tid"] = model.Id };

            const string secSql = @"
IF OBJECT_ID('dbo.ReportTemplateSection', 'U') IS NOT NULL
    SELECT * FROM dbo.ReportTemplateSection WHERE ReportTemplateId = @tid ORDER BY SortOrder, Id";
            var secRes = await _registry.ExecuteAsync(new QueryExecutionRequest
            {
                DataSourceKey = _catalogDataSourceKey,
                QueryText = secSql,
                Parameters = p
            }, ct).ConfigureAwait(false);

            var secById = new Dictionary<long, ReportTemplateSectionModel>();
            foreach (DataRow r in secRes.Table.Rows)
            {
                var sec = new ReportTemplateSectionModel
                {
                    Id = Long(r, "Id", 0),
                    ReportTemplateId = model.Id,
                    SectionKey = Str(r, "SectionKey") ?? string.Empty,
                    Title = Str(r, "Title") ?? string.Empty,
                    SectionType = Str(r, "SectionType") ?? "DataTable",
                    DataSourceKey = Str(r, "DataSourceKey"),
                    QuerySql = Str(r, "QuerySql"),
                    SectionConfigJson = Str(r, "SectionConfigJson"),
                    Description = Str(r, "Description"),
                    SortOrder = Int(r, "SortOrder", 0),
                    PageBreakBefore = Bool(r, "PageBreakBefore", false),
                    ShowIfEmpty = Bool(r, "ShowIfEmpty", true),
                    Visible = Bool(r, "Visible", true)
                };
                sec.TableSource = sec.SectionKey;
                model.Sections.Add(sec);
                secById[sec.Id] = sec;
            }

            const string fldSql = @"
IF OBJECT_ID('dbo.ReportTemplateField', 'U') IS NOT NULL
    SELECT * FROM dbo.ReportTemplateField WHERE ReportTemplateId = @tid ORDER BY SortOrder, Id";
            var fldRes = await _registry.ExecuteAsync(new QueryExecutionRequest
            {
                DataSourceKey = _catalogDataSourceKey,
                QueryText = fldSql,
                Parameters = p
            }, ct).ConfigureAwait(false);

            foreach (DataRow r in fldRes.Table.Rows)
            {
                var field = new ReportTemplateFieldModel
                {
                    Id = Long(r, "Id", 0),
                    ReportTemplateId = model.Id,
                    ReportTemplateSectionId = NullableLong(r, "ReportTemplateSectionId"),
                    TableSource = Str(r, "TableSource") ?? "DataLog",
                    SourceField = Str(r, "SourceField") ?? string.Empty,
                    Label = Str(r, "Label") ?? string.Empty,
                    Section = Str(r, "Section") ?? "Body",
                    Location = Str(r, "Location") ?? "Body",
                    SortOrder = Int(r, "SortOrder", 0),
                    DataType = Str(r, "DataType") ?? "Text",
                    FormatString = Str(r, "FormatString"),
                    Units = Str(r, "Units"),
                    Visible = Bool(r, "Visible", true),
                    Column = Int(r, "Column", 1),
                    WidthPercentage = Float(r, "WidthPercentage", 100f),
                    Alignment = Str(r, "Alignment") ?? "Left",
                    AggregationType = Str(r, "AggregationType") ?? "None",
                    OutOfSpecRule = Str(r, "OutOfSpecRule"),
                    ExpressionFormula = Str(r, "ExpressionFormula")
                };

                model.Fields.Add(field);
                if (field.ReportTemplateSectionId.HasValue && secById.TryGetValue(field.ReportTemplateSectionId.Value, out var parentSec))
                {
                    parentSec.Fields.Add(field);
                    if (string.IsNullOrWhiteSpace(parentSec.TableSource) && !string.IsNullOrWhiteSpace(field.TableSource))
                        parentSec.TableSource = field.TableSource;
                }
            }
        }

        private static ReportCatalogEntry MapReportDefinitionRow(DataRow row)
        {
            var scopeRaw = Str(row, "ScopeMode") ?? "BatchScoped";
            if (!Enum.TryParse<ReportScopeMode>(scopeRaw, ignoreCase: true, out var scopeMode))
                scopeMode = ReportScopeMode.BatchScoped;

            var entry = new ReportCatalogEntry
            {
                ReportKey = Str(row, "ReportKey") ?? string.Empty,
                DisplayName = Str(row, "DisplayName") ?? string.Empty,
                Category = Str(row, "Category") ?? "Batch",
                Description = Str(row, "Description"),
                IconName = Str(row, "IconName"),
                ScopeMode = scopeMode,
                ListDataSourceKey = Str(row, "ListDataSourceKey") ?? "Maximus_Primary",
                ListQuerySql = Str(row, "ListQuerySql"),
                DefaultTemplateKey = Str(row, "DefaultTemplateKey"),
                DefaultRepxName = Str(row, "DefaultRepxName"),
                SiteConfigurationId = NullableLong(row, "SiteConfigurationId"),
                AllowedRolesCsv = Str(row, "AllowedRolesCsv"),
                RequireESignature = Bool(row, "RequireESignature", false),
                ShowInWinCC = Bool(row, "ShowInWinCC", true),
                ShowInDesktop = Bool(row, "ShowInDesktop", true),
                ShowInWeb = Bool(row, "ShowInWeb", true),
                SortOrder = Int(row, "SortOrder", 0)
            };

            var gridJson = Str(row, "GridColumnsJson");
            if (!string.IsNullOrWhiteSpace(gridJson))
            {
                var cols = JsonHelper.Deserialize<List<ReportGridColumnDef>>(gridJson!);
                if (cols != null) entry.GridColumns = cols;
            }

            var bindingsJson = Str(row, "DataBindingsJson");
            if (!string.IsNullOrWhiteSpace(bindingsJson))
            {
                var bindings = JsonHelper.Deserialize<List<ReportDataBindingDef>>(bindingsJson!);
                if (bindings != null) entry.DataBindings = bindings;
            }

            return entry;
        }

        private static string? Str(DataRow r, string col) =>
            r.Table.Columns.Contains(col) && r[col] != DBNull.Value ? r[col]?.ToString() : null;

        private static int Int(DataRow r, string col, int fallback) =>
            r.Table.Columns.Contains(col) && r[col] != DBNull.Value && int.TryParse(r[col]?.ToString(), out var v) ? v : fallback;

        private static long Long(DataRow r, string col, long fallback) =>
            r.Table.Columns.Contains(col) && r[col] != DBNull.Value && long.TryParse(r[col]?.ToString(), out var v) ? v : fallback;

        private static long? NullableLong(DataRow r, string col) =>
            r.Table.Columns.Contains(col) && r[col] != DBNull.Value && long.TryParse(r[col]?.ToString(), out var v) ? v : null;

        private static float Float(DataRow r, string col, float fallback) =>
            r.Table.Columns.Contains(col) && r[col] != DBNull.Value && float.TryParse(r[col]?.ToString(), out var v) ? v : fallback;

        private static bool Bool(DataRow r, string col, bool fallback) =>
            r.Table.Columns.Contains(col) && r[col] != DBNull.Value && bool.TryParse(r[col]?.ToString(), out var v) ? v : fallback;
    }
}
