namespace Maximus.Reporting.Desktop.Configuration;

/// <summary>
/// Connection + query settings for the audit/alarm/trend source, bound from the
/// "Ccs:AuditDatabase" section of appsettings.json. This is a SEPARATE database
/// from the CCS data-service database (typically the WinCC / SIMATIC runtime
/// database that holds <c>cl_traildata</c>), so it has its own connection string
/// and its own reader — it is never reached through CcsDbContext.
///
/// Time-zone handling: the operator picks the report window in LOCAL wall-clock time
/// in the UI, but <c>cl_traildata.DateTime</c> is stored in UTC. Each query therefore
/// shifts the two boundary parameters by <see cref="UtcOffsetMinutes"/> before the
/// comparison — e.g. <c>-330</c> for IST (UTC+05:30). The SELECT list still converts
/// the stored UTC value back to local for display via SWITCHOFFSET/SYSDATETIMEOFFSET.
///
/// The three queries are configuration-driven (no rebuild to retarget a table):
///   • <see cref="AuditQuery"/>  — always populated with the finalised cl_traildata query.
///   • <see cref="AlarmsQuery"/> — blank by default; paste the site's alarm-log query.
///   • <see cref="TrendsQuery"/> — blank by default; paste the site's tag-log query.
/// A blank query simply yields an empty section (the corresponding report band hides).
///
/// Every query receives the same three parameters:
///   @AuditStart    (DateTime, local)  — window start as picked in the UI
///   @AuditStop     (DateTime, local)  — window end   as picked in the UI
///   @OffsetMinutes (int)              — <see cref="UtcOffsetMinutes"/>
/// and must project these column aliases (extra columns are ignored):
///   Audit  → [Date] [Time] [Event] [Reason] [Old Value] [New Value] [User]
///   Alarms → [Date] [Time] [Priority] [Message] [State] [Source] [User]
///   Trends → [Time] [Tag] [Value] [Units]
/// </summary>
public sealed class AuditDatabaseOptions
{
    public const string SectionName = "Ccs:AuditDatabase";

    /// <summary>
    /// When false the whole feature is inert: the standalone Audit Report is still
    /// reachable but reports "audit database not configured", and the batch report's
    /// Audit/Alarms/Trends sections stay empty. Turn on once the connection string
    /// below points at the real WinCC audit database.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Only SqlServer is supported here on purpose: the cl_traildata query relies on
    /// T-SQL SWITCHOFFSET/SYSDATETIMEOFFSET/DATEADD, and WinCC audit databases are
    /// SQL Server. Kept as a field so the intent is explicit and validated at runtime.
    /// </summary>
    public string Provider { get; set; } = "SqlServer";

    /// <summary>Connection string for the audit database (NOT the CCS database).</summary>
    public string ConnectionString { get; set; } =
        "Server=localhost;Database=WinCC_Audit;Trusted_Connection=True;TrustServerCertificate=True;";

    public int CommandTimeoutSeconds { get; set; } = 60;

    /// <summary>
    /// Minutes added to the UI's local window boundaries to reach the UTC basis of the
    /// stored DateTime column. For India (IST, UTC+05:30) use <c>-330</c>. The value is
    /// passed to each query as the @OffsetMinutes parameter.
    /// </summary>
    public int UtcOffsetMinutes { get; set; } = -330;

    /// <summary>
    /// The finalised audit trail query. Identical projection to the site's existing
    /// report query; only the WHERE clause is parameterised (@AuditStart/@AuditStop
    /// shifted by @OffsetMinutes) so start/end come from the UI and stay injection-safe.
    /// </summary>
    public string AuditQuery { get; set; } =
        "SELECT [cl_traildata].*, " +
        "CONVERT(varchar(10), CONVERT(datetime, SWITCHOFFSET(CONVERT(datetimeoffset, cl_traildata.DateTime), DATENAME(TzOffset, SYSDATETIMEOFFSET()))), 103) AS [Date], " +
        "CONVERT(varchar(10), CONVERT(datetime, SWITCHOFFSET(CONVERT(datetimeoffset, cl_traildata.DateTime), DATENAME(TzOffset, SYSDATETIMEOFFSET()))), 108) AS [Time], " +
        "[Legacy_FieldName] AS [Event], [Reason], [OldValue] AS [Old Value], [NewValue] AS [New Value], [ApplicationUser] AS [User] " +
        "FROM [dbo].[cl_traildata] " +
        "WHERE cl_traildata.DateTime >= DATEADD(MINUTE, @OffsetMinutes, @AuditStart) " +
        "AND cl_traildata.DateTime <= DATEADD(MINUTE, @OffsetMinutes, @AuditStop) " +
        "AND [ApplicationUser] <> 'SYSTEM' " +
        "ORDER BY cl_traildata.DateTime";

    /// <summary>
    /// Alarm-log query. Blank by default — supply the site's WinCC alarm-logging query.
    /// Must project [Date] [Time] [Priority] [Message] [State] [Source] [User] and use
    /// the @AuditStart/@AuditStop/@OffsetMinutes parameters for windowing.
    /// </summary>
    public string AlarmsQuery { get; set; } = string.Empty;

    /// <summary>
    /// Tag-log / process-value query for the batch trend section. Blank by default.
    /// Must project [Time] [Tag] [Value] [Units] and use the @AuditStart/@AuditStop/
    /// @OffsetMinutes parameters. Keep it bounded (e.g. TOP N or a sampling interval)
    /// so a long batch does not print thousands of rows.
    /// </summary>
    public string TrendsQuery { get; set; } = string.Empty;

    /// <summary>Safety cap on trend rows rendered per batch (0 = unlimited).</summary>
    public int MaxTrendRows { get; set; } = 500;

    public bool HasAlarms => !string.IsNullOrWhiteSpace(AlarmsQuery);
    public bool HasTrends => !string.IsNullOrWhiteSpace(TrendsQuery);
}
