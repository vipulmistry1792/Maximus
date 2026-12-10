namespace Maximus.Core.Domain.Entities;

/// <summary>
/// What the service must do when a mapped batch-record write FAILS — the mirror image of
/// <see cref="MappingPostAction"/>, which runs only on success.
///
/// <para>The legacy WinCC C-scripts had no failure path at all: if the SQL_INSERT threw, the
/// script logged to the diagnosis file and returned. The trigger tag was never reset, the
/// operator saw nothing, and the batch record was silently missing when the report was pulled
/// days later. For a 21 CFR Part 11 record that is the worst possible failure mode — a gap
/// nobody is told about.</para>
///
/// <para>A row here closes that gap on three fronts, any of which can be switched off:</para>
/// <list type="number">
///   <item><description><b>PLC / WinCC.</b> Write <see cref="FailureValue"/> to
///   <see cref="FailureTagKey"/>. That tag is an ordinary WinCC alarm-source bit, so WinCC
///   raises its own message on the operator station exactly as it does for any process alarm —
///   the operator does not have to be looking at this service to learn the record was lost.
///   Optionally a second tag (<see cref="ReasonTagKey"/>) carries the reason text/code for
///   display on the faceplate.</description></item>
///   <item><description><b>Database alert.</b> Insert an <c>AlarmHistory</c> row so the failure
///   appears in the ConfigUI active-alarm list AND inside the batch report's Batch Alarms page
///   for the affected batch — the report itself then declares that a record was lost, rather
///   than printing a clean page over a hole.</description></item>
///   <item><description><b>Event log.</b> Insert an <c>EventHistory</c> row for the engineering
///   trail, independent of the alarm lifecycle.</description></item>
/// </list>
///
/// <para><b>Matching.</b> A failure of (TargetTable, RowGroup) selects every enabled row whose
/// <see cref="TargetTable"/> matches case-insensitively and whose <see cref="RowGroup"/> is
/// either blank (= any group on that table) or an exact match. So one row can cover all four
/// Batch_Data_* groups, or a group can have its own dedicated fault bit.</para>
///
/// <para><b>Recovery.</b> When the same (table, group) next writes successfully the notifier
/// writes <see cref="ResetValue"/> back to the tag and stamps <c>ClearedUtc</c> on the open
/// alarm, so the fault is self-clearing and does not need a manual reset.</para>
/// </summary>
public class WriteFailureAction : EntityBase
{
    /// <summary>Friendly name shown in the UI, e.g. "BatchHistory write fault → WinCC".</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// The table whose write failure this row reacts to: BatchHistory, BatchSummary,
    /// Batch_Data_Prod, Batch_Data_CIP, Batch_Data_SIP, Batch_Data_Drain, …
    /// Matched case-insensitively against <see cref="TagWriteMapping.TargetTable"/>.
    /// </summary>
    public string TargetTable { get; set; } = string.Empty;

    /// <summary>
    /// Restrict to one row group (ProdBatch, CIPBatch, BatchHist, …). Blank/null means
    /// "any row group on this table", which is the normal setting.
    /// </summary>
    public string? RowGroup { get; set; }

    /// <summary>Logical machine recorded on the alarm/event rows.</summary>
    public string Machine { get; set; } = "CCS";

    public bool Enabled { get; set; } = true;

    // ------------------------------------------------------------------ 1. tag write
    /// <summary>
    /// The tag driven when the write fails (FK -> TagMaster.TagKey). This is normally an
    /// internal WinCC tag that already carries an alarm definition in Alarm Logging, so
    /// writing it raises a WinCC message. Blank = do not write any tag.
    /// </summary>
    public string? FailureTagKey { get; set; }

    /// <summary>Literal written to <see cref="FailureTagKey"/> on failure. Default "1".</summary>
    public string FailureValue { get; set; } = "1";

    /// <summary>Bool | Int | Double | String — how the literals are coerced before the OPC write.</summary>
    public string ValueType { get; set; } = "Int";

    /// <summary>Write <see cref="ResetValue"/> back to the tag on the next successful write.</summary>
    public bool ResetTagOnSuccess { get; set; } = true;

    /// <summary>Literal written on recovery. Default "0".</summary>
    public string ResetValue { get; set; } = "0";

    /// <summary>
    /// Optional second tag receiving the failure reason (usually a WinCC text tag shown on the
    /// fault faceplate). Truncated to <see cref="ReasonMaxLength"/> so a long SQL exception
    /// cannot overflow a fixed-length WinCC text tag and fail the write itself.
    /// </summary>
    public string? ReasonTagKey { get; set; }

    /// <summary>String | Int | Double | Bool — coercion for <see cref="ReasonTagKey"/>.
    /// With Int/Double the numeric <c>ReasonCode</c> is written instead of the text.</summary>
    public string ReasonValueType { get; set; } = "String";

    /// <summary>Hard cap on the reason text length written to the PLC. 0 = no truncation.</summary>
    public int ReasonMaxLength { get; set; } = 200;

    // ------------------------------------------------------------------ 2. database alert
    /// <summary>Insert an AlarmHistory row so the failure shows up in the UI and in reports.</summary>
    public bool RaiseDatabaseAlarm { get; set; } = true;

    /// <summary>Alarm class used for the generated row. Keep it distinct from process classes
    /// so an operator can filter "did we lose a record?" separately from plant alarms.</summary>
    public string AlarmClass { get; set; } = "Database";

    /// <summary>1 (lowest) .. 16 (highest). A lost GMP record is at the top by default.</summary>
    public int Priority { get; set; } = 16;

    /// <summary>
    /// Message template. Substituted at raise time:
    /// <c>{table} {group} {operation} {error} {batch} {machine} {time}</c>.
    /// </summary>
    public string MessageTemplate { get; set; } =
        "BATCH RECORD NOT SAVED — {operation} into {table} ({group}) failed for batch {batch}: {error}";

    /// <summary>Operator acknowledgement expected before the alarm leaves the active list.</summary>
    public bool RequiresAck { get; set; } = true;

    /// <summary>Stamp ClearedUtc on the open alarm when the same target writes successfully.</summary>
    public bool ClearAlarmOnSuccess { get; set; } = true;

    // ------------------------------------------------------------------ 3. event trail
    /// <summary>Also insert an EventHistory row (engineering trail, never auto-cleared).</summary>
    public bool WriteEventHistory { get; set; } = true;

    // ------------------------------------------------------------------ throttling
    /// <summary>
    /// Suppress repeats of the SAME failure for this many seconds. The dispatcher retries a
    /// failed sink under a Polly policy, so one lost batch produces several exceptions in a
    /// few seconds — without this the alarm list would fill with duplicates of one event.
    /// 0 = never suppress.
    /// </summary>
    public int RepeatSuppressionSeconds { get; set; } = 60;

    public string? ModifiedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
}
