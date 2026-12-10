using Maximus.Core.Enums;

namespace Maximus.Reporting.Desktop.Data;

/// <summary>
/// Read side for the reporting head. Lists batches for the browser grid and loads a
/// complete, structured <see cref="BatchReportModel"/> (plus its flattened
/// <see cref="BatchReportDataSet"/>) for a single batch.
///
/// <para>Reads run over the same <c>CcsDbContext</c> connection the service writes
/// through, so external <c>Batch_Data_*</c> rows, <c>BatchHistory</c>/<c>BatchSummary</c>
/// rows and <c>AlarmHistory</c> come from one consistent database. Only the audit trail
/// is fetched over a second connection, because it lives in the WinCC audit database.</para>
/// </summary>
public interface IBatchReportReader
{
    Task<IReadOnlyList<BatchListItem>> ListBatchesAsync(
        BatchReportType? recipeType, DateTime? fromLocal, DateTime? toLocal,
        string? search, int take, CancellationToken ct);

    /// <summary>
    /// Loads one batch. <paramref name="lotNo"/> and <paramref name="chargeNo"/> are part
    /// of the key because a Batch ID is only unique within a lot/charge on this line.
    /// Returns null when nothing matches in any source.
    /// </summary>
    Task<BatchReportModel?> LoadAsync(
        BatchReportType recipeType,
        string batchId,
        string? lotNo,
        CancellationToken ct);
    Task<bool> MarkBatchCheckedAsync(
        long batchId,
        string username,
        DateTime checkedDate,
        CancellationToken ct);

    Task<bool> MarkBatchApprovedAsync(
        long batchId,
        string username,
        DateTime approvedDate,
        CancellationToken ct);
    /// <summary>Distinct recipe types actually present in BatchHistory (for the filter).</summary>
    Task<IReadOnlyList<string>> ListRecipeTypesAsync(CancellationToken ct);
}
