using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Maximus.Reporting.BlenderWinCC.Data
{
    public interface IAlarmReader
    {
        bool HasAlarmQuery { get; }
        bool HasTrendQuery { get; }
        int AlarmOffsetMinutes { get; }
        string AlarmSourceDescription { get; }

        Task<IReadOnlyList<AlarmRow>> QueryAlarmsAsync(
            DateTime fromLocal, DateTime toLocal,
            string? batchId, string? lotNo, CancellationToken ct);

        Task<IReadOnlyList<ReasonForChangeRow>> QueryReasonsAsync(
            DateTime fromLocal, DateTime toLocal, CancellationToken ct);

        Task<IReadOnlyList<TrendRow>> QueryTrendsAsync(
            DateTime fromLocal, DateTime toLocal,
            string? batchId, string? lotNo, CancellationToken ct);

        Task<IReadOnlyList<TrendRow>> QueryTrendsAsync(
            DateTime fromLocal, DateTime toLocal,
            string? batchId, string? lotNo, string? recipeType, CancellationToken ct);
    }
}
