using Maximus.Configuration;
using Maximus.Infrastructure.Sql.Context;
using Maximus.Reporting.Desktop.Configuration;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Data;
using System.Diagnostics;
namespace Maximus.Reporting.Desktop.Data;

/// <summary>
/// Reads the batch's alarms and trend samples from the <b>CCS data-service database</b>
/// — the same database and the same connection the rest of the platform writes through,
/// obtained from a scoped <c>CcsDbContext</c> so provider, credentials and command
/// timeout are never duplicated in a second connection string.
///
/// <para><b>Local time, by design.</b> <c>dbo.AlarmHistory</c> on this line is aligned
/// with the operator's wall clock, so the batch window is applied as-is and
/// <c>@OffsetMinutes</c> defaults to <c>0</c>. That is the deliberate counterpart to the
/// audit reader's <c>-330</c>: the two sources are on different clocks and each is
/// shifted by its own configured amount, so alarms and audit entries line up on the
/// printed page. If a site repoints <see cref="BatchDataOptions.AlarmsQuery"/> at a
/// UTC-stored archive, setting <c>Ccs:Database:AlarmOffsetMinutes = -330</c> is the only
/// change needed.</para>
///
/// <para>Both queries are configuration-driven and parameterised — the batch id, lot and
/// charge are bound even though the default SQL windows purely on time, so a site can
/// tighten the filter without touching code.</para>
/// </summary>
public sealed class AlarmReader : IAlarmReader
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly BatchDataOptions _opts;
    private readonly DatabaseOptions _db;
    private readonly AlarmDatabaseOptions _alarmDb;
    public AlarmReader(IServiceScopeFactory scopeFactory, BatchDataOptions opts, DatabaseOptions db, AlarmDatabaseOptions alarmDb)
    {
        _scopeFactory = scopeFactory;
        _opts = opts;
        _db = db;
        _alarmDb = alarmDb;
    }
    private async Task<SqlConnection> OpenAlarmConnectionAsync(
        CancellationToken ct)
    {
        // Connect to master
        var master = new SqlConnection(_alarmDb.ConnectionString);

        await master.OpenAsync(ct);

        // Find latest WinCC archive
        var database = await GetLatestAlarmDatabaseAsync(master);

        await master.DisposeAsync();

        // Build a new connection string using the archive database
        var builder = new SqlConnectionStringBuilder(_alarmDb.ConnectionString)
        {
            InitialCatalog = database
        };

        var connection = new SqlConnection(builder.ConnectionString);

        await connection.OpenAsync(ct);

        return connection;
    }
    public bool HasAlarmQuery => _opts.HasAlarms;
    public bool HasTrendQuery => _opts.HasTrends;
    public int AlarmOffsetMinutes => _opts.AlarmOffsetMinutes;

    public string AlarmSourceDescription =>
        $"Maximus database ({_db.Provider}) \u00B7 dbo.AlarmHistory \u00B7 offset {_opts.AlarmOffsetMinutes} min (local)";

    // ---------------------------------------------------------------- alarms
    public async Task<IReadOnlyList<AlarmRow>> QueryAlarmsAsync(
        DateTime fromLocal, DateTime toLocal,
        string? batchId, string? lotNo, CancellationToken ct)
    {
        if (!_opts.HasAlarms) return Array.Empty<AlarmRow>();

        var rows = await QueryAsync(
            _alarmDb.AlarmQuery,
            Params(fromLocal, toLocal, 0, batchId, lotNo),
            ct);

        var list = new List<AlarmRow>();
        foreach (var r in rows)
        {
            var d = (IDictionary<string, object?>)r;
            list.Add(new AlarmRow
            {
                DateText = AuditTrailReader.Str(d, "Date"),
                TimeText = AuditTrailReader.Str(d, "Time"),
                AlarmType = AuditTrailReader.Str(d, "Type", "AlarmClass", "Class"),
                State = NormaliseState(AuditTrailReader.Str(d, "Status", "State")),
                Message = AuditTrailReader.Str(d, "Message text", "MessageText", "Message", "Text", "EventText"),
                Source = AuditTrailReader.Str(d, "Source", "Tag", "TagName"),
                Priority = AuditTrailReader.Str(d, "Priority"),
                UserName = AuditTrailReader.Str(d, "User", "UserName", "AckedBy"),
            });
        }
        return list;
    }
    public async Task<IReadOnlyList<ReasonForChangeRow>> QueryReasonsAsync(
        DateTime fromLocal,
        DateTime toLocal,
        CancellationToken ct)
    {
        var rows = await QueryAsync(
            _alarmDb.ReasonForChangeQuery,
            Params(fromLocal, toLocal, 0, null, null),
            ct);

        var list = new List<ReasonForChangeRow>();

        foreach (var r in rows)
        {
            var d = (IDictionary<string, object?>)r;

            list.Add(new ReasonForChangeRow
            {
                Date = AuditTrailReader.Str(d, "Date"),
                Time = AuditTrailReader.Str(d, "Time"),
                Parameter = AuditTrailReader.Str(d, "Parameter"),
                Reason = AuditTrailReader.Str(d, "Reason"),
                OldValue = AuditTrailReader.Str(d, "OldValue"),
                NewValue = AuditTrailReader.Str(d, "NewValue"),
                User = AuditTrailReader.Str(d, "User")
            });
        }

        return list;
    }
    /// <summary>
    /// Maps whatever the site's alarm log stores into WinCC's printed convention:
    /// <c>+</c> = came in, <c>-</c> = went out. Numeric states follow the WinCC raw
    /// alarm-state encoding used by <c>AlarmHistory.State</c> (odd = active).
    /// Anything already "+"/"-" is passed straight through.
    /// </summary>
    private static string NormaliseState(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "C";
        var s = raw.Trim();

        // Already in WinCC C/G/QS/CG format — pass through.
        if (s is "C" or "G" or "QS" or "CG") return s;

        // Numeric WinCC bit-field: bit 0 = came in, bit 1 = went out, bit 2 = acked.
        if (int.TryParse(s, out var n))
        {
            bool cameIn  = (n & 1) != 0;
            bool wentOut = (n & 2) != 0;
            bool acked   = (n & 4) != 0;
            if (cameIn && wentOut) return "CG";
            if (cameIn)  return "C";
            if (wentOut) return "G";
            if (acked)   return "QS";
            return s;
        }

        return s.ToLowerInvariant() switch
        {
            "+" or "in" or "raised" or "active" or "came in" or "on" or "true" or "1" => "C",
            "-" or "out" or "cleared" or "inactive" or "went out" or "off" or "false" or "0" => "G",
            _ => s,
        };
    }
    private async Task<string> GetLatestAlarmDatabaseAsync(
        SqlConnection conn)
    {
        var sql = @"
                            SELECT TOP (1) name
                            FROM sys.databases
                            WHERE name LIKE @Pattern
                            ORDER BY create_date DESC";

        return await conn.ExecuteScalarAsync<string>(
            sql,
            new
            {
                Pattern = _alarmDb.DatabasePattern
            });
    }
    // ---------------------------------------------------------------- trends
    public async Task<IReadOnlyList<TrendRow>> QueryTrendsAsync(
        DateTime fromLocal, DateTime toLocal,
        string? batchId, string? lotNo, CancellationToken ct)
    {
        if (!_opts.HasTrends) return Array.Empty<TrendRow>();

        var rows = await QueryAsync(
            _opts.TrendsQuery,
            Params(fromLocal, toLocal, _opts.TrendOffsetMinutes, batchId, lotNo),
            ct);

        var list = new List<TrendRow>();
        foreach (var r in rows)
        {
            var d = (IDictionary<string, object?>)r;
            list.Add(new TrendRow
            {
                TimeText = AuditTrailReader.Str(d, "Time", "DateTime", "TimeStamp"),
                Tag = AuditTrailReader.Str(d, "Tag", "TagName", "Source"),
                Value = ExternalBatchProjection.ToDouble(AuditTrailReader.Get(d, "Value", "Val", "ProcessValue")),
                Units = AuditTrailReader.Str(d, "Units", "Unit"),
                Description = AuditTrailReader.Str(d, "Description", "Name", "LongName"),
            });
            if (_opts.MaxTrendRows > 0 && list.Count >= _opts.MaxTrendRows) break;
        }

        return ApplyTagOrder(list);
    }

    /// <summary>
    /// Applies the optional <c>TrendTagOrder</c> whitelist and the <c>MaxTrendSeries</c>
    /// cap, so the printed chart pages come out in the same, reviewable order for every
    /// batch instead of following whatever the archive happened to return.
    /// </summary>
    private List<TrendRow> ApplyTagOrder(List<TrendRow> rows)
    {
        var order = _opts.TrendTagOrder
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Select(t => t.Trim())
            .ToList();

        IEnumerable<IGrouping<string, TrendRow>> groups = rows
            .Where(r => !string.IsNullOrWhiteSpace(r.Tag))
            .GroupBy(r => r.Tag!, StringComparer.OrdinalIgnoreCase);

        if (order.Count > 0)
        {
            var rank = order
                .Select((t, i) => (t, i))
                .ToDictionary(x => x.t, x => x.i, StringComparer.OrdinalIgnoreCase);

            groups = groups
                .Where(g => rank.ContainsKey(g.Key))
                .OrderBy(g => rank[g.Key]);
        }

        var kept = groups.ToList();
        if (_opts.MaxTrendSeries > 0 && kept.Count > _opts.MaxTrendSeries)
            kept = kept.Take(_opts.MaxTrendSeries).ToList();

        return kept.SelectMany(g => g).ToList();
    }

    // ---------------------------------------------------------------- plumbing
    private DynamicParameters Params(
        DateTime fromLocal, DateTime toLocal, int offsetMinutes,
        string? batchId, string? lotNo)
    {
        var p = new DynamicParameters();
        var batchStart = fromLocal.AddMinutes(_alarmDb.UtcOffsetMinutes);
        var batchStop = toLocal.AddMinutes(_alarmDb.UtcOffsetMinutes);
        p.Add("BatchStart", batchStart, DbType.DateTime2);
        p.Add("BatchStop", batchStop, DbType.DateTime2);
        // Aliases, so audit-style SQL can be pasted here unchanged.
        p.Add("AuditStart", batchStart, DbType.DateTime2);
        p.Add("AuditStop", batchStop, DbType.DateTime2);
        p.Add("OffsetMinutes", offsetMinutes, DbType.Int32);
        p.Add("BatchId", batchId ?? string.Empty, DbType.String);
        p.Add("LotNo", lotNo, DbType.Double);
        p.Add("MaxRows", _opts.MaxTrendRows <= 0 ? 100000 : _opts.MaxTrendRows, DbType.Int32);
        return p;
    }

    //private async Task<IEnumerable<dynamic>> QueryAsync(
    //    string sql, DynamicParameters parameters, CancellationToken ct)
    //{
    //    await using var scope = _scopeFactory.CreateAsyncScope();
    //    var conn = scope.ServiceProvider.GetRequiredService<CcsDbContext>().Database.GetDbConnection();
    //    return await conn.QueryAsync(new CommandDefinition(
    //        sql, parameters,
    //        commandTimeout: _opts.CommandTimeoutSeconds,
    //        cancellationToken: ct));
    //}
    private async Task<IEnumerable<dynamic>> QueryAsync(
    string sql,
    DynamicParameters parameters,
    CancellationToken ct)
    {
        await using var conn = await OpenAlarmConnectionAsync(ct);

        return await conn.QueryAsync(
            new CommandDefinition(
                sql,
                parameters,
                commandTimeout: _opts.CommandTimeoutSeconds,
                cancellationToken: ct));
    }
}
