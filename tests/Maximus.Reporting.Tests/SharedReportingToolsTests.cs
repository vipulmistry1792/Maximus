using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using FluentAssertions;
using Maximus.AI;
using Maximus.AI.Agent;
using Maximus.AI.Tools;
using Maximus.Core.Security;
using Maximus.DigitalTwin;
using Maximus.Predictive;
using Maximus.Reporting.Engine.Abstractions;
using Maximus.Reporting.Engine.Compliance;
using Maximus.Reporting.Engine.Configuration;
using Maximus.Reporting.Engine.Dashboards;
using Maximus.Reporting.Engine.Data;
using Maximus.Reporting.Engine.Data.Providers;
using Maximus.Reporting.Engine.Documents;
using Maximus.Reporting.Engine.Logbooks;
using Maximus.Reporting.Engine.Reports;
using Maximus.Reporting.Engine.Scheduling;
using Maximus.Reporting.Engine.Security;
using Xunit;

namespace Maximus.Reporting.Tests;

public sealed class SharedReportingToolsTests
{
    private static (AutonomousAiAgentService Agent, AgentToolRegistry Registry, string CsvDir) CreateIntegratedAgent()
    {
        var csvDir = Path.Combine(Path.GetTempPath(), "maximus_agent_csv_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(csvDir);
        File.WriteAllText(
            Path.Combine(csvDir, "batches.csv"),
            "BatchId,Product,Status\nBATCH-100,Aspirin-500,Pending\nBATCH-101,Paracetamol,Completed\n");

        var cfg = new UnifiedReportingConfig
        {
            DataSources = new List<DataSourceDefinition>
            {
                new()
                {
                    DataSourceKey = "CSV_Local",
                    DisplayName = "Local CSV",
                    ProviderType = DataSourceProviderType.CsvFolder,
                    ConnectionString = csvDir,
                    SiteConfigurationId = 1
                }
            },
            Reports = new List<ReportCatalogEntry>
            {
                new()
                {
                    ReportKey = "BATCH_BMR",
                    DisplayName = "Batch Manufacturing Report",
                    Category = "Batch",
                    Description = "Shows pending and completed production batches",
                    ListDataSourceKey = "CSV_Local",
                    ListQuerySql = "batches.csv",
                    ShowInWeb = true,
                    SiteConfigurationId = 1
                },
                new()
                {
                    ReportKey = "SITE2_ONLY",
                    DisplayName = "Site 2 Confidential Report",
                    Category = "Batch",
                    SiteConfigurationId = 2
                }
            }
        };

        var dsRegistry = DataSourceRegistry.FromConfig(cfg);
        var catalog = new CatalogLoader(dsRegistry);
        var executor = new UniversalReportExecutor(cfg, dsRegistry, catalog);
        var dashExec = new DashboardDataExecutor(dsRegistry);
        var factory = new UniversalReportFactory(cfg);
        var assistant = new AiReportingAssistantService(new AiProviderConfig { ProviderKind = AiProviderKind.LocalOffline });
        var auditChain = new AuditChainService(dsRegistry);
        var logbook = new LogbookService(dsRegistry, auditChain);
        var docs = new DocumentManagementService();
        docs.CreateDraftRevision(new ControlledDocumentUpload
        {
            DocumentKey = "SOP-MIX-01",
            Title = "Blender Cleaning SOP",
            EquipmentCode = "BLENDER-01",
            FileName = "sop.txt",
            ContentType = "text/plain",
            FileBytes = new byte[] { 1, 2, 3 },
            CreatedBy = "qa1"
        });
        docs.ApproveAndMakeEffective("SOP-MIX-01", 1, "qa1");

        var scheduler = new ReportSchedulerEngine(executor, factory);
        var predictive = new PredictiveAnalyticsEngine();
        var twin = new DigitalTwinService();
        twin.RegisterNode(new TwinNodeDefinition
        {
            TwinKey = "BLENDER-01",
            DisplayName = "Octagonal Blender 01",
            NodeType = TwinNodeType.Machine,
            StaleThresholdSeconds = 60
        });
        twin.RecordObservedTelemetry(new TwinTelemetrySample
        {
            TwinKey = "BLENDER-01",
            PropertyKey = "MotorCurrent",
            Value = 12.4,
            RawQuality = TwinDataQuality.Good,
            TimestampUtc = DateTimeOffset.UtcNow
        });

        var toolRegistry = new AgentToolRegistry();
        SharedReportingToolFactory.RegisterSharedTools(
            toolRegistry,
            cfg,
            dsRegistry,
            catalog,
            executor,
            dashExec,
            factory,
            assistant,
            auditChain,
            logbook,
            docs,
            scheduler,
            predictive,
            twin);

        var agent = new AutonomousAiAgentService(toolRegistry);
        return (agent, toolRegistry, csvDir);
    }

    private static SecurityPrincipal OperatorPrincipal(string name = "op1") =>
        new(name, name, new[] { CcsRoles.Operator }, IsAuthenticated: true);

    private static SecurityPrincipal EngineerPrincipal(string name = "eng1") =>
        new(name, name, new[] { CcsRoles.Engineer }, IsAuthenticated: true);

    [Fact]
    public async Task Registers_All_Shared_Tools_And_Executes_Search_Query_Summary_And_Export()
    {
        var (agent, registry, csvDir) = CreateIntegratedAgent();
        try
        {
            registry.GetAllDefinitions().Should().HaveCount(13);

            var user = OperatorPrincipal();
            var tenant = new TenantContext
            {
                UserName = user.UserName,
                IsAuthenticated = true,
                Roles = new HashSet<string>(user.Roles, StringComparer.OrdinalIgnoreCase),
                ActiveSiteId = 1,
                AllowedSiteIds = { 1 }
            };

            var search = await agent.RunAsync(new AgentRunRequest
            {
                Instruction = "find 'pending' reports",
                Principal = user,
                Tenant = tenant
            });
            search.Status.Should().Be(AgentExecutionStatus.Completed);
            search.Message.Should().Contain("BATCH_BMR");

            var query = await agent.RunAsync(new AgentRunRequest
            {
                Instruction = "query records for reportKey=BATCH_BMR",
                Principal = user,
                Tenant = tenant
            });
            query.Status.Should().Be(AgentExecutionStatus.Completed);
            query.Message.Should().Contain("2 row(s)");

            var summary = await agent.RunAsync(new AgentRunRequest
            {
                Instruction = "summarize report reportKey=BATCH_BMR",
                Principal = user,
                Tenant = tenant
            });
            summary.Status.Should().Be(AgentExecutionStatus.Completed);
            summary.ExecutedSteps[0].ToolName.Should().Be("reports.generate_and_summarize");

            var export = await agent.RunAsync(new AgentRunRequest
            {
                Instruction = "export pdf for reportKey=BATCH_BMR format=pdf",
                Principal = user,
                Tenant = tenant
            });
            export.Status.Should().Be(AgentExecutionStatus.Completed);
            export.Message.Should().Contain("SHA-256");
        }
        finally
        {
            Directory.Delete(csvDir, recursive: true);
        }
    }

    [Fact]
    public async Task Executes_Oee_Predictive_DigitalTwin_Documents_And_Schema_Tools()
    {
        var (agent, _, csvDir) = CreateIntegratedAgent();
        try
        {
            var eng = EngineerPrincipal();

            var oee = await agent.RunAsync(new AgentRunRequest
            {
                Instruction = "calculate oee plannedMinutes=480 downtimeMinutes=30 idealCycleTimeSeconds=6 totalCount=4200 goodCount=4095",
                Principal = eng
            });
            oee.Status.Should().Be(AgentExecutionStatus.Completed);
            oee.Message.Should().Contain("OEE for LINE-01");

            var risk = await agent.RunAsync(new AgentRunRequest
            {
                Instruction = "evaluate predictive failure risk equipmentCode=BLENDER-01 motorCurrentRatio=1.25 tempRiseRatio=1.1",
                Principal = eng
            });
            risk.Status.Should().Be(AgentExecutionStatus.Completed);
            risk.Message.Should().Contain("BLENDER-01");

            var twin = await agent.RunAsync(new AgentRunRequest
            {
                Instruction = "get digital twin live state twinKey=BLENDER-01",
                Principal = eng
            });
            twin.Status.Should().Be(AgentExecutionStatus.Completed);
            twin.Message.Should().Contain("Octagonal Blender 01");

            var docs = await agent.RunAsync(new AgentRunRequest
            {
                Instruction = "list sop documents equipmentCode=BLENDER-01",
                Principal = eng
            });
            docs.Status.Should().Be(AgentExecutionStatus.Completed);
            docs.Message.Should().Contain("1 controlled document");

            var dsDenied = await agent.RunAsync(new AgentRunRequest
            {
                Instruction = "inspect datasource tables dataSourceKey=CSV_Local",
                Principal = eng
            });
            dsDenied.Status.Should().Be(AgentExecutionStatus.Failed);
            dsDenied.ExecutedSteps[0].ErrorCode.Should().Be("TENANT_DENIED");

            var site1Tenant = new TenantContext
            {
                UserName = eng.UserName,
                IsAuthenticated = true,
                Roles = new HashSet<string>(eng.Roles, StringComparer.OrdinalIgnoreCase),
                ActiveSiteId = 1,
                AllowedSiteIds = { 1 }
            };
            var ds = await agent.RunAsync(new AgentRunRequest
            {
                Instruction = "inspect datasource tables dataSourceKey=CSV_Local",
                Principal = eng,
                Tenant = site1Tenant
            });
            ds.Status.Should().Be(AgentExecutionStatus.Completed);
            ds.Message.Should().Contain("1 table");
        }
        finally
        {
            Directory.Delete(csvDir, recursive: true);
        }
    }

    [Fact]
    public async Task Logbook_Creation_Requires_Confirmation_And_Enforces_Tenant_Isolation()
    {
        var (agent, _, csvDir) = CreateIntegratedAgent();
        try
        {
            var op = OperatorPrincipal("op_site1");
            var tenantSite1 = new TenantContext
            {
                UserName = op.UserName,
                IsAuthenticated = true,
                Roles = new HashSet<string>(op.Roles, StringComparer.OrdinalIgnoreCase),
                ActiveSiteId = 1,
                AllowedSiteIds = { 1 }
            };

            // Site 2 confidential report is blocked for Site 1 tenant
            var deniedTenant = await agent.RunAsync(new AgentRunRequest
            {
                Instruction = "query records reportKey=SITE2_ONLY",
                Principal = op,
                Tenant = tenantSite1
            });
            deniedTenant.Status.Should().Be(AgentExecutionStatus.Failed);
            deniedTenant.ExecutedSteps[0].ErrorCode.Should().Be("TENANT_DENIED");

            // Logbook creation requires confirmation, then fails honestly when SQL Maximus_Primary isn't configured
            var pending = await agent.RunAsync(new AgentRunRequest
            {
                Instruction = "add logbook entry logbookKey=CLEANING_LOG activityType=Sanitization equipmentCode=BLENDER-01",
                Principal = op,
                Tenant = tenantSite1
            });
            pending.Status.Should().Be(AgentExecutionStatus.AwaitingConfirmation);
            pending.PendingConfirmation.Should().NotBeNull();

            var confirmed = await agent.ConfirmAsync(pending.PendingConfirmation!.Token, op);
            confirmed.Status.Should().Be(AgentExecutionStatus.Failed);
            confirmed.Message.Should().Contain("Maximus_Primary");

            // Scheduler trigger requires Engineering permission + confirmation, and succeeds end-to-end against CSV report
            var eng = EngineerPrincipal("eng_site1");
            var schedPending = await agent.RunAsync(new AgentRunRequest
            {
                Instruction = "trigger schedule job scheduleKey=DAILY_BMR reportKey=BATCH_BMR",
                Principal = eng,
                Tenant = new TenantContext
                {
                    UserName = eng.UserName,
                    IsAuthenticated = true,
                    Roles = new HashSet<string>(eng.Roles, StringComparer.OrdinalIgnoreCase),
                    ActiveSiteId = 1,
                    AllowedSiteIds = { 1 }
                }
            });
            schedPending.Status.Should().Be(AgentExecutionStatus.AwaitingConfirmation);

            var schedDone = await agent.ConfirmAsync(schedPending.PendingConfirmation!.Token, eng);
            schedDone.Status.Should().Be(AgentExecutionStatus.Completed);
            schedDone.Message.Should().Contain("Succeeded");
        }
        finally
        {
            Directory.Delete(csvDir, recursive: true);
        }
    }
}
