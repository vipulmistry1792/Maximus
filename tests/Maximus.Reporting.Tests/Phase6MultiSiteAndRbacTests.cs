using System;
using System.Collections.Generic;
using System.IO;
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
using Maximus.Reporting.Engine.Reports;
using Maximus.Reporting.Engine.Security;
using Maximus.Reporting.Web.Controllers.Api;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace Maximus.Reporting.Tests;

public sealed class Phase6MultiSiteAndRbacTests
{
    [Fact]
    public async Task TenantAwareDataSourceRegistry_AllowsOwnSite_BlocksCrossSite_AndInjectsTenantParams()
    {
        var dirA = Path.Combine(Path.GetTempPath(), "maximus_site_a_" + Guid.NewGuid().ToString("N"));
        var dirB = Path.Combine(Path.GetTempPath(), "maximus_site_b_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dirA);
        Directory.CreateDirectory(dirB);

        try
        {
            File.WriteAllText(Path.Combine(dirA, "data.csv"), "K,V\nA,1\n");
            File.WriteAllText(Path.Combine(dirB, "data.csv"), "K,V\nB,2\n");

            var inner = new DataSourceRegistry();
            inner.Register(new DataSourceDefinition
            {
                DataSourceKey = "SITE_A_CSV",
                ProviderType = DataSourceProviderType.CsvFolder,
                ConnectionString = dirA,
                OrganizationId = 10,
                SiteConfigurationId = 1
            });
            inner.Register(new DataSourceDefinition
            {
                DataSourceKey = "SITE_B_CSV",
                ProviderType = DataSourceProviderType.CsvFolder,
                ConnectionString = dirB,
                OrganizationId = 10,
                SiteConfigurationId = 2
            });

            var siteAUser = new TenantContext
            {
                UserName = "userA",
                IsAuthenticated = true,
                OrganizationId = 10,
                ActiveSiteId = 1,
                ActiveSiteCode = "SITE-A",
                AllowedSiteIds = new HashSet<long> { 1 },
                Roles = new HashSet<string> { "Operator" }
            };

            var isolation = new TenantIsolationService();
            var tenantReg = new TenantAwareDataSourceRegistry(inner, isolation, () => siteAUser);

            tenantReg.GetAll().Should().ContainSingle(d => d.DataSourceKey == "SITE_A_CSV");

            var reqA = new QueryExecutionRequest { DataSourceKey = "SITE_A_CSV", QueryText = "data.csv" };
            var resA = await tenantReg.ExecuteAsync(reqA);
            resA.RowCount.Should().Be(1);
            reqA.Parameters["siteId"].Should().Be(1L);
            reqA.Parameters["orgId"].Should().Be(10L);

            await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                tenantReg.ExecuteAsync(new QueryExecutionRequest { DataSourceKey = "SITE_B_CSV", QueryText = "data.csv" }));
        }
        finally
        {
            Directory.Delete(dirA, recursive: true);
            Directory.Delete(dirB, recursive: true);
        }
    }

    [Fact]
    public void TenantIsolation_EnforcesRbac_CacheKeys_AndStorageIsolation()
    {
        var isolation = new TenantIsolationService();
        var viewer = new TenantContext
        {
            UserName = "viewer1",
            IsAuthenticated = true,
            OrganizationId = 1,
            ActiveSiteId = 5,
            ActiveSiteCode = "HYD-01",
            AllowedSiteIds = new HashSet<long> { 5 },
            Roles = new HashSet<string> { "Viewer" },
            CanView = true,
            CanExport = false
        };

        var report = new ReportCatalogEntry
        {
            ReportKey = "BATCH_BMR",
            SiteConfigurationId = 5,
            AllowedRolesCsv = "Viewer,Operator,QAManager"
        };

        isolation.AuthorizeReportAccess(viewer, report, ReportActionPermission.View).Allowed.Should().BeTrue();
        isolation.AuthorizeReportAccess(viewer, report, ReportActionPermission.Sign).Allowed.Should().BeFalse();
        isolation.AuthorizeReportAccess(viewer, report, ReportActionPermission.Configure).Allowed.Should().BeFalse();

        isolation.GetSiteScopedCacheKey(viewer, "catalog").Should().Be("org:1:site:5:catalog");

        var root = Path.Combine(Path.GetTempPath(), "maximus_storage");
        var path = isolation.ResolveSiteStoragePath(viewer, root, "../../hack.pdf");
        path.Should().Be(Path.Combine(Path.GetFullPath(root), "Sites", "HYD-01", "hack.pdf"));
    }

    [Fact]
    public async Task WebApiController_Returns403_OnCrossSiteReportExport()
    {
        var cfg = new UnifiedReportingConfig
        {
            Reports = new List<ReportCatalogEntry>
            {
                new() { ReportKey = "SITE2_ONLY", DisplayName = "Site 2 Report", SiteConfigurationId = 2, ShowInWeb = true }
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

        var httpCtx = new DefaultHttpContext();
        httpCtx.Request.Headers["X-Maximus-User"] = "site1-op";
        httpCtx.Request.Headers["X-Maximus-Roles"] = "Operator";
        httpCtx.Request.Headers["X-Maximus-SiteId"] = "1";

        var ctrl = new ReportingApiController(cfg, registry, catalog, executor, dashExec, factory, importer, audit, sign, logbook)
        {
            ControllerContext = new ControllerContext { HttpContext = httpCtx }
        };

        var res = await ctrl.ExportReport("SITE2_ONLY", null, "pdf", null, CancellationToken.None) as ObjectResult;
        res.Should().NotBeNull();
        res!.StatusCode.Should().Be(403);
    }
}
