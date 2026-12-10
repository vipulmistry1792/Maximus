namespace Maximus.Core.Domain.Entities;

/// <summary>
/// Declares WHERE a tag's value goes in the database: the target table, the target column,
/// and whether that is an INSERT of a new row or an UPDATE of an existing one. This is the
/// configuration-driven replacement for the hand-written WinCC SQL_INSERT / batch-report
/// VBScript — the operator picks a tag, a table and a column in the Configuration UI, and
/// the DynamicMappingSink performs the write with no code change.
///
/// Grouping: mappings that share a (TargetTable, RowGroup) are written as ONE row —
/// e.g. all six instrument values for a batch land in a single Batch_Data_Prod row.
/// </summary>
public class TagWriteMapping : EntityBase
{
    /// <summary>Friendly name shown in the UI, e.g. "Prod batch — PT01 average".</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>FK -> TagMaster.TagKey — the source of the value (when SourceType = Tag).</summary>
    public string? TagKey { get; set; } = string.Empty;

    /// <summary>
    /// Where the column's value comes from:
    ///   Tag      — read it from TagKey (the normal case),
    ///   Constant — a fixed literal from ConstantValue (e.g. Checked_By = 'Pending'),
    ///   Now      — the current timestamp, shared across the whole row so that columns like
    ///              StartTimeAlarm and EndTimeAlarm get the SAME value (both are NOT NULL).
    /// </summary>
    public string SourceType { get; set; } = "Tag";

    /// <summary>Literal written when SourceType = Constant.</summary>
    public string? ConstantValue { get; set; }

    /// <summary>Format for SourceType = Now (default ISO-8601). WinCC used 'yyyy-MM-dd HH:mm:ss'.</summary>
    public string? TimestampFormat { get; set; }

    /// <summary>Destination table, e.g. TagHistory, Batch_Data_Prod, Alarm_Table.</summary>
    public string TargetTable { get; set; } = string.Empty;

    /// <summary>Destination column, e.g. PT01_Avg.</summary>
    public string TargetColumn { get; set; } = string.Empty;

    /// <summary>Insert | Update | Upsert — what the sink does when this mapping fires.</summary>
    public string Operation { get; set; } = "Insert";

    /// <summary>
    /// For Update/Upsert: the column used to locate the row (e.g. BatchId), and the tag whose
    /// value supplies the key (e.g. Maximus.BatchID). Ignored for plain Insert.
    /// </summary>
    public string? KeyColumn { get; set; }
    public string? KeyTagKey { get; set; }

    /// <summary>
    /// Mappings with the same RowGroup + TargetTable are combined into a single row, so a
    /// batch record is written once with all its columns rather than one row per tag.
    /// </summary>
    public string? RowGroup { get; set; }

    /// <summary>
    /// When the write fires:
    ///   OnChange   — every accepted reading (post-deadband),
    ///   OnBatchEnd — when the batch-end trigger tag goes true,
    ///   OnInterval — every IntervalMs,
    ///   OnTrigger  — when TriggerTagKey becomes true.
    /// </summary>
    public string Trigger { get; set; } = "OnChange";
    public string? TriggerTagKey { get; set; }
    /// <summary>
    /// Edge or change mode when <see cref="Trigger"/> is <c>OnTrigger</c> or <c>OnBatchEnd</c>:
    /// <c>Rising</c> (0 -> 1), <c>Falling</c> (1 -> 0), <c>RisingAndFalling</c> (0 &lt;-&gt; 1), or <c>AnyChange</c>.
    /// </summary>
    public string TriggerEdgeMode { get; set; } = "Rising";
    public int IntervalMs { get; set; } = 60000;

    /// <summary>
    /// OnInterval only: read the period from a PLC tag instead of the static IntervalMs.
    /// The tag's value is interpreted via IntervalTagUnit (Seconds by default), so an operator
    /// can retune logging from the HMI without touching the database. When null, IntervalMs wins.
    /// </summary>
    public string? IntervalTagKey { get; set; }

    /// <summary>Milliseconds | Seconds | Minutes — how to read IntervalTagKey's value.</summary>
    public string IntervalTagUnit { get; set; } = "Seconds";
    public string? EnableTagKey { get; set; }
    public double? EnableTagValue { get; set; }

    /// <summary>
    /// Enterprise multi-condition gate: JSON array of <see cref="MappingCondition"/> objects
    /// evaluated together using <see cref="ConditionLogic"/> ("AND" or "OR").
    /// Applies to OnInterval, OnTrigger, OnBatchEnd, and OnChange.
    /// </summary>
    public string? ConditionsJson { get; set; }
    /// <summary>AND | OR — how multiple conditions in <see cref="ConditionsJson"/> combine.</summary>
    public string ConditionLogic { get; set; } = "AND";
    /// <summary>Minimum continuous duration (ms) conditions/trigger must hold true before firing.</summary>
    public int DwellMs { get; set; }
    /// <summary>Minimum gap (ms) after a successful write before this RowGroup can fire again.</summary>
    public int CooldownMs { get; set; }
    /// <summary>OnChange only: force a heartbeat write after this many ms of unchanged values (0 = disabled).</summary>
    public int HeartbeatIntervalMs { get; set; }
    /// <summary>OnTrigger / OnBatchEnd: ignore an already-high bit on the first reading after startup/reconnect.</summary>
    public bool SuppressStartupEdge { get; set; }
    /// <summary>
    /// Idempotency guard (21 CFR Part 11): before an Insert, skip the row if one already exists
    /// whose IdempotencyColumns all match the values about to be written. This prevents a
    /// duplicate batch record when the row committed but the trigger-reset write back to the PLC
    /// failed and the PLC re-fired. Comma-separated, e.g. "Batch_ID,StartTime". Null = no guard.
    /// </summary>
    public string? IdempotencyColumns { get; set; }

    /// <summary>
    /// Which aggregate of the tag to write when the trigger is not per-reading:
    /// Last | Min | Max | Avg | First | Count — matches the WinCC Min/Max/Avg summary model.
    /// </summary>
    public string Aggregate { get; set; } = "Last";

    /// <summary>Optional linear scaling applied before the write: (value * Scale) + Offset.</summary>
    public double Scale { get; set; } = 1.0;
    public double Offset { get; set; }

    /// <summary>.NET format string for text targets, e.g. "0.00".</summary>
    public string? FormatString { get; set; }

    /// <summary>Only write when the reading quality is Good.</summary>
    public bool GoodQualityOnly { get; set; } = true;

    public bool Enabled { get; set; } = true;

    public string? ModifiedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
}
