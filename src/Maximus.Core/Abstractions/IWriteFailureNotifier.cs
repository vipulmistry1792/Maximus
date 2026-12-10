namespace Maximus.Core.Abstractions;

/// <summary>
/// Everything known about one failed batch-record write, passed to
/// <see cref="IWriteFailureNotifier"/>.
/// </summary>
/// <param name="TargetTable">BatchHistory | BatchSummary | Batch_Data_Prod | … </param>
/// <param name="RowGroup">The mapping row group (ProdBatch, CIPBatch, …), may be null.</param>
/// <param name="Operation">Insert | Update | Upsert | PostAction | Resolve.</param>
/// <param name="BatchId">The batch identity if it was resolvable, else null.</param>
/// <param name="Reason">Human-readable failure reason (exception message or diagnostic).</param>
/// <param name="ReasonCode">Numeric code for PLC tags that cannot take text. See
/// <see cref="WriteFailureReasonCodes"/>.</param>
public sealed record WriteFailureContext(
    string TargetTable,
    string? RowGroup,
    string Operation,
    string? BatchId,
    string Reason,
    int ReasonCode);

/// <summary>Numeric reason codes, for sites whose fault tag is an INT rather than a string.</summary>
public static class WriteFailureReasonCodes
{
    public const int Unknown = 0;
    /// <summary>The INSERT/UPDATE threw (constraint, type clash, connection, deadlock…).</summary>
    public const int SqlWriteFailed = 1;
    /// <summary>An UPDATE matched no row — the batch-start record is missing.</summary>
    public const int NoRowMatched = 2;
    /// <summary>The trigger fired but not a single column value could be resolved.</summary>
    public const int NoValuesResolved = 3;
    /// <summary>Table/column name rejected by the identifier allow-list.</summary>
    public const int UnsafeIdentifier = 4;
    /// <summary>The row committed but the handshake write back to the PLC failed.</summary>
    public const int PostActionFailed = 5;
    /// <summary>A configured key tag had no value, so the row could not be located.</summary>
    public const int KeyUnavailable = 6;
}

/// <summary>
/// Raises the plant-side and database-side alerts when a batch record cannot be written, and
/// clears them again on recovery. Implementations MUST NOT throw: they run inside the failure
/// path of the write pipeline, and an exception here would mask the original fault and abort
/// the store-and-forward that is protecting the data.
/// </summary>
public interface IWriteFailureNotifier
{
    /// <summary>
    /// A mapped write into <paramref name="context"/>.TargetTable failed. Writes the configured
    /// fault tag (so WinCC raises its own alarm) and inserts the AlarmHistory / EventHistory rows.
    /// Repeat failures of the same target inside the configured suppression window are collapsed.
    /// </summary>
    Task NotifyFailureAsync(WriteFailureContext context, CancellationToken ct);

    /// <summary>
    /// A write into this target succeeded. If a failure was outstanding, resets the fault tag
    /// and stamps ClearedUtc on the open alarm. A no-op when nothing was outstanding, so it is
    /// cheap to call after every successful write.
    /// </summary>
    Task NotifyRecoveryAsync(string targetTable, string? rowGroup, CancellationToken ct);
}
