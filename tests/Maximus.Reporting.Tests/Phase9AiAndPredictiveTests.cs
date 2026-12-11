using System;
using System.Collections.Generic;
using System.Data;
using System.Threading.Tasks;
using FluentAssertions;
using Maximus.AI;
using Maximus.Predictive;
using Maximus.Reporting.Engine.Analytics;
using Maximus.Reporting.Engine.Configuration;
using Maximus.Reporting.Engine.Logbooks;
using Maximus.Reporting.Engine.Models;
using Xunit;

namespace Maximus.Reporting.Tests;

public sealed class Phase9AiAndPredictiveTests
{
    [Fact]
    public void SensitiveDataRedactor_StripsSecrets_ConnectionStrings_AndEmails()
    {
        const string raw = "Check Server=10.1.2.3;Database=Maximus;User Id=sa;Password=Secret!123;Bearer abc.def.ghi contact qa@pharma.com";
        var redacted = SensitiveDataRedactor.Redact(raw);

        redacted.Should().NotContain("Secret!123");
        redacted.Should().NotContain("abc.def.ghi");
        redacted.Should().NotContain("qa@pharma.com");
        redacted.Should().Contain("[REDACTED]");
        redacted.Should().Contain("[REDACTED_EMAIL]");
    }

    [Fact]
    public async Task AiReportingAssistant_SearchesCatalog_RedactsAudit_AndRequiresHumanReview()
    {
        var ai = new AiReportingAssistantService(new AiProviderConfig { ProviderKind = AiProviderKind.LocalOffline });
        var catalog = new List<ReportCatalogEntry>();
        catalog.AddRange(LogbookPresetCatalog.GetCatalogEntries());
        catalog.AddRange(EnergyOeePresetCatalog.GetCatalogEntries());

        var matches = ai.SearchReportsByNaturalLanguage("show me cleaning logbook", catalog, "qa1");
        matches.Should().NotBeEmpty();
        matches[0].ReportKey.Should().Be("LOGBOOK_CLEANING");

        var dt = new DataTable("EnergyShift");
        dt.Columns.Add("AvgPf", typeof(double));
        dt.Rows.Add(0.81); // triggers < 0.90 rule

        var payload = new UniversalReportPayload
        {
            ReportKey = "EMS_SHIFT",
            DisplayTitle = "Shift Energy",
            BatchId = "Server=1.2.3.4;Database=Prod;Password=TopSecret;",
            Template = EnergyOeePresetCatalog.CreateEnergyShiftTemplate(),
            DynamicTables = new Dictionary<string, DataTable>(StringComparer.OrdinalIgnoreCase) { ["EnergyShift"] = dt }
        };

        var insight = await ai.SummarizePayloadAsync(payload, "eng1");
        insight.IsAdvisoryOnly.Should().BeTrue();
        insight.RequiresHumanReview.Should().BeTrue();
        insight.Highlights.Should().Contain(h => h.Contains("out-of-spec"));

        var audit = ai.GetAuditLog();
        audit.Should().Contain(a => a.FeatureName == "Summary" && !a.RedactedPrompt.Contains("TopSecret"));

        ai.MarkHumanReviewed(insight.AuditId, "qa1", "Accepted");
        audit.Should().Contain(a => a.Id == insight.AuditId && a.HumanReviewedBy == "qa1" && a.HumanDecision == "Accepted");
    }

    [Fact]
    public void PredictiveRegistry_And_Engine_DetectDriftAndAnomalies_StrictlyAdvisory()
    {
        var reg = new PredictiveModelRegistryService();
        var v1 = reg.RegisterVersion("TEMP-ANOMALY", PredictionKind.TempAnomaly, "FluidBedDryer", driftThreshold: 2.0);
        reg.ValidateModel("TEMP-ANOMALY", v1.Version, 0.94);

        var baseline = new[] { 60.0, 60.5, 59.8, 60.2, 60.1 };
        var shifted = new[] { 68.5, 69.0, 68.8 };

        var drift = reg.EvaluateDrift("TEMP-ANOMALY", v1.Version, baseline, shifted);
        drift.DriftDetected.Should().BeTrue();
        drift.DriftZScore.Should().BeGreaterThan(2.0);

        var engine = new PredictiveAnalyticsEngine();
        var anomaly = engine.DetectSeriesAnomaly("TEMP-ANOMALY", v1.Version, "FBD-01", PredictionKind.TempAnomaly, baseline, 72.0);
        anomaly.IsAdvisoryOnly.Should().BeTrue();
        anomaly.CanModifyValidatedProcess.Should().BeFalse();
        anomaly.Severity.Should().Be("HighRisk");

        var risk = engine.EvaluateFailureRisk("RISK-01", 1, "CCS-720", motorCurrentRatio: 1.25, tempRiseRatio: 1.30, alarmFrequencyPerShift: 8);
        risk.IsAdvisoryOnly.Should().BeTrue();
        risk.Score.Should().BeGreaterThan(0.4);

        var forecast = engine.ForecastProduction("FC-01", 1, "TP-01", new[] { 100.0, 110.0, 120.0 });
        forecast.ForecastValue.Should().Be(120.0);

        engine.MarkReviewed(anomaly.AlertId, "eng1");
        engine.GetAlerts().Should().Contain(a => a.AlertId == anomaly.AlertId && a.HumanReviewedBy == "eng1");
    }
}
