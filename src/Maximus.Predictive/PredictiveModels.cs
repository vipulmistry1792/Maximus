using System;
using System.Collections.Generic;

namespace Maximus.Predictive;

public enum PredictionKind
{
    FailureRisk,
    TempAnomaly,
    EnergyAnomaly,
    Downtime,
    ProductionForecast
}

public enum ModelValidationStatus
{
    Draft,
    Validated,
    Retired
}

public sealed class PredictiveModelDescriptor
{
    public string ModelKey { get; set; } = string.Empty;
    public int Version { get; set; } = 1;
    public PredictionKind PredictionType { get; set; }
    public string EquipmentCategory { get; set; } = "General";
    public ModelValidationStatus ValidationStatus { get; set; } = ModelValidationStatus.Draft;
    public double? AccuracyScore { get; set; }
    public double DriftThreshold { get; set; } = 2.0;
    public double? LastDriftScore { get; set; }
    public DateTimeOffset? LastEvaluatedUtc { get; set; }
}

public sealed class DriftEvaluationResult
{
    public string ModelKey { get; set; } = string.Empty;
    public int Version { get; set; }
    public double DriftZScore { get; set; }
    public double Threshold { get; set; }
    public bool DriftDetected { get; set; }
    public string Message { get; set; } = string.Empty;
}

public sealed class PredictiveAdvisoryOutput
{
    public long AlertId { get; set; }
    public string ModelKey { get; set; } = string.Empty;
    public int ModelVersion { get; set; }
    public string EquipmentCode { get; set; } = string.Empty;
    public PredictionKind PredictionType { get; set; }
    public string Severity { get; set; } = "Advisory"; // Advisory | Warning | HighRisk
    public double Score { get; set; }
    public double? ForecastValue { get; set; }
    public string Summary { get; set; } = string.Empty;
    public string RecommendedAction { get; set; } = string.Empty;
    public bool IsAdvisoryOnly { get; } = true;
    public bool CanModifyValidatedProcess { get; } = false;
    public string? HumanReviewedBy { get; set; }
    public DateTimeOffset? HumanReviewedAtUtc { get; set; }
}
