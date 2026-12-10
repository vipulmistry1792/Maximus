namespace Maximus.Reporting.Desktop.Data;

/// <summary>
/// Read side for the data that lives in the <b>CCS data-service database</b> and feeds
/// the batch report's Batch Alarms page and trend chart pages.
///
/// <para><b>Deliberately separate from <see cref="IAuditTrailReader"/>.</b> The two
/// sources are different databases with different time bases, and conflating them is the
/// classic way a batch record ends up with alarms and audit entries that are 5½ hours
/// apart:</para>
/// <list type="bullet">
///   <item><description><b>Alarms</b> — this interface, <c>dbo.AlarmHistory</c> in the CCS
///   database, windowed on the batch start/end in <b>LOCAL</b> time
///   (<c>Ccs:Database:AlarmOffsetMinutes</c>, default <c>0</c>).</description></item>
///   <item><description><b>Audit</b> — <see cref="IAuditTrailReader"/>,
///   <c>dbo.cl_traildata</c> in the WinCC audit database, windowed on the same batch
///   start/end but shifted by <c>-330</c> minutes onto the stored UTC basis.</description></item>
/// </list>
///
/// <para>Both readers are best-effort: a missing table, an unreachable database or a
/// blank query yields an empty list rather than an exception, and the corresponding
/// report section still prints with its headers and a "no data" line.</para>
/// </summary>
public interface IAlarmReader
{
    /// <summary>True when an alarm query is configured.</summary>
    bool HasAlarmQuery { get; }

    /// <summary>True when a trend query is configured.</summary>
    bool HasTrendQuery { get; }

    /// <summary>Offset (minutes) applied to the local window for the alarm source. 0 = local.</summary>
    int AlarmOffsetMinutes { get; }

    /// <summary>Human-readable description of the alarm source, printed on the report for QA.</summary>
    string AlarmSourceDescription { get; }

    /// <summary>
    /// Alarms raised between <paramref name="fromLocal"/> and <paramref name="toLocal"/>,
    /// newest first, matching the ordering of the legacy Batch Alarms page.
    /// </summary>
    Task<IReadOnlyList<AlarmRow>> QueryAlarmsAsync(
        DateTime fromLocal, DateTime toLocal,
        string? batchId, string? lotNo, CancellationToken ct);
    Task<IReadOnlyList<ReasonForChangeRow>> QueryReasonsAsync(
        DateTime fromLocal,
        DateTime toLocal,
        CancellationToken ct);
    /// <summary>Sampled process values for the trend chart pages, capped by MaxTrendRows.</summary>
    Task<IReadOnlyList<TrendRow>> QueryTrendsAsync(
        DateTime fromLocal, DateTime toLocal,
        string? batchId, string? lotNo, CancellationToken ct);
}
