namespace Maximus.Core.Domain.Entities;

/// <summary>
/// A tag write performed AFTER a mapped row is successfully inserted — the second half of the
/// WinCC handshake. The legacy C-scripts did exactly this:
///
///   BatchHistory : insert into UA#History  -> set EditStartTime = 1
///                                          -> reset StartTimeActionSummary = 0
///   BatchSummary : insert into UA#Summary  -> reset SummaryInsertEntry = 0
///
/// Without this the PLC would never learn the row landed, and would re-fire the trigger.
/// Actions run in Order, and only if the insert committed — so a failed write never
/// acknowledges a batch that was not stored.
/// </summary>
public class MappingPostAction : EntityBase
{
    /// <summary>Friendly name, e.g. "Reset StartTimeActionSummary".</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Which row-write this follows: must match TagWriteMapping.TargetTable + RowGroup.</summary>
    public string TargetTable { get; set; } = string.Empty;
    public string? RowGroup { get; set; }

    /// <summary>The tag to write back to (FK -> TagMaster.TagKey).</summary>
    public string TagKey { get; set; } = string.Empty;

    /// <summary>The literal value to write, e.g. "0" or "1" or "true".</summary>
    public string Value { get; set; } = "0";

    /// <summary>Bool | Int | Double | String — how Value is coerced before the OPC write.</summary>
    public string ValueType { get; set; } = "Int";

    /// <summary>Execution order within the group (ascending).</summary>
    public int Order { get; set; }

    public bool Enabled { get; set; } = true;

    public string? ModifiedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
}
