using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using Maximus.Configuration;
using Maximus.Core.Abstractions;
using Maximus.Core.Domain.Entities;
using Maximus.Core.Enums;
using Maximus.Core.Notifications;
using Maximus.Infrastructure.Opc;
using Maximus.Infrastructure.Sql.Context;
using Maximus.Licensing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Maximus.Services;

/// <summary>
/// Runs only when ServiceOptions.EnableEnergyManagement = true:
/// 1) Monitors live meter PF and kW load % against MeterMaster thresholds and dispatches alerts via INotificationService.
/// 2) Generates scheduled daily summary CSV reports when EnableScheduledEnergyReports = true.
/// </summary>
public sealed class EnergyAlertAndReportHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly OpcConnectionManager _opc;
    private readonly CcsOptions _options;
    private readonly INotificationService _notifications;
    private readonly ILicenseService? _lic;
    private readonly ILogger<EnergyAlertAndReportHostedService> _log;
    private readonly ConcurrentDictionary<string, DateTimeOffset> _alertCooldown = new(StringComparer.OrdinalIgnoreCase);
    private DateTime _lastDailyReportDate = DateTime.MinValue;

    public EnergyAlertAndReportHostedService(
        IServiceScopeFactory scopeFactory,
        OpcConnectionManager opc,
        CcsOptions options,
        INotificationService notifications,
        ILogger<EnergyAlertAndReportHostedService> log,
        ILicenseService? lic = null)
    {
        _scopeFactory = scopeFactory;
        _opc = opc;
        _options = options;
        _notifications = notifications;
        _log = log;
        _lic = lic;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Service.EnableEnergyManagement)
            return;

        _log.LogInformation("EMS Alert & Scheduled Report Service active (alerts={Alerts}, scheduledReports={Reports}).",
            _options.Service.EnableEnergyAlerts, _options.Service.EnableScheduledEnergyReports);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (_lic == null || _lic.Current.IsValid)
                {
                    if (_options.Service.EnableEnergyAlerts)
                        await EvaluateLiveAlertsAsync(stoppingToken);

                    if (_options.Service.EnableScheduledEnergyReports)
                        await TryRunScheduledDailyReportAsync(stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "EMS alert/report cycle failed.");
            }

            try { await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }

    private async Task EvaluateLiveAlertsAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CcsDbContext>();
        var meters = await db.MeterMaster.AsNoTracking()
            .Where(m => m.IsActive)
            .ToListAsync(ct);

        if (meters.Count == 0) return;

        var now = DateTimeOffset.UtcNow;
        var alertsToPersist = new List<AlarmHistory>();

        foreach (var meter in meters)
        {
            if (meter.MinPowerFactor.HasValue && meter.MinPowerFactor.Value > 0 &&
                _opc.TryGetLatestValue($"{meter.MeterCode}.PowerFactor", out var pfReading) &&
                pfReading.Quality == Quality.Good &&
                pfReading.AsDouble() is { } pfVal &&
                pfVal > 0 && pfVal < (double)meter.MinPowerFactor.Value)
            {
                var key = $"{meter.MeterCode}|LOW_PF";
                if (ShouldNotify(key, now))
                {
                    var msg = $"Low Power Factor on {meter.ActualMeterName} ({meter.MeterCode}): {pfVal:0.000} < {meter.MinPowerFactor.Value:0.00}";
                    alertsToPersist.Add(new AlarmHistory
                    {
                        Machine = meter.MeterCode,
                        TagName = $"{meter.MeterCode}.PowerFactor",
                        AlarmClass = "EMS_LOW_PF",
                        State = 1,
                        Priority = 2,
                        Message = msg,
                        RaisedUtc = now
                    });
                    _notifications.Publish(Notification.Warning(
                        meter.MeterCode,
                        NotificationCategory.MachineCommunicationError,
                        "EMS Low Power Factor",
                        msg));
                }
            }

            if (meter.CapacityKw.HasValue && meter.CapacityKw.Value > 0 &&
                meter.MaxLoadPercent.HasValue && meter.MaxLoadPercent.Value > 0 &&
                _opc.TryGetLatestValue($"{meter.MeterCode}.ActivePower_kW", out var kwReading) &&
                kwReading.Quality == Quality.Good &&
                kwReading.AsDouble() is { } kwVal)
            {
                var loadPct = (kwVal / (double)meter.CapacityKw.Value) * 100.0;
                if (loadPct > (double)meter.MaxLoadPercent.Value)
                {
                    var key = $"{meter.MeterCode}|OVERLOAD";
                    if (ShouldNotify(key, now))
                    {
                        var msg = $"High Load on {meter.ActualMeterName} ({meter.MeterCode}): {kwVal:0.##} kW ({loadPct:0.#}% > {meter.MaxLoadPercent.Value:0.#}%)";
                        alertsToPersist.Add(new AlarmHistory
                        {
                            Machine = meter.MeterCode,
                            TagName = $"{meter.MeterCode}.ActivePower_kW",
                            AlarmClass = "EMS_OVERLOAD",
                            State = 1,
                            Priority = 1,
                            Message = msg,
                            RaisedUtc = now
                        });
                        _notifications.Publish(Notification.Error(
                            meter.MeterCode,
                            NotificationCategory.MachineCommunicationError,
                            "EMS Overload Warning",
                            msg));
                    }
                }
            }
        }

        if (alertsToPersist.Count > 0)
        {
            db.AlarmHistory.AddRange(alertsToPersist);
            await db.SaveChangesAsync(ct);
        }
    }

    private bool ShouldNotify(string key, DateTimeOffset now)
    {
        if (_alertCooldown.TryGetValue(key, out var prev) && (now - prev) < TimeSpan.FromMinutes(15))
            return false;
        _alertCooldown[key] = now;
        return true;
    }

    private async Task TryRunScheduledDailyReportAsync(CancellationToken ct)
    {
        var nowLocal = DateTime.Now;
        if (_lastDailyReportDate.Date == nowLocal.Date)
            return;

        if (!TimeSpan.TryParse(_options.Service.DailyEnergyReportTime, CultureInfo.InvariantCulture, out var runTime))
            runTime = new TimeSpan(0, 5, 0);

        if (nowLocal.TimeOfDay < runTime)
            return;

        _lastDailyReportDate = nowLocal.Date;
        var reportDate = nowLocal.Date.AddDays(-1);

        var dir = string.IsNullOrWhiteSpace(_options.Service.EnergyReportDirectory)
            ? "Reports/Energy"
            : _options.Service.EnergyReportDirectory;
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"Daily_Energy_Summary_{reportDate:yyyyMMdd}.csv");

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CcsDbContext>();
        var meters = await db.MeterMaster.AsNoTracking().Where(m => m.IsActive).OrderBy(m => m.MeterCode).ToListAsync(ct);

        var sb = new StringBuilder();
        sb.AppendLine("ReportDate,MeterCode,ActualMeterName,Department,CapacityKw,Live_kWh,Live_PF,Live_kW");
        foreach (var m in meters)
        {
            var kwh = _opc.TryGetLatestValue($"{m.MeterCode}.Total_kWh", out var rKwh) ? rKwh.Value?.ToString() ?? "" : "";
            var pf = _opc.TryGetLatestValue($"{m.MeterCode}.PowerFactor", out var rPf) ? rPf.Value?.ToString() ?? "" : "";
            var kw = _opc.TryGetLatestValue($"{m.MeterCode}.ActivePower_kW", out var rKw) ? rKw.Value?.ToString() ?? "" : "";
            sb.AppendLine($"{reportDate:yyyy-MM-dd},\"{m.MeterCode}\",\"{m.ActualMeterName.Replace("\"", "\"\"")}\",\"{(m.Department ?? "").Replace("\"", "\"\"")}\",{m.CapacityKw?.ToString(CultureInfo.InvariantCulture) ?? ""},{kwh},{pf},{kw}");
        }

        await File.WriteAllTextAsync(path, sb.ToString(), Encoding.UTF8, ct);
        _notifications.Publish(new Notification
        {
            MachineName = "EMS",
            Category = NotificationCategory.BatchError,
            Severity = NotificationSeverity.Info,
            ErrorType = "EMS Daily Report Generated",
            Message = $"Generated scheduled daily energy summary for {reportDate:yyyy-MM-dd} ({meters.Count} meter(s)) at {path}."
        });
        _log.LogInformation("Generated scheduled EMS daily report: {Path}", path);
    }
}
