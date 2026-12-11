using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Maximus.Reporting.Engine.Abstractions;
using Maximus.Reporting.Engine.Compliance;
using Maximus.Reporting.Engine.Configuration;
using Maximus.Reporting.Engine.Dashboards;
using Maximus.Reporting.Engine.Data;
using Maximus.Reporting.Engine.Data.Providers;
using Maximus.Reporting.Engine.Import;
using Maximus.Reporting.Engine.Logbooks;
using Maximus.Reporting.Engine.Models;
using Maximus.Reporting.Engine.Packaging;
using Maximus.Reporting.Engine.Reports;
using Maximus.Reporting.Web.Controllers.Api;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace Maximus.Reporting.Tests;

public sealed class Phase5ParityAndPackagingTests
{
    [Fact]
    public void PackageBundleService_SanitizesSecrets_AndRoundTripsTemplatesAndRepx()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "maximus_pkg_test_" + Guid.NewGuid().ToString("N"));
        var srcRepx = Path.Combine(tempDir, "src_repx");
        var dstRepx = Path.Combine(tempDir, "dst_repx");
        Directory.CreateDirectory(srcRepx);

        try
        {
            File.WriteAllText(Path.Combine(srcRepx, "AUROBINDO-WO74.repx"), "<XtraReportsLayoutSerializer />");

            var cfg = new UnifiedReportingConfig
            {
                ProfileName = "Site-A",
                DataSources = new List<DataSourceDefinition>
                {
                    new()
                    {
                        DataSourceKey = "Maximus_Primary",
                        ConnectionString = "Server=10.0.0.5;Database=Maximus;User Id=sa;Password=SuperSecret123!;TrustServerCertificate=True;"
                    }
                },
                Reports = new List<ReportCatalogEntry>
                {
                    new() { ReportKey = "BATCH_BMR", DisplayName = "Batch BMR" }
                }
            };

            var templates = new[] { new ReportTemplateModel { TemplateKey = "AUROBINDO-WO74", Name = "WO 74" } };
            var dashboards = new[] { new DashboardDefinition { DashboardKey = "OPS", Title = "Ops" } };

            var pkgBytes = PackageBundleService.ExportPackage(cfg, templates, dashboards, srcRepx, "engineer1");
            pkgBytes.Length.Should().BeGreaterThan(100);

            using var ms = new MemoryStream(pkgBytes);
            var imported = PackageBundleService.ImportPackage(ms, dstRepx);

            imported.Manifest.ProfileName.Should().Be("Site-A");
            imported.Manifest.RepxCount.Should().Be(1);
            imported.Config.DataSources[0].ConnectionString.Should().Contain("Password=***");
            imported.Config.DataSources[0].ConnectionString.Should().NotContain("SuperSecret123!");
            imported.Templates.Should().ContainSingle(t => t.TemplateKey == "AUROBINDO-WO74");
            imported.Dashboards.Should().ContainSingle(d => d.DashboardKey == "OPS");
            File.Exists(Path.Combine(dstRepx, "AUROBINDO-WO74.repx")).Should().BeTrue();
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task WebReportingApiController_ExportsPdf_BlocksUnsafeSql_AndExportsPackage()
    {
        var cfg = new UnifiedReportingConfig
        {
            Reports = new List<ReportCatalogEntry>
            {
                new() { ReportKey = "BATCH_BMR", DisplayName = "Batch BMR", ShowInWeb = true }
            }
        };
        var registry = new DataSourceRegistry();
        var catalog = new CatalogLoader(registry);
        var executor = new UniversalReportExecutor(cfg, registry, catalog);
        var dashExec = new DashboardDataExecutor(registry);
        var factory = new UniversalReportFactory(cfg);
        var importer = new TemplateImportService(registry);
        var audit = new AuditChainService(registry);
        var sign = new SignatureAndSnapshotService();
        var logbook = new LogbookService(registry, audit);

        var ctrl = new ReportingApiController(cfg, registry, catalog, executor, dashExec, factory, importer, audit, sign, logbook)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        // Export PDF through Web API controller
        var fileRes = await ctrl.ExportReport("BATCH_BMR", null, "pdf", null, CancellationToken.None) as FileContentResult;
        fileRes.Should().NotBeNull();
        fileRes!.ContentType.Should().Be("application/pdf");
        Encoding.ASCII.GetString(fileRes.FileContents, 0, 5).Should().Be("%PDF-");
        ctrl.Response.Headers["X-Report-Sha256"].ToString().Should().HaveLength(64);

        // Read-only SQL guard via Studio API
        var badSql = await ctrl.TestQuery(
            new ReportingApiController.TestQueryRequest { QuerySql = "DROP TABLE dbo.Batch_Summary" },
            CancellationToken.None);
        badSql.Should().BeOfType<BadRequestObjectResult>();

        // Export .maxpkg via Studio API
        var pkgRes = await ctrl.ExportPackage(CancellationToken.None) as FileContentResult;
        pkgRes.Should().NotBeNull();
        pkgRes!.FileDownloadName.Should().EndWith(".maxpkg");
    }
}
