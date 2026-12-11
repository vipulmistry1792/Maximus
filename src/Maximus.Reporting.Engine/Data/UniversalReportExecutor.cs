using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Maximus.Reporting.Engine.Abstractions;
using Maximus.Reporting.Engine.Configuration;
using Maximus.Reporting.Engine.Models;

namespace Maximus.Reporting.Engine.Data
{
    public sealed class BrowserListResult
    {
        public ReportCatalogEntry Report { get; set; } = new();
        public DataTable Rows { get; set; } = new DataTable();
        public long ElapsedMs { get; set; }
        public bool UsedFailover { get; set; }
    }

    /// <summary>
    /// Executes dynamic report browser lists and full cross-datasource report payloads
    /// (combining ReportDefinition bindings, ReportTemplateSection queries, and [CustomQueries]).
    /// </summary>
    public sealed class UniversalReportExecutor
    {
        private readonly UnifiedReportingConfig _config;
        private readonly IDataSourceRegistry _registry;
        private readonly CatalogLoader _catalogLoader;

        public UniversalReportExecutor(
            UnifiedReportingConfig config,
            IDataSourceRegistry registry,
            CatalogLoader? catalogLoader = null)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _catalogLoader = catalogLoader ?? new CatalogLoader(registry);
        }

        public async Task<BrowserListResult> QueryListAsync(
            string reportKey,
            IDictionary<string, object?>? parameters = null,
            CancellationToken ct = default)
        {
            var catalog = await _catalogLoader.LoadReportCatalogAsync(_config, ct).ConfigureAwait(false);
            var report = catalog.FirstOrDefault(r => r.ReportKey.Equals(reportKey, StringComparison.OrdinalIgnoreCase))
                         ?? throw new KeyNotFoundException($"Report '{reportKey}' not found in catalog.");

            if (string.IsNullOrWhiteSpace(report.ListQuerySql))
            {
                return new BrowserListResult { Report = report, Rows = new DataTable(report.ReportKey) };
            }

            var res = await _registry.ExecuteAsync(new QueryExecutionRequest
            {
                DataSourceKey = report.ListDataSourceKey,
                QueryText = report.ListQuerySql!,
                Parameters = CloneParams(parameters)
            }, ct).ConfigureAwait(false);

            return new BrowserListResult
            {
                Report = report,
                Rows = res.Table,
                ElapsedMs = res.ElapsedMs,
                UsedFailover = res.UsedFailover
            };
        }

        public async Task<UniversalReportPayload> LoadPayloadAsync(
            string reportKey,
            IDictionary<string, object?>? parameters = null,
            string? templateKeyOverride = null,
            string? printedBy = null,
            CancellationToken ct = default)
        {
            var catalog = await _catalogLoader.LoadReportCatalogAsync(_config, ct).ConfigureAwait(false);
            var report = catalog.FirstOrDefault(r => r.ReportKey.Equals(reportKey, StringComparison.OrdinalIgnoreCase));

            var p = CloneParams(parameters);
            if (!p.ContainsKey("machine") && !string.IsNullOrWhiteSpace(_config.MachineCode))
                p["machine"] = _config.MachineCode;

            var payload = new UniversalReportPayload
            {
                ReportKey = report?.ReportKey ?? reportKey,
                DisplayTitle = report?.DisplayName ?? reportKey,
                TemplateKey = templateKeyOverride ?? report?.DefaultTemplateKey ?? string.Empty,
                BatchId = GetString(p, "batchId") ?? string.Empty,
                LotNo = GetString(p, "lotNo"),
                Machine = GetString(p, "machine") ?? _config.MachineCode,
                PrintedBy = string.IsNullOrWhiteSpace(printedBy) ? Environment.UserName : printedBy,
                PrintedOn = DateTime.Now
            };

            if (!string.IsNullOrWhiteSpace(payload.TemplateKey))
                payload.Template = await _catalogLoader.LoadTemplateAsync(payload.TemplateKey, null, ct).ConfigureAwait(false);

            // Collect ordered bindings:
            // 1) ReportDefinition.DataBindings
            // 2) ReportTemplateSection.QuerySql
            // 3) UnifiedReportingConfig.CustomQueries (INI/JSON overrides)
            var bindings = new Dictionary<string, ReportDataBindingDef>(StringComparer.OrdinalIgnoreCase);

            if (report?.DataBindings != null)
            {
                foreach (var b in report.DataBindings)
                    if (!string.IsNullOrWhiteSpace(b.DatasetKey) && !string.IsNullOrWhiteSpace(b.QuerySql))
                        bindings[b.DatasetKey] = b;
            }

            if (payload.Template?.Sections != null)
            {
                foreach (var sec in payload.Template.Sections.Where(s => s.Visible && !string.IsNullOrWhiteSpace(s.QuerySql)))
                {
                    var tableKey = string.IsNullOrWhiteSpace(sec.TableSource) ? sec.SectionKey : sec.TableSource;
                    bindings[tableKey] = new ReportDataBindingDef
                    {
                        DatasetKey = tableKey,
                        DataSourceKey = string.IsNullOrWhiteSpace(sec.DataSourceKey) ? "Maximus_Primary" : sec.DataSourceKey!,
                        QuerySql = sec.QuerySql!,
                        IsRequired = false
                    };
                }
            }

            if (_config.CustomQueries != null)
            {
                foreach (var kv in _config.CustomQueries)
                {
                    if (!string.IsNullOrWhiteSpace(kv.Value.QuerySql))
                    {
                        bindings[kv.Key] = new ReportDataBindingDef
                        {
                            DatasetKey = kv.Key,
                            DataSourceKey = string.IsNullOrWhiteSpace(kv.Value.DataSourceKey) ? "Maximus_Primary" : kv.Value.DataSourceKey,
                            QuerySql = kv.Value.QuerySql,
                            IsRequired = kv.Value.IsRequired
                        };
                    }
                }
            }

            // Execute all bindings across their configured DataSources
            foreach (var binding in bindings.Values)
            {
                var dsKey = string.IsNullOrWhiteSpace(binding.DataSourceKey) ? "Maximus_Primary" : binding.DataSourceKey;
                try
                {
                    var res = await _registry.ExecuteAsync(new QueryExecutionRequest
                    {
                        DataSourceKey = dsKey,
                        QueryText = binding.QuerySql,
                        Parameters = CloneParams(p)
                    }, ct).ConfigureAwait(false);

                    res.Table.TableName = binding.DatasetKey;
                    payload.DynamicTables[binding.DatasetKey] = res.Table;
                    payload.Diagnostics.Add(new TableExecutionDiagnostic
                    {
                        TableKey = binding.DatasetKey,
                        DataSourceKey = dsKey,
                        RowCount = res.RowCount,
                        ElapsedMs = res.ElapsedMs,
                        UsedFailover = res.UsedFailover
                    });

                    // Populate payload.Raw if this is the Header / BatchHeader dataset
                    if ((binding.DatasetKey.Equals("BatchHeader", StringComparison.OrdinalIgnoreCase) ||
                         binding.DatasetKey.Equals("Header", StringComparison.OrdinalIgnoreCase)) &&
                        res.Table.Rows.Count > 0)
                    {
                        PopulateHeaderFromRow(payload, res.Table.Rows[0]);
                    }
                }
                catch (Exception ex)
                {
                    payload.Diagnostics.Add(new TableExecutionDiagnostic
                    {
                        TableKey = binding.DatasetKey,
                        DataSourceKey = dsKey,
                        Error = ex.Message
                    });

                    if (binding.IsRequired)
                        throw;
                }
            }

            return payload;
        }

        private static void PopulateHeaderFromRow(UniversalReportPayload payload, DataRow row)
        {
            foreach (DataColumn col in row.Table.Columns)
            {
                var val = row[col] == DBNull.Value ? null : row[col];
                payload.Raw[col.ColumnName] = val;
            }

            if (TryGetRaw(payload.Raw, out var batchId, "Batch_ID", "BatchId", "Batch_Number"))
                payload.BatchId = batchId?.ToString() ?? payload.BatchId;
            if (TryGetRaw(payload.Raw, out var lotNo, "LotNo", "Lot_No"))
                payload.LotNo = lotNo?.ToString() ?? payload.LotNo;
            if (TryGetRaw(payload.Raw, out var machine, "Machine", "EquipmentCode"))
                payload.Machine = machine?.ToString() ?? payload.Machine;
            if (TryGetRaw(payload.Raw, out var recipe, "Recipe_Name", "RecipeType"))
                payload.RecipeType = recipe?.ToString() ?? payload.RecipeType;
            if (TryGetRaw(payload.Raw, out var chk, "Checked_By", "CheckedBy"))
                payload.CheckedBy = chk?.ToString();
            if (TryGetRaw(payload.Raw, out var app, "Approved_By", "ApprovedBy"))
                payload.ApprovedBy = app?.ToString();
        }

        private static bool TryGetRaw(IDictionary<string, object?> raw, out object? value, params string[] keys)
        {
            foreach (var k in keys)
            {
                if (raw.TryGetValue(k, out value) && value != null)
                    return true;
            }
            value = null;
            return false;
        }

        private static Dictionary<string, object?> CloneParams(IDictionary<string, object?>? parameters) =>
            parameters != null
                ? new Dictionary<string, object?>(parameters, StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

        private static string? GetString(IDictionary<string, object?> p, string key) =>
            p.TryGetValue(key, out var v) ? v?.ToString() : null;
    }
}
