using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Maximus.Reporting.Engine.Abstractions;
using Maximus.Reporting.Engine.Configuration;
using Maximus.Reporting.Engine.Dashboards;
using Maximus.Reporting.Engine.Data;
using Maximus.Reporting.Engine.Data.Providers;
using Xunit;

namespace Maximus.Reporting.Tests;

public sealed class Phase2CatalogAndDataSetTests
{
    private sealed class InMemoryQueryProvider : IDataSourceProvider
    {
        private readonly Func<DataSourceDefinition, QueryExecutionRequest, DataTable> _handler;

        public InMemoryQueryProvider(Func<DataSourceDefinition, QueryExecutionRequest, DataTable> handler)
        {
            _handler = handler;
        }

        public bool CanHandle(DataSourceProviderType providerType) => providerType == DataSourceProviderType.SqlServer;

        public Task<DataSourceHealthResult> TestConnectionAsync(DataSourceDefinition source, CancellationToken ct = default) =>
            Task.FromResult(new DataSourceHealthResult { DataSourceKey = source.DataSourceKey, IsHealthy = true });

        public Task<QueryExecutionResult> ExecuteQueryAsync(DataSourceDefinition source, QueryExecutionRequest request, CancellationToken ct = default)
        {
            var dt = _handler(source, request);
            return Task.FromResult(new QueryExecutionResult { DataSourceKey = source.DataSourceKey, Table = dt, ElapsedMs = 2 });
        }

        public Task<IReadOnlyList<SchemaTableInfo>> DiscoverTablesAsync(DataSourceDefinition source, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<SchemaTableInfo>>(Array.Empty<SchemaTableInfo>());

        public Task<IReadOnlyList<SchemaColumnInfo>> DiscoverColumnsAsync(DataSourceDefinition source, string tableName, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<SchemaColumnInfo>>(Array.Empty<SchemaColumnInfo>());
    }

    [Fact]
    public async Task UniversalReportExecutor_CombinesMultipleDataSourcesAndBuildsXsd()
    {
        var csvDir = Path.Combine(Path.GetTempPath(), "maximus_p2_csv_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(csvDir);
        var xsdPath = Path.Combine(csvDir, "UniversalSchema.xsd");

        try
        {
            File.WriteAllText(Path.Combine(csvDir, "lab_B101.csv"), "TestName,Result,Status\nMoisture,1.4%,Pass\n");

            var provider = new InMemoryQueryProvider((ds, req) =>
            {
                var dt = new DataTable();
                if (req.QueryText.Contains("Batch_Summary"))
                {
                    dt.Columns.Add("Batch_ID");
                    dt.Columns.Add("LotNo");
                    dt.Columns.Add("Machine");
                    dt.Columns.Add("Product_Name");
                    dt.Rows.Add("B101", "L-9", "BLENDER-01", "Paracetamol");
                }
                else if (req.QueryText.Contains("Blender_Stages"))
                {
                    dt.Columns.Add("StageName");
                    dt.Columns.Add("SetSpeed", typeof(int));
                    dt.Rows.Add("Blending", 15);
                }
                else if (req.QueryText.Contains("EmptyTable"))
                {
                    dt.Columns.Add("Note");
                }
                return dt;
            });

            var registry = new DataSourceRegistry(new IDataSourceProvider[] { provider, new CsvFolderDataSourceProvider() });
            registry.Register(new DataSourceDefinition { DataSourceKey = "Maximus_Primary", ProviderType = DataSourceProviderType.SqlServer });
            registry.Register(new DataSourceDefinition { DataSourceKey = "LIMS_CSV", ProviderType = DataSourceProviderType.CsvFolder, ConnectionString = csvDir });

            var config = new UnifiedReportingConfig();
            config.Reports.Add(new ReportCatalogEntry
            {
                ReportKey = "BLENDER_BMR",
                DisplayName = "Blender BMR",
                DataBindings = new List<ReportDataBindingDef>
                {
                    new() { DatasetKey = "BatchHeader", DataSourceKey = "Maximus_Primary", QuerySql = "SELECT * FROM Batch_Summary" },
                    new() { DatasetKey = "LabQC", DataSourceKey = "LIMS_CSV", QuerySql = "lab_{batchId}.csv" },
                    new() { DatasetKey = "Deviations", DataSourceKey = "Maximus_Primary", QuerySql = "SELECT Note FROM EmptyTable" }
                }
            });
            config.CustomQueries["Stages"] = new ReportDataBindingDef
            {
                DatasetKey = "Stages",
                DataSourceKey = "Maximus_Primary",
                QuerySql = "SELECT StageName, SetSpeed FROM Blender_Stages"
            };

            var executor = new UniversalReportExecutor(config, registry);
            var payload = await executor.LoadPayloadAsync(
                "BLENDER_BMR",
                new Dictionary<string, object?> { ["batchId"] = "B101" });

            payload.BatchId.Should().Be("B101");
            payload.Machine.Should().Be("BLENDER-01");
            payload.Raw["Product_Name"].Should().Be("Paracetamol");
            payload.DynamicTables.Should().ContainKeys("LabQC", "Stages", "Deviations");
            payload.DynamicTables["LabQC"].Rows[0]["Result"].Should().Be("1.4%");
            payload.DynamicTables["Stages"].Rows[0]["StageName"].Should().Be("Blending");

            var ds = UniversalDataSetBuilder.Build(payload, addEmptyPlaceholders: true);
            ds.Tables.Contains("BatchHeader").Should().BeTrue();
            ds.Tables.Contains("LabQC").Should().BeTrue();
            ds.Tables.Contains("Stages").Should().BeTrue();
            ds.Tables["Deviations"]!.Rows.Should().HaveCount(1);
            ds.Tables["Deviations"]!.Rows[0][UniversalDataSetBuilder.PlaceholderColumnName].Should().Be(true);

            UniversalDataSetBuilder.WriteSchema(ds, xsdPath);
            File.Exists(xsdPath).Should().BeTrue();
            var xsdContent = File.ReadAllText(xsdPath);
            xsdContent.Should().Contain("Stages");
            xsdContent.Should().Contain("LabQC");
        }
        finally
        {
            Directory.Delete(csvDir, recursive: true);
        }
    }

    [Fact]
    public async Task DashboardDataExecutor_RunsMultiSourceWidgetsAndIsolatesFailures()
    {
        var dir = Path.Combine(Path.GetTempPath(), "maximus_dash_test_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "kpi.csv"), "TotalKwh,AvgPf\n1250.5,0.96\n");

            var registry = new DataSourceRegistry();
            registry.Register(new DataSourceDefinition
            {
                DataSourceKey = "EMS_CSV",
                ProviderType = DataSourceProviderType.CsvFolder,
                ConnectionString = dir
            });

            var dashboard = new DashboardDefinition
            {
                DashboardKey = "OPS_MAIN",
                Title = "Operations Overview",
                Widgets = new List<DashboardWidgetDefinition>
                {
                    new() { WidgetKey = "W1", Title = "Energy KPI", WidgetType = DashboardWidgetType.KpiCard, DataSourceKey = "EMS_CSV", QuerySql = "kpi.csv" },
                    new() { WidgetKey = "W2", Title = "Broken Source", WidgetType = DashboardWidgetType.DataGrid, DataSourceKey = "MISSING_DS", QuerySql = "SELECT 1" }
                }
            };

            var exec = new DashboardDataExecutor(registry);
            var res = await exec.ExecuteAsync(dashboard);

            res.Widgets.Should().HaveCount(2);
            res.Widgets[0].Error.Should().BeNull();
            res.Widgets[0].Data.Rows[0]["TotalKwh"].Should().Be("1250.5");
            res.Widgets[1].Error.Should().NotBeNullOrWhiteSpace();
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
