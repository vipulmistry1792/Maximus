using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Threading;
using System.Threading.Tasks;
using Maximus.Reporting.BlenderWinCC.Configuration;

namespace Maximus.Reporting.BlenderWinCC.Data
{
    /// <summary>
    /// Reader for the separate WinCC audit database (<c>cl_traildata</c>). Opens a
    /// short-lived pooled <see cref="SqlConnection"/> per call. Uses the classic
    /// <c>System.Data.SqlClient</c> so the DLL has no external NuGet dependencies
    /// (see <c>SqlHelper</c>).
    /// </summary>
    public sealed class AuditTrailReader : IAuditTrailReader
    {
        private readonly AuditDatabaseOptions _opts;
        private readonly ReportingOptions? _reporting;

        public AuditTrailReader(AuditDatabaseOptions opts) : this(opts, null) { }

        public AuditTrailReader(AuditDatabaseOptions opts, ReportingOptions? reporting)
        {
            _opts = opts;
            _reporting = reporting;
        }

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
                var db = new SqlConnectionStringBuilder(_opts.ConnectionString).InitialCatalog;
                return string.IsNullOrEmpty(db) ? "unnamed" : db;
            }
            catch { return "unparsed"; }
        }

        private SqlConnection Open()
        {
            var conn = new SqlConnection(_opts.ConnectionString);
            conn.Open();
            return conn;
        }

        private Dictionary<string, object?> WindowParams(DateTime fromLocal, DateTime toLocal) =>
            new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
            {
                ["AuditStart"] = fromLocal,
                ["AuditStop"] = toLocal,
                ["BatchStart"] = fromLocal,
                ["BatchStop"] = toLocal,
                ["OffsetMinutes"] = _opts.UtcOffsetMinutes,
                ["MaxRows"] = _opts.MaxTrendRows <= 0 ? 100000 : _opts.MaxTrendRows,
            };

        public async Task EnsureReachableAsync(CancellationToken ct)
        {
            if (!_opts.Enabled || string.IsNullOrWhiteSpace(_opts.ConnectionString))
                throw new InvalidOperationException(
                    "The audit database is not configured. Set [Audit] ConnectionString in the INI.");
            using (var conn = new SqlConnection(_opts.ConnectionString))
                await conn.OpenAsync(ct).ConfigureAwait(false);
        }

        public async Task<IReadOnlyList<AuditRow>> QueryAuditAsync(
            DateTime fromLocal, DateTime toLocal, CancellationToken ct)
        {
            if (!IsConfigured) return Array.Empty<AuditRow>();

            using (var conn = Open())
            {
                var rows = await SqlHelper.QueryAsync(conn, _opts.AuditQuery,
                    WindowParams(fromLocal, toLocal), _opts.CommandTimeoutSeconds, ct)
                    .ConfigureAwait(false);

                var list = new List<AuditRow>(rows.Count);
                string dateFmt = _reporting?.DateFormat ?? "dd.MM.yyyy";
                string timeFmt = _reporting?.TimeFormat ?? "HH:mm:ss";
                foreach (var d in rows)
                {
                    string? dateStr = Str(d, "Date", "DateTime");
                    string? timeStr = Str(d, "Time", "DateTime");
                    if (!string.IsNullOrWhiteSpace(dateStr))
                    {
                        var parsedDate = ExternalBatchProjection.ToDateTime(dateStr);
                        if (parsedDate.HasValue)
                            dateStr = parsedDate.Value.ToString(dateFmt, System.Globalization.CultureInfo.InvariantCulture);
                    }
                    if (!string.IsNullOrWhiteSpace(timeStr))
                    {
                        var parsedTime = ExternalBatchProjection.ToDateTime(timeStr);
                        if (parsedTime.HasValue)
                            timeStr = parsedTime.Value.ToString(timeFmt, System.Globalization.CultureInfo.InvariantCulture);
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

                        DateText = dateStr,
                        TimeText = timeStr,
                        Event = Str(d, "Event", "TargetName", "Legacy_FieldName"),
                        UserName = Str(d, "ApplicationUser", "User", "UserName", "WindowsUser"),
                    });
                }
                return list;
            }
        }

        internal static object? Get(IDictionary<string, object?> row, params string[] keys)
        {
            foreach (var key in keys)
                if (row.TryGetValue(key, out var v)) return v;
            return null;
        }

        internal static string? Str(IDictionary<string, object?> row, params string[] keys) =>
            ExternalBatchProjection.ToStringVal(Get(row, keys));
    }
}
