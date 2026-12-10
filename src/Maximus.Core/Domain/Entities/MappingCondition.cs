namespace Maximus.Core.Domain.Entities;

/// <summary>
/// Single predicate in a multi-condition gate evaluated before OnInterval, OnTrigger, or OnChange fires.
/// </summary>
public sealed class MappingCondition
{
    public string TagKey { get; set; } = string.Empty;
    /// <summary>Supported: ==, !=, >, >=, &lt;, &lt;=, Between, In, NotIn</summary>
    public string Operator { get; set; } = "==";
    public string Value { get; set; } = string.Empty;
    public string? Value2 { get; set; }
}

/// <summary>
/// Runtime telemetry for a DynamicMappingSink RowGroup showing last fire/skip decisions.
/// </summary>
public sealed record TriggerDiagnosticSnapshot(
    string GroupKey,
    string TargetTable,
    string Trigger,
    DateTimeOffset LastEvaluatedUtc,
    DateTimeOffset? LastFiredUtc,
    string LastSkipReason,
    long FireCount,
    long SkipCount);
