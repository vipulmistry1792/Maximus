using Maximus.Configuration;
using Maximus.Infrastructure.Logging;
using Maximus.Infrastructure.Metrics;
using Maximus.Infrastructure.Security;
using Maximus.Infrastructure.Sql.Context;
using Maximus.Worker;
using Microsoft.EntityFrameworkCore;
using HealthChecks.UI.Client;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using OpenTelemetry.Metrics;
using Serilog;

// Bootstrap logger so failures during startup are captured before DI is built.
Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    // Run as a Windows Service when hosted by the SCM (no-op under console/dev).
    builder.Host.UseWindowsService(o => o.ServiceName = "Maximus.DataService");

    // Configuration: base + environment + hot reload.
    builder.Configuration
        .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
        .AddJsonFile($"appsettings.{builder.Environment.EnvironmentName}.json", optional: true, reloadOnChange: true)
        .AddEnvironmentVariables("CCS_");

    var svc = builder.Configuration.GetSection($"{CcsOptions.SectionName}:Service").Get<ServiceOptions>() ?? new();
    var db = builder.Configuration.GetSection($"{CcsOptions.SectionName}:Database").Get<DatabaseOptions>() ?? new();
    var sec = builder.Configuration.GetSection(CcsSecurityOptions.SectionName).Get<CcsSecurityOptions>() ?? new();
    var secretSvc = new SecretProtectionService();
    db.ConnectionString = secretSvc.ResolveConnectionString(db.ConnectionString);

    if (svc.SimulationMode && !sec.AllowSimulationModeInProduction &&
        builder.Environment.IsProduction())
    {
        throw new InvalidOperationException(
            "Security policy violation: Ccs:Service:SimulationMode cannot be enabled in Production unless Ccs:Security:AllowSimulationModeInProduction is explicitly true.");
    }

    // Serilog (console, rolling file, JSON, Windows Event Log, optional SQL).
    builder.Host.UseSerilog((ctx, sp, cfg) =>
    {
        var sqlLog = db.Provider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase) ? db.ConnectionString : null;
        if (OperatingSystem.IsWindows())
            SerilogConfigurator.Configure(cfg, ctx.Configuration, svc.ServiceName, sqlLog);
        else
            cfg.WriteTo.Console().ReadFrom.Configuration(ctx.Configuration);   // cross-platform dev/test
    });

    // All CCS services (see DependencyInjection.AddCcs).
    builder.Services.AddCcs(builder.Configuration);

    // OpenTelemetry metrics -> Prometheus scraping endpoint.
    builder.Services.AddOpenTelemetry().WithMetrics(m =>
    {
        m.AddMeter(CcsMetrics.MeterName);
        m.AddRuntimeInstrumentation();
        m.AddPrometheusExporter();
    });

    // Kestrel bound to the configured health/metrics port only (loopback-restricted by default).
    builder.WebHost.ConfigureKestrel(k =>
    {
        if (sec.RestrictHealthEndpointToLoopback)
            k.ListenLocalhost(svc.HealthPort);
        else
            k.ListenAnyIP(svc.HealthPort);
    });

    var app = builder.Build();

    // Schema auto-migration and self-healing (idempotent, safe on SQL Server)
    {
        using var scope = app.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<CcsDbContext>();
        if (db.AutoMigrate)
        {
            await ctx.Database.EnsureCreatedAsync();     // swap for MigrateAsync() once migrations are added
        }
        await Maximus.Infrastructure.Sql.Provisioning.DatabaseSchemaHealer.HealSchemaAsync(
            ctx,
            includeEnergyManagement: svc.EnableEnergyManagement);
    }

    // NOTE: configuration + tags + mappings + alarms are seeded by db/seed/protocols/00_all_ccs_seed.sql.
    // The old JSON seeder is gone: two seeding paths meant two sources of truth.

    // Endpoints: liveness, readiness, Prometheus metrics.
    app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
    app.MapHealthChecks("/health/ready", new HealthCheckOptions
    {
        Predicate = c => c.Tags.Contains("ready"),
        ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
    });
    app.MapPrometheusScrapingEndpoint("/metrics");

    // Live device statuses & latest tag values snapshot (loopback-restricted when RestrictHealthEndpointToLoopback=true).
    app.MapGet("/live/snapshot", (
        Maximus.Infrastructure.Opc.OpcConnectionManager opc,
        Maximus.Core.Abstractions.IBackgroundTaskQueue queue,
        Maximus.Core.Abstractions.IWorkerLeaseCoordinator? lease,
        IEnumerable<Maximus.Core.Abstractions.ITagDataSink> sinks,
        string? q,
        string? serverId) =>
    {
        var statuses = opc.DeviceStatuses;
        var lastSeen = opc.LastSeen;
        var devices = statuses
            .OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
            .Select(kv => new
            {
                serverId = kv.Key,
                status = kv.Value.ToString(),
                lastSeenUtc = lastSeen.TryGetValue(kv.Key, out var ts) ? ts : (DateTimeOffset?)null
            })
            .ToList();

        IEnumerable<Maximus.Core.Domain.TagReading> tags = opc.GetLatestValuesSnapshot();
        if (!string.IsNullOrWhiteSpace(serverId))
        {
            tags = tags.Where(t =>
                string.Equals(t.ServerId, serverId, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(t.DeviceId, serverId, StringComparison.OrdinalIgnoreCase));
        }
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            tags = tags.Where(t =>
                t.TagName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                t.ServerId.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var tagList = tags.Take(2000).Select(t => new
        {
            serverId = t.ServerId,
            deviceId = t.DeviceId,
            tagName = t.TagName,
            value = t.Value?.ToString() ?? "",
            quality = t.Quality.ToString(),
            status = t.Status,
            dataType = t.DataType.ToString(),
            sourceTimestampUtc = t.SourceTimestamp,
            serverTimestampUtc = t.ServerTimestamp
        }).ToList();

        var mappingSink = sinks.OfType<Maximus.Infrastructure.Sql.Sinks.DynamicMappingSink>().FirstOrDefault();
        var triggerDiagnostics = mappingSink?.GetTriggerDiagnostics()
            .Take(200)
            .Select(d => new
            {
                groupKey = d.GroupKey,
                targetTable = d.TargetTable,
                trigger = d.Trigger,
                lastEvaluatedUtc = d.LastEvaluatedUtc,
                lastFiredUtc = d.LastFiredUtc,
                lastSkipReason = d.LastSkipReason,
                fireCount = d.FireCount,
                skipCount = d.SkipCount
            })
            .ToList();

        var licSnap = app.Services.GetService<Maximus.Licensing.ILicenseService>();
        return Results.Ok(new
        {
            timestampUtc = DateTimeOffset.UtcNow,
            serviceName = svc.ServiceName,
            nodeId = svc.NodeId,
            haRole = lease?.HaRole ?? "Standalone",
            leaderNodeId = lease?.CurrentLeaderNodeId ?? svc.NodeId,
            licenseValid = licSnap?.Current.IsValid ?? true,
            licenseStatus = licSnap?.Current.Status.ToString() ?? "Unknown",
            queueDepth = queue.Count,
            droppedReadings = opc.DroppedReadings,
            devices,
            tags = tagList,
            triggerDiagnostics = (object?)triggerDiagnostics ?? Array.Empty<object>()
        });
    });

    Log.Information("Maximus.DataService starting (provider={Provider}, simulation={Sim})", db.Provider, svc.SimulationMode);

    // Licensing validation
    var licService = app.Services.GetService<Maximus.Licensing.ILicenseService>();
    var licOpts = app.Services.GetService<Maximus.Licensing.LicensingOptions>();
    if (licService != null && licOpts != null)
    {
        var licResult = licService.Refresh();
        if (licResult.IsValid)
        {
            Log.Information("Maximus.DataService license verified: {Edition} for machine '{Machine}'", licResult.License?.Edition, licOpts.Machine);
        }
        else if (licOpts.Enforce)
        {
            Log.Warning(
                "Maximus.DataService starting in VIEW-ONLY MODE — License {Status}: {Reason}. " +
                "Live tag reading (/live/snapshot) remains active; SQL/CSV logging, provisioning, and PLC writes are disabled until a valid license is activated.",
                licResult.Status, licResult.Reason);
        }
        else
        {
            Log.Warning("Maximus.DataService running in UNLICENSED development mode ({Status}): {Reason}", licResult.Status, licResult.Reason);
        }
    }

    await app.RunAsync();
    return 0;
}
catch (Exception ex)
{
    Log.Fatal(ex, "Maximus.DataService terminated unexpectedly");
    return 1;
}
finally
{
    await Log.CloseAndFlushAsync();
}
