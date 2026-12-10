namespace Maximus.Reporting.Desktop.Data;

/// <summary>
/// Read side for the <b>SEPARATE audit database</b> — the WinCC / SIMATIC runtime
/// database that holds <c>cl_traildata</c>. It never touches <c>CcsDbContext</c>: it
/// opens its own connection from <c>Ccs:AuditDatabase:ConnectionString</c>.
///
/// <para><b>Time basis.</b> Callers always pass a LOCAL wall-clock window — for the
/// batch report that window is the batch's own start and end time. The reader forwards
/// it as <c>@AuditStart</c>/<c>@AuditStop</c> together with
/// <c>@OffsetMinutes = Ccs:AuditDatabase:UtcOffsetMinutes</c> (<c>-330</c> for IST), and
/// the configured SQL shifts the boundaries onto the stored UTC basis before comparing.
/// Nothing in this class assumes a particular offset.</para>
///
/// <para>Alarms do <b>not</b> come from here — they come from the CCS database via
/// <see cref="IAlarmReader"/>, on the local clock.</para>
/// </summary>
public interface IAuditTrailReader
{
    /// <summary>True when the feature is enabled and a connection string is present.</summary>
    bool IsConfigured { get; }

    /// <summary>The offset (minutes) applied to the local window to reach the stored UTC basis.</summary>
    int UtcOffsetMinutes { get; }

    /// <summary>Human-readable description of the source, printed on the report for QA.</summary>
    string SourceDescription { get; }

    /// <summary>Throws if the audit database cannot be reached, so callers can report it.</summary>
    Task EnsureReachableAsync(CancellationToken ct);

    /// <summary>Audit-trail entries in [fromLocal, toLocal], excluding SYSTEM.</summary>
    Task<IReadOnlyList<AuditRow>> QueryAuditAsync(DateTime fromLocal, DateTime toLocal, CancellationToken ct);
}
