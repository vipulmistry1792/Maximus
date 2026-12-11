using Maximus.Application.Alarms;
using Maximus.Application.Audit;
using Maximus.Application.Diagnostics;                       // NEW
using Maximus.Application.Pipeline;
using Maximus.Application.Security;
using Maximus.Configuration;
using Maximus.Core.Abstractions;
using Maximus.Core.Security;
using Maximus.Infrastructure.Csv;
using Maximus.Infrastructure.Health;
using Maximus.Infrastructure.Metrics;
using Maximus.Infrastructure.Opc;
using Maximus.Infrastructure.Queue;
using Maximus.Infrastructure.Resilience;
using Maximus.Infrastructure.Security;
using Maximus.Infrastructure.Sql.Config;
using Maximus.Infrastructure.Sql.Context;
using Maximus.Infrastructure.Sql.Factory;
using Maximus.Infrastructure.Sql.Reporting;
using Maximus.Infrastructure.Sql.Repositories;
using Maximus.Infrastructure.Sql.Sinks;
using Maximus.Services;
using Maximus.Notifications;
using Maximus.Licensing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Maximus.Worker;

public static class DependencyInjection
{
    public static IServiceCollection AddCcs(this IServiceCollection services, IConfiguration config)
    {
        // ---- Options (bound + hot-reload via reloadOnChange) ----
        services.Configure<CcsOptions>(config.GetSection(CcsOptions.SectionName));
        services.Configure<ServiceOptions>(config.GetSection($"{CcsOptions.SectionName}:Service"));
        services.Configure<PipelineOptions>(config.GetSection($"{CcsOptions.SectionName}:Pipeline"));
        services.Configure<CsvOptions>(config.GetSection($"{CcsOptions.SectionName}:Csv"));
        services.Configure<DatabaseOptions>(config.GetSection($"{CcsOptions.SectionName}:Database"));
        services.Configure<ConnectionAlarmOptions>(
            config.GetSection("Ccs:ConnectionAlarms"));
        services.Configure<CcsSecurityOptions>(
            config.GetSection(CcsSecurityOptions.SectionName));
        services.AddSingleton<Microsoft.Extensions.Options.IValidateOptions<CcsOptions>, CcsOptionsValidator>();
        services.AddOptions<CcsOptions>().ValidateOnStart();

        var ccs = config.GetSection(CcsOptions.SectionName).Get<CcsOptions>() ?? new CcsOptions();
        var secretService = new SecretProtectionService();
        ccs.Database.ConnectionString = secretService.ResolveConnectionString(ccs.Database.ConnectionString);

        services.AddMultiMachineRecipeOptions(config);

        // NEW — diagnostics options (hot-reloadable) + shared SQL logger.
        services.Configure<RecipeDiagnosticsOptions>(
            config.GetSection(RecipeDiagnosticsOptions.SectionName));
        services.AddSingleton<SqlLogger>(sp =>
        {
            var lf = sp.GetRequiredService<ILoggerFactory>();
            var d = sp.GetService<Microsoft.Extensions.Options.IOptionsMonitor<RecipeDiagnosticsOptions>>();
            return new SqlLogger(lf, d?.CurrentValue.SqlSlowQueryMs ?? 250);
        });

        // ---- Database (EF Core, provider chosen by config) ----
        services.AddDbContext<CcsDbContext>((sp, o) =>
            CcsDbContextFactory.Configure(o, ccs.Database), ServiceLifetime.Scoped);
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        services.AddScoped(typeof(IRepository<>), typeof(EfRepository<>));

        // ---- Security services ----
        services.AddSingleton<ISecretProtectionService>(secretService);
        services.AddSingleton<ICredentialProvider>(secretService);
        services.AddSingleton<RbacAuthorizationService>();
        services.AddSingleton<IPermissionService>(sp => sp.GetRequiredService<RbacAuthorizationService>());
        services.AddSingleton<IAuthorizationService>(sp => sp.GetRequiredService<RbacAuthorizationService>());
        services.AddSingleton<ICertificateValidationService, CertificateValidationService>();
        services.AddScoped<ISecurityAuditService, SecurityAuditService>();
        services.AddSingleton<IIndustrialWriteAuthorizationService, IndustrialWriteAuthorizationService>();

        // ---- Cross-cutting infra ----
        services.AddMemoryCache();
        services.AddMetrics();

        // ---- Licensing & Notifications ----
        services.AddSingleton<INotificationService, NotificationHub>();
        services.Configure<LicensingOptions>(config.GetSection("Ccs:Licensing"));
        services.AddSingleton(sp =>
        {
            var lic = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<LicensingOptions>>().Value;
#if !DEBUG
            // Release builds cannot be bypassed by editing "Enforce": false in appsettings.json.
            lic.Enforce = true;
#endif
            return lic;
        });
        services.AddSingleton<ILicenseAuditSink, NullLicenseAuditSink>();
        services.AddSingleton<ILicenseService, LicenseService>();
        services.AddSingleton<CcsMetrics>();
        services.AddSingleton<IMetrics>(sp => sp.GetRequiredService<CcsMetrics>());
        services.AddSingleton(ccs.Pipeline);
        services.AddSingleton<ResiliencePolicyFactory>();

        // ---- Queue ----
        services.AddSingleton<IBackgroundTaskQueue>(_ => new BackgroundTaskQueue(ccs.Pipeline.QueueCapacity));

        // ---- Sinks (fan-out targets) ----
        services.AddSingleton(ccs.Csv);
        services.AddSingleton<CsvTagLogger>();
        services.AddSingleton<ICsvTagLogger>(sp => sp.GetRequiredService<CsvTagLogger>());
        services.AddSingleton<ITagDataSink>(sp => sp.GetRequiredService<CsvTagLogger>());
       // services.AddSingleton<ITagDataSink, SqlTagHistorySink>();

        services.AddSingleton<AlarmEvaluator>();
        services.AddSingleton<ITagDataSink, AlarmSink>();
        services.AddSingleton<ITagDataSink, DynamicMappingSink>();

        // CommonRecipeService — SINGLE registration (unchanged), constructor picks up
        // the new IOptionsMonitor<MultiMachineRecipeOptions> / IOptionsMonitor<RecipeDiagnosticsOptions>
        // / SqlLogger automatically because we registered them above.
        services.AddSingleton<ITagDataSink, CommonRecipeService>();

        services.AddSingleton<IWriteFailureNotifier,
            Maximus.Infrastructure.Sql.Alerting.WriteFailureNotifier>();

        // ---- Store-and-forward ----
        services.AddSingleton<IStoreForwardStore>(sp => new StoreForwardStore(
            sp.GetRequiredService<IServiceScopeFactory>(), ccs.Pipeline));

        // ---- Batch dispatcher ----
        services.AddSingleton(sp =>
        {
            var sinks = sp.GetServices<ITagDataSink>();
            var metrics = sp.GetRequiredService<IMetrics>();
            var policy = sp.GetRequiredService<ResiliencePolicyFactory>();
            var log = sp.GetRequiredService<ILogger<BatchDispatcher>>();
            var options = ccs.Pipeline;
            //var sf = ccs.Pipeline.StoreAndForward ? sp.GetRequiredService<IStoreForwardStore>() : null;
            var sf = options.StoreAndForward
                        ? sp.GetRequiredService<IStoreForwardStore>()
                        : null;
            return new BatchDispatcher(sinks, metrics, policy.Executor, log, options, sf);
        });

        // ---- OPC layer ----
        services.AddSingleton<DeadbandFilter>();
        services.AddSingleton<IOpcProviderFactory>(sp =>
        {
            var loggerFactory = sp.GetRequiredService<ILoggerFactory>();
            var certValidator = sp.GetService<ICertificateValidationService>();
            var credProvider = sp.GetService<ICredentialProvider>();
            Func<Maximus.Infrastructure.Opc.Da.IOpcDaClient>? daClientFactory =
                OperatingSystem.IsWindows()
                    ? () => new Maximus.Infrastructure.Opc.Da.OpcDaComClient(
                        loggerFactory.CreateLogger<Maximus.Infrastructure.Opc.Da.OpcDaComClient>())
                    : null;
            return new OpcProviderFactory(loggerFactory, ccs.Service.SimulationMode, daClientFactory, certValidator, credProvider);
        });
        services.AddSingleton<OpcConnectionManager>();
        services.AddSingleton<ITagWriter>(sp => sp.GetRequiredService<OpcConnectionManager>());

        // ---- Database-backed configuration ----
        services.AddSingleton<SqlConfigurationStore>();
        services.AddSingleton<IConfigurationStore>(sp => sp.GetRequiredService<SqlConfigurationStore>());
        services.AddSingleton<IWorkerLeaseCoordinator, Maximus.Infrastructure.Sql.Ha.SqlWorkerLeaseCoordinator>();

        // ---- Application services ----
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<IReportTemplateService,
            Maximus.Infrastructure.Sql.Reporting.ReportTemplateService>();

        services.AddSingleton<Maximus.Infrastructure.Sql.Provisioning.TargetTableProvisioner>();
        services.AddSingleton<Maximus.Infrastructure.Sql.Provisioning.AlarmPropertySync>();

        // ---- Hosted services ----
        services.AddHostedService<QueueWriterHostedService>();

        //services.AddHostedService<StoreForwardHostedService>();
        if (ccs.Pipeline.StoreAndForward)
        {
            services.AddHostedService<StoreForwardHostedService>();
        }
        // Connection health → cross-protocol alarm bits
        services.AddHostedService<ConnectionAlarmHostedService>();
        services.AddHostedService<OpcCollectorHostedService>();
        services.AddHostedService<HeartbeatHostedService>();
        services.AddHostedService<WatchdogHostedService>();
        services.AddHostedService<ConfigWatcherHostedService>();
        services.AddHostedService<EnergyAlertAndReportHostedService>();

        // ---- Universal Scheduled Reporting ----
        services.AddSingleton(sp =>
        {
            var cfg = new Maximus.Reporting.Engine.Configuration.UnifiedReportingConfig();
            cfg.DataSources.Add(new Maximus.Reporting.Engine.Abstractions.DataSourceDefinition
            {
                DataSourceKey = "Maximus_Primary",
                DisplayName = "Primary Database",
                ProviderType = Maximus.Reporting.Engine.Abstractions.DataSourceProviderType.SqlServer,
                ConnectionString = ccs.Database.ConnectionString
            });
            return cfg;
        });
        services.AddSingleton<Maximus.Reporting.Engine.Abstractions.IDataSourceRegistry>(sp =>
            Maximus.Reporting.Engine.Data.Providers.DataSourceRegistry.FromConfig(
                sp.GetRequiredService<Maximus.Reporting.Engine.Configuration.UnifiedReportingConfig>()));
        services.AddSingleton<Maximus.Reporting.Engine.Data.CatalogLoader>();
        services.AddSingleton<Maximus.Reporting.Engine.Data.UniversalReportExecutor>();
        services.AddSingleton<Maximus.Reporting.Engine.Reports.UniversalReportFactory>();
        services.AddSingleton<Maximus.Reporting.Engine.Scheduling.IScheduleIdempotencyStore,
            Maximus.Reporting.Engine.Scheduling.InMemoryScheduleIdempotencyStore>();
        services.AddSingleton<Maximus.Reporting.Engine.Scheduling.ReportSchedulerEngine>();
        services.AddHostedService<ScheduledReportHostedService>();

        // ---- Health checks ----
        services.AddHealthChecks()
            .AddCheck<PipelineHealthCheck>("pipeline", tags: new[] { "ready" })
            .AddDbContextCheck<CcsDbContext>("database", tags: new[] { "ready" });

        return services;
    }
}