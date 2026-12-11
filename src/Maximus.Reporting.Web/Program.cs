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

var builder = WebApplication.CreateBuilder(args);

var reportingConfig = new UnifiedReportingConfig();
var section = builder.Configuration.GetSection("Maximus");
if (!section.Exists())
    section = builder.Configuration.GetSection("Ccs");
section.Bind(reportingConfig);

builder.Services.AddSingleton(reportingConfig);
builder.Services.AddSingleton<IDataSourceRegistry>(_ => DataSourceRegistry.FromConfig(reportingConfig));
builder.Services.AddSingleton<CatalogLoader>();
builder.Services.AddSingleton<UniversalReportExecutor>();
builder.Services.AddSingleton<DashboardDataExecutor>();
builder.Services.AddSingleton<UniversalReportFactory>();
builder.Services.AddSingleton<TemplateImportService>();
builder.Services.AddSingleton<AuditChainService>();
builder.Services.AddSingleton<SignatureAndSnapshotService>();
builder.Services.AddSingleton<LogbookService>();
builder.Services.AddSingleton<IScheduleIdempotencyStore, InMemoryScheduleIdempotencyStore>();
builder.Services.AddSingleton<ReportSchedulerEngine>();
builder.Services.AddSingleton<TenantIsolationService>();
builder.Services.AddSingleton<DocumentManagementService>();
var aiConfig = new AiProviderConfig();
var aiSection = builder.Configuration.GetSection("Maximus:Ai");
if (!aiSection.Exists())
    aiSection = builder.Configuration.GetSection("Ccs:Ai");
aiSection.Bind(aiConfig);

// Resolve environment variable secret references cleanly (never store raw keys in appsettings)
if (!string.IsNullOrWhiteSpace(aiConfig.ApiKey) && aiConfig.ApiKey.StartsWith("ENV:", StringComparison.OrdinalIgnoreCase))
{
    var envKey = aiConfig.ApiKey.Substring(4).Trim();
    aiConfig.ApiKey = Environment.GetEnvironmentVariable(envKey);
}

builder.Services.AddSingleton(aiConfig);
builder.Services.AddSingleton<IAiCompletionClient, HttpOpenAiCompatibleClient>();
builder.Services.AddSingleton<IVisionBlueprintExtractor, VisionTemplateBlueprintExtractor>();
builder.Services.AddSingleton<AiReportingAssistantService>();
builder.Services.AddSingleton<PredictiveModelRegistryService>();
builder.Services.AddSingleton<PredictiveAnalyticsEngine>();
builder.Services.AddSingleton<DigitalTwinService>();
builder.Services.AddSingleton<AgentOptions>();
builder.Services.AddSingleton(sp =>
{
    var registry = new AgentToolRegistry();
    SharedReportingToolFactory.RegisterSharedTools(
        registry,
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
    return registry;
});
builder.Services.AddSingleton(sp => new AutonomousAiAgentService(
    sp.GetRequiredService<AgentToolRegistry>(),
    sp.GetRequiredService<AiProviderConfig>(),
    sp.GetRequiredService<IAiCompletionClient>(),
    options: sp.GetRequiredService<AgentOptions>()));
builder.Services.AddControllersWithViews();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Reports/Error");
    app.UseHsts();
}

app.UseStaticFiles();
app.UseRouting();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Reports}/{action=Index}/{id?}");

app.Run();
