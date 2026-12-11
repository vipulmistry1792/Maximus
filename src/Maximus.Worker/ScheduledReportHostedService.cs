using System;
using System.Collections.Generic;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using Maximus.Core.Abstractions;
using Maximus.Reporting.Engine.Abstractions;
using Maximus.Reporting.Engine.Configuration;
using Maximus.Reporting.Engine.Data;
using Maximus.Reporting.Engine.Data.Providers;
using Maximus.Reporting.Engine.Reports;
using Maximus.Reporting.Engine.Scheduling;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Maximus.Worker;

/// <summary>
/// Leader-gated background report scheduler inside <c>Maximus.Worker</c>.
/// Acquires/checks <see cref="IWorkerLeaseCoordinator"/> so redundant worker nodes never
/// duplicate scheduled report deliveries, and enforces idempotency via <see cref="ReportSchedulerEngine"/>.
/// </summary>
public sealed class ScheduledReportHostedService : BackgroundService
{
    private readonly IWorkerLeaseCoordinator _lease;
    private readonly IDataSourceRegistry _registry;
    private readonly ReportSchedulerEngine _engine;
    private readonly ILogger<ScheduledReportHostedService> _log;

    public ScheduledReportHostedService(
        IWorkerLeaseCoordinator lease,
        IDataSourceRegistry registry,
        ReportSchedulerEngine engine,
        ILogger<ScheduledReportHostedService> log)
    {
        _lease = lease;
        _registry = registry;
        _engine = engine;
        _log = log;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (_lease.IsLeader && _registry.TryGet("Maximus_Primary", out _))
                {
                    await RunDueSchedulesOnceAsync(stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Scheduled report cycle failed.");
            }

            try { await Task.Delay(TimeSpan.FromSeconds(60), stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }

    public async Task<IReadOnlyList<ScheduleRunRecord>> RunDueSchedulesOnceAsync(CancellationToken ct = default)
    {
        var results = new List<ScheduleRunRecord>();
        if (!_lease.IsLeader) return results;

        const string dueSql = @"
IF OBJECT_ID('dbo.ReportSchedule', 'U') IS NOT NULL
    SELECT ScheduleKey, Name, ReportKey, TemplateKey, ScheduleType, OutputFormatsCsv, DeliveryMode, DeliveryFolder, EmailRecipients, MaxRetries, SiteConfigurationId
    FROM dbo.ReportSchedule
    WHERE IsActive = 1 AND (NextRunUtc IS NULL OR NextRunUtc <= SYSDATETIMEOFFSET())";

        var due = await _registry.ExecuteAsync(new QueryExecutionRequest
        {
            DataSourceKey = "Maximus_Primary",
            QueryText = dueSql
        }, ct);

        var windowKey = DateTime.UtcNow.ToString("yyyyMMdd_HH");
        foreach (DataRow row in due.Table.Rows)
        {
            var def = new ReportScheduleDefinition
            {
                ScheduleKey = row["ScheduleKey"]?.ToString() ?? "SCHED",
                Name = row["Name"]?.ToString() ?? "Scheduled Report",
                ReportKey = row["ReportKey"]?.ToString() ?? "BATCH_BMR",
                TemplateKey = row["TemplateKey"] == DBNull.Value ? null : row["TemplateKey"]?.ToString(),
                OutputFormatsCsv = row["OutputFormatsCsv"]?.ToString() ?? "PDF",
                DeliveryMode = row["DeliveryMode"]?.ToString() ?? "Folder",
                DeliveryFolder = row["DeliveryFolder"] == DBNull.Value ? null : row["DeliveryFolder"]?.ToString(),
                EmailRecipients = row["EmailRecipients"] == DBNull.Value ? null : row["EmailRecipients"]?.ToString(),
                MaxRetries = row["MaxRetries"] == DBNull.Value ? 3 : Convert.ToInt32(row["MaxRetries"])
            };

            var run = await _engine.ExecuteScheduleAsync(def, windowKey, _lease.CurrentLeaderNodeId, ct: ct);
            results.Add(run);
        }

        return results;
    }
}
