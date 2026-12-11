using System;
using System.Collections.Generic;

namespace Maximus.DigitalTwin;

public enum TwinNodeType
{
    Plant,
    Area,
    Line,
    Machine,
    SubUnit
}

public enum TwinDataQuality
{
    Good,
    Uncertain,
    Bad,
    Stale
}

public sealed class TwinTagBinding
{
    public string PropertyKey { get; set; } = string.Empty;
    public string DataSourceKey { get; set; } = "Maximus_Primary";
    public string SourceTagOrColumn { get; set; } = string.Empty;
    public string? Units { get; set; }
    public double? LowLimit { get; set; }
    public double? HighLimit { get; set; }
    public int StaleThresholdSeconds { get; set; } = 120;
}

public sealed class TwinNodeDefinition
{
    public string TwinKey { get; set; } = string.Empty;
    public string? ParentTwinKey { get; set; }
    public string? EquipmentCode { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public TwinNodeType NodeType { get; set; } = TwinNodeType.Machine;
    public int StaleThresholdSeconds { get; set; } = 120;
    public long? SiteConfigurationId { get; set; }
    public bool IsReadOnly { get; } = true; // Strictly read-only: no PLC writes
    public List<TwinTagBinding> TagBindings { get; set; } = new();
}

public sealed class TwinHierarchyNode
{
    public TwinNodeDefinition Node { get; set; } = new();
    public List<TwinHierarchyNode> Children { get; set; } = new();
}

public sealed class TwinTelemetrySample
{
    public string TwinKey { get; set; } = string.Empty;
    public string PropertyKey { get; set; } = string.Empty;
    public double Value { get; set; }
    public TwinDataQuality RawQuality { get; set; } = TwinDataQuality.Good;
    public DateTimeOffset TimestampUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class TwinTagSnapshot
{
    public string PropertyKey { get; set; } = string.Empty;
    public double? Value { get; set; }
    public string? Units { get; set; }
    public TwinDataQuality EffectiveQuality { get; set; } = TwinDataQuality.Stale;
    public bool IsOutOfSpec { get; set; }
    public DateTimeOffset? TimestampUtc { get; set; }
}

public sealed class TwinStateSnapshot
{
    public string TwinKey { get; set; } = string.Empty;
    public string? EquipmentCode { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public bool IsReadOnly { get; } = true;
    public bool HasStaleData { get; set; }
    public int ActiveAlarmCount { get; set; }
    public double? CurrentKw { get; set; }
    public double? EnergyKwhToday { get; set; }
    public string HealthState { get; set; } = "Normal"; // Normal | Alarm | OutOfSpec | Stale
    public DateTimeOffset CapturedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public List<TwinTagSnapshot> Tags { get; set; } = new();
}

public sealed class TwinPlaybackFrame
{
    public DateTimeOffset FrameTimestampUtc { get; set; }
    public TwinStateSnapshot State { get; set; } = new();
}
