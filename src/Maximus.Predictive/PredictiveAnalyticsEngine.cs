using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace Maximus.Predictive;

/// <summary>
/// Advisory predictive analytics engine for equipment failure risk, temperature/energy anomalies,
/// downtime prediction, and production forecasting. Never modifies validated manufacturing parameters.
/// </summary>
public sealed class PredictiveAnalyticsEngine
{
    private readonly ConcurrentQueue<PredictiveAdvisoryOutput> _alerts = new();
    private long _nextId = 1;

    public PredictiveAdvisoryOutput DetectSeriesAnomaly(
        string modelKey,
        int modelVersion,
        string equipmentCode,
        PredictionKind kind,
        IReadOnlyList<double> baselineSamples,
        double latestReading,
        double zThreshold = 2.5)
    {
        double mean = baselineSamples.Count > 0 ? baselineSamples.Average() : latestReading;
        double std = baselineSamples.Count > 1
            ? Math.Max(1e-6, Math.Sqrt(baselineSamples.Sum(x => Math.Pow(x - mean, 2)) / (baselineSamples.Count - 1)))
            : 1.0;

        double z = Math.Round(Math.Abs(latestReading - mean) / std, 3);
        string severity = z >= zThreshold * 1.5 ? "HighRisk" : (z >= zThreshold ? "Warning" : "Advisory");

        var output = new PredictiveAdvisoryOutput
        {
            AlertId = System.Threading.Interlocked.Increment(ref _nextId),
            ModelKey = modelKey,
            ModelVersion = modelVersion,
            EquipmentCode = equipmentCode,
            PredictionType = kind,
            Severity = severity,
            Score = z,
            ForecastValue = latestReading,
            Summary = z >= zThreshold
                ? $"Advisory anomaly detected on {equipmentCode}: value {latestReading:0.##} deviates {z:0.##}σ from baseline {mean:0.##}."
                : $"Telemetry normal on {equipmentCode}: value {latestReading:0.##} ({z:0.##}σ from baseline {mean:0.##}).",
            RecommendedAction = z >= zThreshold
                ? "Schedule preventive inspection; human engineering review required before any action."
                : "No maintenance intervention indicated."
        };

        _alerts.Enqueue(output);
        return output;
    }

    public PredictiveAdvisoryOutput EvaluateFailureRisk(
        string modelKey,
        int modelVersion,
        string equipmentCode,
        double motorCurrentRatio,
        double tempRiseRatio,
        double alarmFrequencyPerShift)
    {
        double rawScore = (0.4 * Math.Max(0, motorCurrentRatio - 0.8))
                        + (0.35 * Math.Max(0, tempRiseRatio - 0.8))
                        + (0.25 * Math.Min(1.0, alarmFrequencyPerShift / 10.0));
        double risk = Math.Round(Math.Min(1.0, Math.Max(0.0, rawScore)), 3);
        string severity = risk >= 0.7 ? "HighRisk" : (risk >= 0.4 ? "Warning" : "Advisory");

        var output = new PredictiveAdvisoryOutput
        {
            AlertId = System.Threading.Interlocked.Increment(ref _nextId),
            ModelKey = modelKey,
            ModelVersion = modelVersion,
            EquipmentCode = equipmentCode,
            PredictionType = PredictionKind.FailureRisk,
            Severity = severity,
            Score = risk,
            Summary = $"Advisory failure risk score for {equipmentCode}: {risk:P1}.",
            RecommendedAction = risk >= 0.4
                ? "Advisory: Inspect bearings/seals and review maintenance logbook."
                : "Low risk; continue normal monitoring."
        };
        _alerts.Enqueue(output);
        return output;
    }

    public PredictiveAdvisoryOutput ForecastProduction(
        string modelKey,
        int modelVersion,
        string equipmentCode,
        IReadOnlyList<double> recentBatchOrShiftOutputs)
    {
        double avg = recentBatchOrShiftOutputs.Count > 0 ? recentBatchOrShiftOutputs.Average() : 0;
        double slope = 0;
        if (recentBatchOrShiftOutputs.Count >= 2)
            slope = (recentBatchOrShiftOutputs[recentBatchOrShiftOutputs.Count - 1] - recentBatchOrShiftOutputs[0]) / (recentBatchOrShiftOutputs.Count - 1);

        double nextForecast = Math.Round(Math.Max(0, avg + slope), 2);
        var output = new PredictiveAdvisoryOutput
        {
            AlertId = System.Threading.Interlocked.Increment(ref _nextId),
            ModelKey = modelKey,
            ModelVersion = modelVersion,
            EquipmentCode = equipmentCode,
            PredictionType = PredictionKind.ProductionForecast,
            Severity = "Advisory",
            Score = Math.Round(slope, 3),
            ForecastValue = nextForecast,
            Summary = $"Advisory next-period production forecast for {equipmentCode}: {nextForecast:0.##} units.",
            RecommendedAction = "Planning reference only; does not alter validated recipe parameters."
        };
        _alerts.Enqueue(output);
        return output;
    }

    public void MarkReviewed(long alertId, string reviewerUserName)
    {
        if (string.IsNullOrWhiteSpace(reviewerUserName))
            throw new ArgumentException("Reviewer identity is required.", nameof(reviewerUserName));

        var alert = _alerts.FirstOrDefault(a => a.AlertId == alertId)
                    ?? throw new KeyNotFoundException($"Advisory alert {alertId} not found.");
        alert.HumanReviewedBy = reviewerUserName.Trim();
        alert.HumanReviewedAtUtc = DateTimeOffset.UtcNow;
    }

    public IReadOnlyList<PredictiveAdvisoryOutput> GetAlerts() => _alerts.ToList();
}
