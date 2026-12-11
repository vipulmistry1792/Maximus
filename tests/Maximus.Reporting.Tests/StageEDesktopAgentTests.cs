using System.Collections.Generic;
using System.Threading.Tasks;
using FluentAssertions;
using Maximus.AI;
using Maximus.AI.Agent;
using Maximus.AI.Tools;
using Maximus.Core.Security;
using Maximus.DigitalTwin;
using Maximus.Predictive;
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
using Maximus.Reporting.Universal.Desktop.UI;
using Xunit;

namespace Maximus.Reporting.Tests;

public sealed class StageEDesktopAgentTests
{
    [Fact]
    public async Task AiAssistantPanel_Executes_Instruction_And_Tracks_Conversation()
    {
        var cfg = new UnifiedReportingConfig
        {
            Reports = new List<ReportCatalogEntry>
            {
                new() { ReportKey = "CIP_LOG", DisplayName = "CIP Cycle Report", Category = "CIP", ShowInDesktop = true }
            }
        };
        var ds = DataSourceRegistry.FromConfig(cfg);
        var cat = new CatalogLoader(ds);
        var exec = new UniversalReportExecutor(cfg, ds, cat);
        var dash = new DashboardDataExecutor(ds);
        var factory = new UniversalReportFactory(cfg);
        var assistant = new AiReportingAssistantService(new AiProviderConfig { ProviderKind = AiProviderKind.LocalOffline });
        var audit = new AuditChainService(ds);
        var logbook = new LogbookService(ds, audit);

        var reg = new AgentToolRegistry();
        SharedReportingToolFactory.RegisterSharedTools(
            reg, cfg, ds, cat, exec, dash, factory, assistant, audit, logbook,
            new DocumentManagementService(), new ReportSchedulerEngine(exec, factory),
            new PredictiveAnalyticsEngine(), new DigitalTwinService());

        var agent = new AutonomousAiAgentService(reg);
        var principal = new SecurityPrincipal("desktop_eng", "desktop_eng", new[] { CcsRoles.Engineer }, IsAuthenticated: true);
        var tenant = TenantContext.SystemAdmin("desktop_eng");

        using var panel = new AiAssistantPanel(agent, reg, principal, tenant);
        var res = await panel.SendInstructionAsync("find 'cip' reports");

        res.Status.Should().Be(AgentExecutionStatus.Completed);
        res.Message.Should().Contain("CIP_LOG");
        panel.ConversationId.Should().NotBeNullOrWhiteSpace();

        var oee = await panel.SendInstructionAsync(
            "calculate oee plannedMinutes=240 downtimeMinutes=0 idealCycleTimeSeconds=6 totalCount=2400 goodCount=2400");
        oee.Status.Should().Be(AgentExecutionStatus.Completed);
        oee.Message.Should().Contain("100");
        oee.ConversationId.Should().Be(panel.ConversationId);
    }
}
