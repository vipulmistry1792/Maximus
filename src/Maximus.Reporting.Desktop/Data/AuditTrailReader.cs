using System.Data;
using Dapper;
using Microsoft.Data.SqlClient;
using Maximus.Reporting.Desktop.Configuration;

namespace Maximus.Reporting.Desktop.Data;

/// <summary>
/// Dapper reader for the separate WinCC audit database. Opens a fresh
/// <see cref="SqlConnection"/> per call (short-lived, pooled), runs the configured,
/// parameterised query, and projects rows by their column aliases so the SQL stays
/// editable in appsettings without a rebuild.
///
/// <para><b>Time zone.</b> The caller passes a LOCAL window — for a batch report that is
/// the batch's own start/end time. The reader forwards it as <c>@AuditStart</c> /
/// <c>@AuditStop</c> and passes <c>@OffsetMinutes</c> so the query itself shifts the
/// boundaries onto the stored UTC basis (<c>DATEADD(MINUTE, @OffsetMinutes, ...)</c>).
/// For IST that is <c>-330</c>. The SELECT list converts the stored UTC value back to
/// local for display, so the printed Date/Time columns are already correct and the
/// renderer never re-shifts them.</para>
///

/// for the alarm reader into <c>AuditQuery</c> (or vice versa) without renaming
/// parameters.</para>
/// </summary>
public sealed class AuditTrailReader : IAuditTrailReader
{
    private readonly AuditDatabaseOptions _opts;

    public AuditTrailReader(AuditDatabaseOptions opts) => _opts = opts;

    public bool IsConfigured =>
        _opts.Enabled &&
        !string.IsNullOrWhiteSpace(_opts.ConnectionString) &&
        !string.IsNullOrWhiteSpace(_opts.AuditQuery);

    public int UtcOffsetMinutes => _opts.UtcOffsetMinutes;

    public string SourceDescription =>
        $"Audit database ({DatabaseName()}) \u00B7 dbo.cl_traildata \u00B7 offset {_opts.UtcOffsetMinutes} min";

    private string DatabaseName()
    {
        try
        {
            return new SqlConnectionStringBuilder(_opts.ConnectionString).InitialCatalog is { Length: > 0 } db
                ? db
                : "unnamed";
        }
        catch { return "unparsed"; }
    }

    private void EnsureSqlServer()
    {
        var p = _opts.Provider.Trim().ToLowerInvariant();
        if (p is not ("sqlserver" or "mssql"))
            throw new NotSupportedException(
                $"The audit database provider '{_opts.Provider}' is not supported. " +
                "cl_traildata queries use T-SQL (SWITCHOFFSET/SYSDATETIMEOFFSET/DATEADD), " +
                "so the audit database must be SQL Server.");
    }

    private SqlConnection Open()
    {
        EnsureSqlServer();
        var conn = new SqlConnection(_opts.ConnectionString);
        conn.Open();
        return conn;
    }

    /// <summary>
    /// The parameter set every configurable query receives. Both naming conventions are
    /// bound so audit and alarm SQL are interchangeable.
    /// </summary>
    private DynamicParameters WindowParams(DateTime fromLocal, DateTime toLocal)
    {
        var p = new DynamicParameters();
        p.Add("AuditStart", fromLocal, DbType.DateTime2);
        p.Add("AuditStop", toLocal, DbType.DateTime2);
        p.Add("BatchStart", fromLocal, DbType.DateTime2);
        p.Add("BatchStop", toLocal, DbType.DateTime2);
        p.Add("OffsetMinutes", _opts.UtcOffsetMinutes, DbType.Int32);
        p.Add("MaxRows", _opts.MaxTrendRows <= 0 ? 100000 : _opts.MaxTrendRows, DbType.Int32);
        return p;
    }

    public async Task EnsureReachableAsync(CancellationToken ct)
    {
        if (!_opts.Enabled || string.IsNullOrWhiteSpace(_opts.ConnectionString))
            throw new InvalidOperationException(
                "The audit database is not configured. Set Ccs:AuditDatabase:Enabled=true and " +
                "provide a ConnectionString in appsettings.json.");

        EnsureSqlServer();
        await using var conn = new SqlConnection(_opts.ConnectionString);
        await conn.OpenAsync(ct);
    }

    // ---------------------------------------------------------------- audit
    public async Task<IReadOnlyList<AuditRow>> QueryAuditAsync(
        DateTime fromLocal, DateTime toLocal, CancellationToken ct)
    {
        if (!IsConfigured) return Array.Empty<AuditRow>();

        await using var conn = Open();
        var rows = await conn.QueryAsync(new CommandDefinition(
            _opts.AuditQuery, WindowParams(fromLocal, toLocal),
            commandTimeout: _opts.CommandTimeoutSeconds, cancellationToken: ct));

        var list = new List<AuditRow>();
        foreach (var r in rows)
        {
            var d = (IDictionary<string, object?>)r;
            var dateVal = Str(d, "Date");
            var timeVal = Str(d, "Time");
            if (string.IsNullOrWhiteSpace(dateVal) || string.IsNullOrWhiteSpace(timeVal))
            {
                var dtVal = Str(d, "DateTime");
                if (!string.IsNullOrWhiteSpace(dtVal) && DateTime.TryParse(dtVal, out var parsedDt))
                {
                    if (string.IsNullOrWhiteSpace(dateVal)) dateVal = parsedDt.ToString("dd.MM.yyyy");
                    if (string.IsNullOrWhiteSpace(timeVal)) timeVal = parsedDt.ToString("HH:mm:ss");
                }
            }

            list.Add(new AuditRow
            {
                ID = Str(d, "ID"),
                ProjectID = Str(d, "ProjectID"),
                ProjectName = Str(d, "ProjectName"),
                DateTime = Str(d, "DateTime"),
                TimeZoneOffset = Str(d, "TimeZoneOffset"),
                WindowsUser = Str(d, "WindowsUser"),
                ApplicationUser = Str(d, "ApplicationUser"),
                ComputerName = Str(d, "ComputerName"),
                CategoryID = Str(d, "CategoryID"),
                SubCategoryID = Str(d, "SubCategoryID"),
                TargetID = Str(d, "TargetID"),
                TargetName = Str(d, "TargetName"),
                SpecificChangeID = Str(d, "SpecificChangeID"),
                ModificationID = Str(d, "ModificationID"),
                OldValue = Str(d, "OldValue", "Old Value"),
                NewValue = Str(d, "NewValue", "New Value"),
                OperatorMsgID = Str(d, "OperatorMsgID"),
                Reason = Str(d, "Reason", "Action"),
                AuditType = Str(d, "AuditType"),
                Legacy_ProjectGUID = Str(d, "Legacy_ProjectGUID"),
                Legacy_DatabaseName = Str(d, "Legacy_DatabaseName"),
                Legacy_ApplicationName = Str(d, "Legacy_ApplicationName"),
                Legacy_TableName = Str(d, "Legacy_TableName"),
                Legacy_FieldName = Str(d, "Legacy_FieldName"),
                Legacy_EventType = Str(d, "Legacy_EventType"),
                Legacy_EventItem = Str(d, "Legacy_EventItem"),
                LocalIPAddress = Str(d, "LocalIPAddress"),
                RemoteIPAddress = Str(d, "RemoteIPAddress"),
                ProductName = Str(d, "ProductName"),
                ApplicationName = Str(d, "ApplicationName"),
                TrackingCheckSum = Str(d, "TrackingCheckSum"),
                TrailID = Str(d, "TrailID"),
                Misc = Str(d, "Misc"),

                DateText = dateVal,
                TimeText = timeVal,
                Event = Str(d, "Event", "TargetName", "Legacy_FieldName"),
                UserName = Str(d, "ApplicationUser", "User", "UserName", "WindowsUser"),
            });
        }
        return list;
    }

    // ---------------------------------------------------------------- helpers
    internal static object? Get(IDictionary<string, object?> row, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (row.TryGetValue(key, out var v)) return v;
            foreach (var kv in row)
                if (string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase))
                    return kv.Value;
        }
        return null;
    }

    internal static string? Str(IDictionary<string, object?> row, params string[] keys) =>
        ExternalBatchProjection.ToStringVal(Get(row, keys));
}
