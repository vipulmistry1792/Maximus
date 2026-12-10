using Maximus.Application.Audit;
using Maximus.Configuration;
using Maximus.Core.Abstractions;
using Maximus.Infrastructure.Sql.Context;
using Maximus.Infrastructure.Sql.Factory;
using Maximus.Infrastructure.Sql.Reporting;
using Maximus.Infrastructure.Sql.Repositories;
using Maximus.Reporting.Desktop.Configuration;
using Maximus.Reporting.Desktop.Data;
using Maximus.Reporting.Desktop.Reports;
using Maximus.Reporting.Desktop.Security;
using Maximus.Reporting.Desktop.Services;
using Maximus.Reporting.Desktop.UI;
using Maximus.Notifications;
using Maximus.Licensing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Maximus.Reporting.Desktop.Composition;

/// <summary>
/// Registers the reporting head over the existing platform services. It reuses the same
/// CcsDbContext, repositories, unit of work, audit, report and template services the
/// Worker/ConfigUI use, so there is a single source of truth for data access, the Part 11
/// audit chain and the template engine. Only presentation-level types are new here.
/// </summary>
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddCcsReporting(this IServiceCollection services, IConfiguration config)
    {
        // ---- options ----
        var ccs = new CcsOptions();
        config.GetSection(CcsOptions.SectionName).Bind(ccs);
        var dbOptions = ccs.Database;
        services.AddSingleton(dbOptions);

        var reporting = new ReportingOptions();
        config.GetSection(ReportingOptions.SectionName).Bind(reporting);
        services.AddSingleton(reporting);

        // Alarm/trend SQL against the CCS database itself. Bound from the SAME
        // "Ccs:Database" section as DatabaseOptions, but exposed as its own options type
        // so the reporting head can carry report-only keys (AlarmsQuery, TrendsQuery,
        // TrendTagOrder, MaxTrendSeries, …) without widening the platform's
        // DatabaseOptions, which the Worker and ConfigUI also bind.
        var batchData = new BatchDataOptions();
        config.GetSection(BatchDataOptions.SectionName).Bind(batchData);
        services.AddSingleton(batchData);

        // Separate audit database (WinCC cl_traildata etc.) — own connection, own reader.
        var auditDb = new AuditDatabaseOptions();
        config.GetSection(AuditDatabaseOptions.SectionName).Bind(auditDb);
        services.AddSingleton(auditDb);

        services.AddLogging();   // AuditService depends on ILogger<AuditService>

        // ---- shared data access (same registrations the Worker uses) ----
        services.AddDbContext<CcsDbContext>(
            (sp, builder) => CcsDbContextFactory.Configure(builder, sp.GetRequiredService<DatabaseOptions>()),
            ServiceLifetime.Scoped);

        services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        services.AddScoped(typeof(IRepository<>), typeof(EfRepository<>));
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<IReportTemplateService, ReportTemplateService>();

        // ---- reporting head (presentation) ----
        // Two readers, two databases, two clocks:
        //   IAlarmReader      -> CCS database, LOCAL time (offset 0)
        //   IAuditTrailReader -> WinCC audit database, shifted by AuditDatabase:OffsetMinutes (-330)
        // See docs/02-Data-Sources-And-TimeZones.md before changing either registration.
        services.AddSingleton<IAuditTrailReader, AuditTrailReader>();
        services.AddSingleton<IAlarmReader, AlarmReader>();
        services.AddSingleton<IBatchReportReader, BatchReportReader>();
        services.AddSingleton<ReportFactory>();
        services.AddSingleton<ReportExportService>();
        services.AddSingleton<IReportAuditLogger, ReportAuditLogger>();
        services.AddSingleton(
            config.GetSection("Ccs:AlarmDatabase")
                  .Get<AlarmDatabaseOptions>());
        // ---- forms ----
        services.AddTransient<SignOffForm>();
        services.AddTransient<AuditRangeForm>();

        services.AddSingleton(new WinCcUserContext
        {
            ESignatureEnabled = true,
            CurrentUserGroupId = 1,
            CheckedByGroupId = 1,
            ApprovedByGroupId = 1
        });
        services.AddSingleton<ReportHostOptions>();
        services.AddSingleton<MainForm>();

        // ---- licensing & notifications ----
        services.AddSingleton<INotificationService, NotificationHub>();
        var licensingOpts = new LicensingOptions();
        config.GetSection("Ccs:Licensing").Bind(licensingOpts);
        services.AddSingleton(licensingOpts);
        services.AddSingleton<ILicenseAuditSink, NullLicenseAuditSink>();
        services.AddSingleton<ILicenseService, LicenseService>();

        return services;
    }
}
