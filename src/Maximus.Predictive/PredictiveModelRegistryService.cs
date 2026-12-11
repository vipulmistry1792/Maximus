using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace Maximus.Predictive;

/// <summary>
/// Manages predictive model versions, GAMP validation statuses, and baseline-vs-live drift monitoring.
/// </summary>
public sealed class PredictiveModelRegistryService
{
    private readonly ConcurrentDictionary<string, List<PredictiveModelDescriptor>> _models =
        new(StringComparer.OrdinalIgnoreCase);

    public PredictiveModelDescriptor RegisterVersion(
        string modelKey,
        PredictionKind type,
        string equipmentCategory,
        double driftThreshold = 2.0)
    {
        var list = _models.GetOrAdd(modelKey.Trim(), _ => new List<PredictiveModelDescriptor>());
        lock (list)
        {
            int nextVer = list.Count == 0 ? 1 : list.Max(m => m.Version) + 1;
            var model = new PredictiveModelDescriptor
            {
                ModelKey = modelKey.Trim(),
                Version = nextVer,
                PredictionType = type,
                EquipmentCategory = equipmentCategory,
                ValidationStatus = ModelValidationStatus.Draft,
                DriftThreshold = driftThreshold
            };
            list.Add(model);
            return model;
        }
    }

    public PredictiveModelDescriptor ValidateModel(string modelKey, int version, double accuracyScore)
    {
        var model = GetVersion(modelKey, version);
        model.AccuracyScore = accuracyScore;
        model.ValidationStatus = ModelValidationStatus.Validated;
        return model;
    }

    public DriftEvaluationResult EvaluateDrift(
        string modelKey,
        int version,
        IReadOnlyList<double> baselineValues,
        IReadOnlyList<double> liveValues)
    {
        var model = GetVersion(modelKey, version);
        if (baselineValues == null || baselineValues.Count < 2 || liveValues == null || liveValues.Count == 0)
            return new DriftEvaluationResult { ModelKey = modelKey, Version = version, Threshold = model.DriftThreshold, Message = "Insufficient samples." };

        double baseMean = baselineValues.Average();
        double baseVar = baselineValues.Sum(x => Math.Pow(x - baseMean, 2)) / (baselineValues.Count - 1);
        double baseStd = Math.Max(1e-6, Math.Sqrt(baseVar));

        double liveMean = liveValues.Average();
        double z = Math.Round(Math.Abs(liveMean - baseMean) / baseStd, 3);
        bool drifted = z >= model.DriftThreshold;

        model.LastDriftScore = z;
        model.LastEvaluatedUtc = DateTimeOffset.UtcNow;

        return new DriftEvaluationResult
        {
            ModelKey = modelKey,
            Version = version,
            DriftZScore = z,
            Threshold = model.DriftThreshold,
            DriftDetected = drifted,
            Message = drifted
                ? $"Model drift detected (|Z|={z} >= {model.DriftThreshold}). Re-validation recommended."
                : $"Model within baseline (|Z|={z} < {model.DriftThreshold})."
        };
    }

    public PredictiveModelDescriptor GetVersion(string modelKey, int version)
    {
        if (!_models.TryGetValue(modelKey.Trim(), out var list))
            throw new KeyNotFoundException($"Model '{modelKey}' not registered.");
        lock (list)
        {
            return list.FirstOrDefault(m => m.Version == version)
                   ?? throw new KeyNotFoundException($"Model '{modelKey}' v{version} not found.");
        }
    }

    public IReadOnlyList<PredictiveModelDescriptor> ListAll() =>
        _models.Values.SelectMany(l => l).OrderBy(m => m.ModelKey).ThenByDescending(m => m.Version).ToList();
}
