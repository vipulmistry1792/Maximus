
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Maximus.Reporting.BlenderWinCC.Data
{
    /// <summary>
    /// Read side for the WinCC embedded reporting control. Lists batches for the picker
    /// grid and loads a complete <see cref="BatchReportModel"/> for a single batch.
    ///
    /// This is a straight port of Maximus.Reporting.Desktop.Data.IBatchReportReader with the
    /// Recipe/Charge branches removed: CCS is single-mode, so a batch is uniquely keyed
    /// by (BatchId, LotNo).
    /// </summary>
    public interface IBatchReportReader
    {
        Task<IReadOnlyList<BatchListItem>> ListBatchesAsync(
            DateTime? fromLocal, DateTime? toLocal,
            string? search, int take, CancellationToken ct);

        Task<BatchReportModel?> LoadAsync(
            string batchId, string? lotNo, CancellationToken ct);

        Task<bool> MarkBatchCheckedAsync(
            long batchId, string username, string checkedDate, CancellationToken ct);

        Task<bool> MarkBatchApprovedAsync(
            long batchId, string username, string approvedDate, CancellationToken ct);
    }
}
