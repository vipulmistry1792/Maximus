namespace Maximus.Reporting.Desktop.Configuration;

/// <summary>
/// Query settings for the data that comes out of the <b>CCS data-service database</b>
/// (the same database the Worker writes to), bound from the <c>"Ccs:Database"</c>
/// section of appsettings.json.
///
/// <para><b>Why this exists next to <see cref="AuditDatabaseOptions"/>.</b>
/// The batch report is fed by two physically different databases and they do NOT share
/// a time basis:</para>
/// <list type="bullet">
///   <item>
///     <description>
///       <b>Alarms</b> — CCS database (<c>dbo.AlarmHistory</c>), written by this
///       platform. Timestamps are already aligned with the batch window the operator
///       sees, so the alarm window is applied in <b>LOCAL</b> time and
///       <see cref="AlarmOffsetMinutes"/> defaults to <c>0</c>.
///     </description>
///   </item>
///   <item>
///     <description>
///       <b>Audit trail</b> — separate WinCC audit database (<c>dbo.cl_traildata</c>),
///       stored in UTC. That window is shifted by
///       <see cref="AuditDatabaseOptions.UtcOffsetMinutes"/> (<c>-330</c> for IST).
///     </description>
///   </item>
/// </list>
///
/// <para><b>Parameters supplied to every query here</b> (identical to the audit reader,
/// so a site can move a query between the two without editing parameter names):</para>
/// <list type="bullet">
///   <item><description><c>@BatchStart</c>    DateTime — batch start, local wall clock.</description></item>
///   <item><description><c>@BatchStop</c>     DateTime — batch end,   local wall clock.</description></item>
///   <item><description><c>@AuditStart</c>    DateTime — alias of <c>@BatchStart</c>.</description></item>
///   <item><description><c>@AuditStop</c>     DateTime — alias of <c>@BatchStop</c>.</description></item>
///   <item><description><c>@OffsetMinutes</c> int      — the offset for THIS source.</description></item>
///   <item><description><c>@BatchId</c>       string   — the batch key, for site queries that filter on it.</description></item>
///   <item><description><c>@LotNo</c> / <c>@ChargeNo</c> double? — batch discriminators.</description></item>
///   <item><description><c>@MaxRows</c>       int      — <see cref="MaxTrendRows"/>, for TOP(@MaxRows).</description></item>
/// </list>
///
/// <para><b>Required column aliases</b> (extra columns are ignored, missing ones are blank):</para>
/// <list type="bullet">
///   <item><description>Alarms → <c>[Date] [Time] [Type] [Status] [Message text] [Source] [Priority] [User]</c></description></item>
///   <item><description>Trends → <c>[Time] [Tag] [Value] [Units] [Description]</c></description></item>
/// </list>
/// </summary>
public sealed class BatchDataOptions
{
    public const string SectionName = "Ccs:Database";

    /// <summary>SqlServer | PostgreSql | Sqlite | MySql — mirrors <c>Ccs:Database:Provider</c>.</summary>
    public string Provider { get; set; } = "SqlServer";

    /// <summary>Mirrors <c>Ccs:Database:ConnectionString</c>. Not used directly (the readers
    /// borrow the live <c>CcsDbContext</c> connection) but kept so the section binds cleanly.</summary>
    public string ConnectionString { get; set; } = string.Empty;

    public int CommandTimeoutSeconds { get; set; } = 60;

    /// <summary>
    /// Minutes added to the local window before comparing against the stored alarm
    /// timestamp. <b>0 = the alarm log is already on the operator's local clock</b>,
    /// which is the documented behaviour for this platform's <c>AlarmHistory</c> table
    /// and what the site asked for ("alarm local time"). Set to <c>-330</c> only if you
    /// repoint <see cref="AlarmsQuery"/> at a UTC-stored alarm archive.
    /// </summary>
    public int AlarmOffsetMinutes { get; set; } = 0;

    /// <summary>
    /// Batch-alarm query against the CCS database. Projects exactly the columns the
    /// legacy WinCC "Batch Alarms" page prints: Date, Time, Type, Status, Message text.
    /// Source / Priority / User are carried in the dataset for Crystal Reports even
    /// though the built-in DevExpress layout does not print them.
    ///
    /// <c>Status</c> follows the WinCC convention: <c>+</c> = came in (raised),
    /// <c>-</c> = went out (cleared/acknowledged). Ordered newest-first, matching the
    /// sample reports.
    /// </summary>
    public string AlarmsQuery { get; set; } =
        "SELECT " +
        "CONVERT(varchar(10), DATEADD(MINUTE, -@OffsetMinutes, CAST(a.RaisedUtc AS datetime2)), 103) AS [Date], " +
        "CONVERT(varchar(8),  DATEADD(MINUTE, -@OffsetMinutes, CAST(a.RaisedUtc AS datetime2)), 108) AS [Time], " +
        "ISNULL(NULLIF(LTRIM(RTRIM(a.AlarmClass)), ''), 'Alarm') AS [Type], " +
        "CASE WHEN a.ClearedUtc IS NULL THEN '+' ELSE '-' END AS [Status], " +
        "a.Message AS [Message text], " +
        "a.TagName AS [Source], " +
        "CAST(a.Priority AS varchar(10)) AS [Priority], " +
        "a.AckedBy AS [User] " +
        "FROM [dbo].[AlarmHistory] a " +
        "WHERE CAST(a.RaisedUtc AS datetime2) >= DATEADD(MINUTE, @OffsetMinutes, @BatchStart) " +
        "AND CAST(a.RaisedUtc AS datetime2) <= DATEADD(MINUTE, @OffsetMinutes, @BatchStop) " +
        "ORDER BY a.RaisedUtc DESC";

    /// <summary>Same meaning as <see cref="AlarmOffsetMinutes"/>, for the trend archive.</summary>
    public int TrendOffsetMinutes { get; set; } = 0;

    /// <summary>
    /// Trend/tag-log query against the CCS database. Drives the one-chart-per-tag trend
    /// pages. <c>Description</c> is optional and is printed after the tag name in the
    /// chart title (e.g. "TT-02 Outlet Temperature"), matching the legacy reports.
    /// </summary>
    public string TrendsQuery { get; set; } =
        "SELECT  " +
        "t.TagName AS [Tag], " +
        "CONVERT(varchar(19), DATEADD(MINUTE, -@OffsetMinutes, CAST(t.SourceTimestampUtc AS datetime2)), 120) AS [Time], " +
        "t.Value AS [Value], " +
        "m.Units AS [Units], " +
        "m.Name AS [Description] " +
        "FROM [dbo].[TagHistory] t " +
        "LEFT JOIN [dbo].[TagMaster] m ON m.TagKey = t.TagName " +
        "WHERE t.Value IS NOT NULL " +
        "AND CAST(t.SourceTimestampUtc AS datetime2) >= DATEADD(MINUTE, @OffsetMinutes, @BatchStart) " +
        "AND CAST(t.SourceTimestampUtc AS datetime2) <= DATEADD(MINUTE, @OffsetMinutes, @BatchStop) " +
        "ORDER BY t.SourceTimestampUtc, t.TagName";

    /// <summary>Hard cap on trend rows pulled per batch (also bound as <c>@MaxRows</c>).</summary>
    public int MaxTrendRows { get; set; } = 5000;

    /// <summary>Maximum number of distinct tags that get their own chart page.</summary>
    public int MaxTrendSeries { get; set; } = 12;

    /// <summary>
    /// Optional explicit ordering / whitelist of trend tags. When non-empty only these
    /// tags produce chart pages, in this order — which is how the legacy report always
    /// prints PT-01, TT-02, TT-01, TT-03 in the same sequence regardless of what else
    /// happened to be logged.
    /// </summary>
    public List<string> TrendTagOrder { get; set; } = new();

    public bool HasAlarms => !string.IsNullOrWhiteSpace(AlarmsQuery);
    public bool HasTrends => !string.IsNullOrWhiteSpace(TrendsQuery);
}
