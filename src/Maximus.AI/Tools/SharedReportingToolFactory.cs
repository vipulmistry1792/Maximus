using System.Collections.Generic;
using Maximus.AI.Agent;
using Maximus.DigitalTwin;
using Maximus.Predictive;
using Maximus.Reporting.Engine.Abstractions;
using Maximus.Reporting.Engine.Compliance;
using Maximus.Reporting.Engine.Configuration;
using Maximus.Reporting.Engine.Dashboards;
using Maximus.Reporting.Engine.Data;
using Maximus.Reporting.Engine.Documents;
using Maximus.Reporting.Engine.Logbooks;
using Maximus.Reporting.Engine.Reports;
using Maximus.Reporting.Engine.Scheduling;
using Maximus.Reporting.Engine.Security;

namespace Maximus.AI.Tools;

/// <summary>
/// Registers all shared reporting, analytics, compliance, predictive, and digital-twin tools
/// against real application service instances without adding external DI package dependencies.
/// </summary>
public static class SharedReportingToolFactory
{
    public static void RegisterSharedTools(
        AgentToolRegistry registry,
        UnifiedReportingConfig config,
        IDataSourceRegistry dataSources,
        CatalogLoader catalogLoader,
        UniversalReportExecutor executor,
        DashboardDataExecutor dashboardExecutor,
        UniversalReportFactory factory,
        AiReportingAssistantService assistant,
        AuditChainService auditChain,
        LogbookService logbookService,
        DocumentManagementService? documents = null,
        ReportSchedulerEngine? scheduler = null,
        PredictiveAnalyticsEngine? predictive = null,
        DigitalTwinService? twin = null,
        TenantIsolationService? isolation = null)
    {
        var iso = isolation ?? new TenantIsolationService();

        registry.Register(new SearchReportsTool(config, catalogLoader, assistant, iso));
        registry.Register(new QueryReportRecordsTool(config, catalogLoader, executor, iso));
        registry.Register(new GenerateAndSummarizeReportTool(config, catalogLoader, executor, assistant, iso));
        registry.Register(new ExportReportDocumentTool(config, catalogLoader, executor, factory, iso));
        registry.Register(new InspectDataSourcesTool(dataSources, iso));
        registry.Register(new ExecuteDashboardTool(catalogLoader, dashboardExecutor));
        registry.Register(new CalculateOeeTool());
        registry.Register(new VerifyAuditChainTool(auditChain));
        registry.Register(new CreateLogbookEntryTool(logbookService));

        if (documents != null)
            registry.Register(new ListControlledDocumentsTool(documents));

        if (scheduler != null)
            registry.Register(new TriggerReportScheduleTool(scheduler));

        if (predictive != null)
            registry.Register(new EvaluatePredictiveRiskTool(predictive));

        if (twin != null)
            registry.Register(new DigitalTwinStateTool(twin));
    }
}
