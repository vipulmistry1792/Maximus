using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Maximus.Reporting.Engine.Analytics;
using Maximus.Reporting.Engine.Configuration;
using Maximus.Reporting.Engine.Data;
using Maximus.Reporting.Engine.Data.Providers;
using Maximus.Reporting.Engine.Models;
using Maximus.Reporting.Engine.Reports;
using Maximus.Reporting.Engine.Scheduling;
using Xunit;

namespace Maximus.Reporting.Tests;

public sealed class Phase7EnergyOeeAndSchedulerTests
{
    private sealed class CapturingEmailSender : IScheduleEmailSender
    {
        public int SentCount { get; private set; }
        public int LastAttachmentCount { get; private set; }

        public Task SendAsync(
            string recipients,
            string subject,
            string body,
            IReadOnlyList<ScheduledArtifact> attachments,
            CancellationToken ct = default)
        {
            SentCount++;
            LastAttachmentCount = attachments.Count;
            return Task.CompletedTask;
        }
    }

    [Fact]
    public void EnergyAndOeeCalculator_HandlesMidnightCrossingShifts_BatchEnergy_And_Oee()
    {
        var meters = new[]
        {
            new MeterDef { MeterCode = "MTR-01", ActualMeterName = "Main Incomer", Department = "Utilities", CapacityKw = 100m, MinPowerFactor = 0.90m }
        };
        var shifts = new[]
        {
            new ShiftDef { ShiftCode = "S3", ShiftName = "Night Shift", StartTime = new TimeSpan(22, 0, 0), EndTime = new TimeSpan(6, 0, 0), CrossesMidnight = true, RatePerKwh = 8.50m, Co2KgPerKwh = 0.82m }
        };

        var samples = new[]
        {
            new EnergySample { MeterCode = "MTR-01", TimestampLocal = new DateTime(2026, 12, 9, 22, 30, 0), KwhCumulative = 1000.0, Kw = 40.0, PowerFactor = 0.88 },
            new EnergySample { MeterCode = "MTR-01", TimestampLocal = new DateTime(2026, 12, 10, 2, 0, 0), KwhCumulative = 1120.0, Kw = 60.0, PowerFactor = 0.86 }
        };

        var rows = EnergyAndOeeCalculator.ComputeShiftEnergy(meters, shifts, samples, new DateTime(2026, 12, 9), new DateTime(2026, 12, 10));
        rows.Should().ContainSingle();
        var r = rows[0];
        r.BusinessDate.Should().Be(new DateTime(2026, 12, 9)); // 02:00 AM maps to Dec 9 Night Shift
        r.ConsumptionKwh.Should().Be(120.0);
        r.EnergyCost.Should().Be(1020.00m);
        r.Co2Kg.Should().Be(98.4);
        r.PeakKw.Should().Be(60.0);
        r.LoadPercent.Should().Be(50.0);
        r.LowPowerFactorAlert.Should().BeTrue();

        // Render Energy preset PDF
        var dt = EnergyAndOeeCalculator.ToDataTable(rows);
        var tpl = EnergyOeePresetCatalog.CreateEnergyShiftTemplate();
        var pdf = UniversalReportFactory.Export(
            new UniversalReportFactory(new UnifiedReportingConfig()).CreateReport(new UniversalReportPayload
            {
                ReportKey = "EMS_SHIFT",
                DisplayTitle = tpl.Name,
                Template = tpl,
                DynamicTables = new Dictionary<string, System.Data.DataTable>(StringComparer.OrdinalIgnoreCase)
                {
                    ["EnergyShift"] = dt
                }
            }), "pdf");
        Encoding.ASCII.GetString(pdf.Bytes, 0, 5).Should().Be("%PDF-");

        // Batch-specific energy
        var batchE = EnergyAndOeeCalculator.ComputeBatchEnergy("B-1", "CCS-720", "MTR-01", samples, batchWeightKg: 240.0, ratePerKwh: 8.50m);
        batchE.TotalKwh.Should().Be(120.0);
        batchE.SpecificKwhPerKg.Should().Be(0.5);

        // OEE: 480 planned, 48 down -> 90% Avail; 432 min operating = 25920s, ideal 25.92s * 800 = 20736 -> 80% Perf; 760/800 = 95% Qual; OEE = 68.4%
        var oee = EnergyAndOeeCalculator.ComputeOee(new OeeRunInput
        {
            EquipmentCode = "CCS-720",
            PlannedProductionMinutes = 480,
            DowntimeMinutes = 48,
            IdealCycleTimeSeconds = 25.92,
            TotalCount = 800,
            GoodCount = 760
        });
        oee.AvailabilityPct.Should().Be(90.0);
        oee.PerformancePct.Should().Be(80.0);
        oee.QualityPct.Should().Be(95.0);
        oee.OeePct.Should().Be(68.4);
    }

    [Fact]
    public async Task ReportSchedulerEngine_RetriesTransientFault_DeliversFilesAndEmail_AndEnforcesIdempotency()
    {
        var outDir = Path.Combine(Path.GetTempPath(), "maximus_sched_test_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outDir);

        try
        {
            var cfg = new UnifiedReportingConfig
            {
                Reports = new List<ReportCatalogEntry>
                {
                    new() { ReportKey = "EMS_SHIFT", DisplayName = "Shift Energy" }
                }
            };
            var reg = new DataSourceRegistry();
            var exec = new UniversalReportExecutor(cfg, reg);
            var factory = new UniversalReportFactory(cfg);
            var email = new CapturingEmailSender();
            var scheduler = new ReportSchedulerEngine(exec, factory, emailSender: email);

            var sched = new ReportScheduleDefinition
            {
                ScheduleKey = "DAILY_EMS",
                Name = "Daily Energy Summary",
                ReportKey = "EMS_SHIFT",
                OutputFormatsCsv = "PDF, XLSX",
                DeliveryMode = "Both",
                DeliveryFolder = outDir,
                EmailRecipients = "qa@maximus.local",
                MaxRetries = 3
            };

            // First call: inject 1 transient failure -> succeeds on attempt 2
            var run1 = await scheduler.ExecuteScheduleAsync(
                sched,
                "2026-12-10",
                "WORKER-01",
                attempt => attempt == 1 ? Task.FromException(new TimeoutException("Transient DB blip")) : Task.CompletedTask);

            run1.Status.Should().Be("Succeeded");
            run1.AttemptNumber.Should().Be(2);
            run1.OutputPaths.Should().HaveCount(2);
            run1.OutputPaths.ForEach(p => File.Exists(p).Should().BeTrue());
            email.SentCount.Should().Be(1);
            email.LastAttachmentCount.Should().Be(2);

            // Second call with same windowKey -> Skipped due to idempotency
            var run2 = await scheduler.ExecuteScheduleAsync(sched, "2026-12-10", "WORKER-02");
            run2.Status.Should().Be("Skipped");
            email.SentCount.Should().Be(1);
        }
        finally
        {
            Directory.Delete(outDir, recursive: true);
        }
    }
}
