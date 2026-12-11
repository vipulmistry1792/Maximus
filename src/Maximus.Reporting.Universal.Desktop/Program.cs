using System;
using System.Windows.Forms;
using WinFormsApplication = System.Windows.Forms.Application;
using DevExpress.LookAndFeel;
using DevExpress.XtraEditors;
using Maximus.AI;
using Maximus.AI.Agent;
using Maximus.AI.Tools;
using Maximus.DigitalTwin;
using Maximus.Predictive;
using Maximus.Reporting.Engine.Abstractions;
using Maximus.Reporting.Engine.Compliance;
using Maximus.Reporting.Engine.Configuration;
using Maximus.Reporting.Engine.Dashboards;
using Maximus.Reporting.Engine.Data;
using Maximus.Reporting.Engine.Data.Providers;
using Maximus.Reporting.Engine.Documents;
using Maximus.Reporting.Engine.Import;
using Maximus.Reporting.Engine.Logbooks;
using Maximus.Reporting.Engine.Reports;
using Maximus.Reporting.Engine.Scheduling;
using Maximus.Reporting.Engine.Security;
using Maximus.Reporting.Universal.Desktop.UI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Maximus.Reporting.Universal.Desktop;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        WinFormsApplication.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        WindowsFormsSettings.SetDPIAware();
        WinFormsApplication.EnableVisualStyles();
        WinFormsApplication.SetCompatibleTextRenderingDefault(false);
        WindowsFormsSettings.EnableFormSkins();

        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true, reloadOnChange: true)
            .Build();

        var reportingConfig = new UnifiedReportingConfig();
        var section = configuration.GetSection("Maximus");
        if (!section.Exists())
            section = configuration.GetSection("Ccs");
        section.Bind(reportingConfig);

        var services = new ServiceCollection();
        services.AddSingleton(reportingConfig);
        services.AddSingleton<IDataSourceRegistry>(_ => DataSourceRegistry.FromConfig(reportingConfig));
        services.AddSingleton<CatalogLoader>();
        services.AddSingleton<UniversalReportExecutor>();
        services.AddSingleton<DashboardDataExecutor>();
        services.AddSingleton<UniversalReportFactory>();
        services.AddSingleton<TemplateImportService>();
        services.AddSingleton<AuditChainService>();
        services.AddSingleton<SignatureAndSnapshotService>();
        services.AddSingleton<LogbookService>();
        services.AddSingleton<IScheduleIdempotencyStore, InMemoryScheduleIdempotencyStore>();
        services.AddSingleton<ReportSchedulerEngine>();
        services.AddSingleton<TenantIsolationService>();
        services.AddSingleton<DocumentManagementService>();
        var aiCfg = new AiProviderConfig();
        var aiSec = configuration.GetSection("Maximus:Ai");
        if (!aiSec.Exists()) aiSec = configuration.GetSection("Ccs:Ai");
        aiSec.Bind(aiCfg);
        if (!string.IsNullOrWhiteSpace(aiCfg.ApiKey) && aiCfg.ApiKey.StartsWith("ENV:", StringComparison.OrdinalIgnoreCase))
            aiCfg.ApiKey = Environment.GetEnvironmentVariable(aiCfg.ApiKey.Substring(4).Trim());

        services.AddSingleton(aiCfg);
        services.AddSingleton<IAiCompletionClient, HttpOpenAiCompatibleClient>();
        services.AddSingleton<AgentOptions>();
        services.AddSingleton<IVisionBlueprintExtractor, VisionTemplateBlueprintExtractor>();
        services.AddSingleton<AiReportingAssistantService>();
        services.AddSingleton<PredictiveModelRegistryService>();
        services.AddSingleton<PredictiveAnalyticsEngine>();
        services.AddSingleton<DigitalTwinService>();
        services.AddSingleton(sp =>
        {
            var reg = new AgentToolRegistry();
            SharedReportingToolFactory.RegisterSharedTools(
                reg,
                sp.GetRequiredService<UnifiedReportingConfig>(),
                sp.GetRequiredService<IDataSourceRegistry>(),
                sp.GetRequiredService<CatalogLoader>(),
                sp.GetRequiredService<UniversalReportExecutor>(),
                sp.GetRequiredService<DashboardDataExecutor>(),
                sp.GetRequiredService<UniversalReportFactory>(),
                sp.GetRequiredService<AiReportingAssistantService>(),
                sp.GetRequiredService<AuditChainService>(),
                sp.GetRequiredService<LogbookService>(),
                sp.GetRequiredService<DocumentManagementService>(),
                sp.GetRequiredService<ReportSchedulerEngine>(),
                sp.GetRequiredService<PredictiveAnalyticsEngine>(),
                sp.GetRequiredService<DigitalTwinService>(),
                sp.GetRequiredService<TenantIsolationService>());
            return reg;
        });
        services.AddSingleton(sp => new AutonomousAiAgentService(
            sp.GetRequiredService<AgentToolRegistry>(),
            sp.GetRequiredService<AiProviderConfig>(),
            sp.GetRequiredService<IAiCompletionClient>(),
            options: sp.GetRequiredService<AgentOptions>()));
        services.AddSingleton(_ => TenantContext.SystemAdmin(Environment.UserName));
        services.AddSingleton<MainForm>();

        using var provider = services.BuildServiceProvider();

        try { UserLookAndFeel.Default.SetSkinStyle("The Bezier"); }
        catch { /* fallback to default skin */ }

        var form = provider.GetRequiredService<MainForm>();
        WinFormsApplication.Run(form);
    }
}
