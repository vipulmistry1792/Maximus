using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using FluentAssertions;
using Maximus.Reporting.Engine.Abstractions;
using Maximus.Reporting.Engine.Configuration;
using Maximus.Reporting.Engine.Data;
using Maximus.Reporting.Engine.Data.Providers;
using Xunit;

namespace Maximus.Reporting.Tests;

public sealed class EngineFoundationTests
{
    [Theory]
    [InlineData("SELECT * FROM dbo.Batch_Summary WHERE Batch_ID = @batchId")]
    [InlineData("WITH cte AS (SELECT Id FROM dbo.DataLog) SELECT * FROM cte;")]
    [InlineData("SELECT '-- not a comment' AS Msg, * FROM dbo.MeterMaster")]
    public void ReadOnlySqlValidator_AllowsValidSelectQueries(string sql)
    {
        var result = ReadOnlySqlValidator.Validate(sql);
        result.IsValid.Should().BeTrue(result.ErrorMessage);
    }

    [Theory]
    [InlineData("DELETE FROM dbo.Batch_Summary")]
    [InlineData("SELECT * FROM dbo.Batch_Summary; DROP TABLE dbo.DataLog")]
    [InlineData("UPDATE dbo.Batch_Summary SET Approved_By = 'x'")]
    [InlineData("EXEC xp_cmdshell 'whoami'")]
    [InlineData("SELECT * INTO dbo.TempCopy FROM dbo.Batch_Summary")]
    public void ReadOnlySqlValidator_RejectsUnsafeSql(string sql)
    {
        var result = ReadOnlySqlValidator.Validate(sql);
        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void ReadOnlySqlValidator_AllowsWinCcReadTagsOnlyWhenFlagged()
    {
        const string proc = "EXEC dbo.CC_SP_ReadTags '1;2', '2026-01-01', '2026-01-02'";
        ReadOnlySqlValidator.Validate(proc, allowWinCcReadTagsProc: false).IsValid.Should().BeFalse();
        ReadOnlySqlValidator.Validate(proc, allowWinCcReadTagsProc: true).IsValid.Should().BeTrue();
    }

    [Fact]
    public void UnifiedIniLoader_ParsesMaximusAndLegacyCcsSections()
    {
        var temp = Path.GetTempFileName();
        try
        {
            File.WriteAllText(temp, @"
[CCS]
ConnectionString = Server=.;Database=LegacyDb;Trusted_Connection=True;
Machine = LEGACY-01

[DataSource.EMS_DB]
Provider = SqlServer
DisplayName = Energy DB
ConnectionString = Server=.;Database=Energy;Trusted_Connection=True;
UtcOffsetMinutes = -330

[Report.EMS_SHIFT]
DisplayName = Shift Energy Report
Category = Energy
ScopeMode = TimeRangeScoped
ListDataSourceKey = EMS_DB
GridColumns = ShiftCode:Shift::90:true,ConsumptionKwh:kWh:0.00:120:true

[CustomQueries]
Stages = Maximus_Primary | SELECT * FROM dbo.Blender_Stages \
WHERE Batch_ID = @batchId
");
            var cfg = UnifiedIniLoader.Load(temp);
            cfg.MachineCode.Should().Be("LEGACY-01");
            cfg.DataSources.Should().Contain(d => d.DataSourceKey == "Maximus_Primary");
            cfg.DataSources.Should().Contain(d => d.DataSourceKey == "EMS_DB" && d.UtcOffsetMinutes == -330);

            cfg.Reports.Should().ContainSingle(r => r.ReportKey == "EMS_SHIFT");
            var ems = cfg.Reports[0];
            ems.ScopeMode.Should().Be(ReportScopeMode.TimeRangeScoped);
            ems.GridColumns.Should().HaveCount(2);

            cfg.CustomQueries.Should().ContainKey("Stages");
            cfg.CustomQueries["Stages"].DataSourceKey.Should().Be("Maximus_Primary");
            cfg.CustomQueries["Stages"].QuerySql.Should().Contain("WHERE Batch_ID = @batchId");
        }
        finally
        {
            File.Delete(temp);
        }
    }

    [Fact]
    public async Task CsvFolderProvider_ReadsAndDiscoversCsvFilesSafely()
    {
        var dir = Path.Combine(Path.GetTempPath(), "maximus_csv_test_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "B001.csv"), "Parameter,Value,Units\nAssay,\"99.4\",%\nMoisture,1.2,%\n");

            var reg = new DataSourceRegistry();
            reg.Register(new DataSourceDefinition
            {
                DataSourceKey = "LAB_CSV",
                ProviderType = DataSourceProviderType.CsvFolder,
                ConnectionString = dir
            });

            var health = await reg.TestAsync("LAB_CSV");
            health.IsHealthy.Should().BeTrue();

            var tables = await reg.DiscoverTablesAsync("LAB_CSV");
            tables.Should().ContainSingle(t => t.TableName == "B001.csv");

            var res = await reg.ExecuteAsync(new QueryExecutionRequest
            {
                DataSourceKey = "LAB_CSV",
                QueryText = "{batchId}.csv",
                Parameters = new Dictionary<string, object?> { ["batchId"] = "B001" }
            });
            res.RowCount.Should().Be(2);
            res.Table.Rows[0]["Parameter"].Should().Be("Assay");
            res.Table.Rows[0]["Value"].Should().Be("99.4");

            // Path traversal must be rejected
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => reg.ExecuteAsync(new QueryExecutionRequest
            {
                DataSourceKey = "LAB_CSV",
                QueryText = "..\\secret.csv"
            }));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
