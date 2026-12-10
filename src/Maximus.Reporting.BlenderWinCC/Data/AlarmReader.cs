using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Maximus.Reporting.BlenderWinCC.Configuration;

namespace Maximus.Reporting.BlenderWinCC.Data
{
    /// <summary>
    /// Reads batch alarms and reason-for-change exclusively from the Siemens WinCC
    /// rotating alarm archive (MsArcLong / AlgRtTextsENU / AlgCSDataENU).
    ///
    /// <para>Internal CCS database alarm history (dbo.AlarmHistory) is not used.</para>
    ///
    /// <para>Trend samples come from the WinCC archive (CC_SP_ReadTags) or the CCS
    /// data-service DB.</para>
    ///
    /// <para>Uses <c>System.Data.SqlClient</c> (built into .NET Framework) — no external
    /// NuGet packages — so this DLL loads cleanly inside WinCC's in-process host.</para>
    /// </summary>
    public sealed class AlarmReader : IAlarmReader
    {
        private readonly BatchDataOptions _batch;
        private readonly AlarmDatabaseOptions _alarmDb;
        private readonly ReportingOptions? _report;
        private sealed class AlarmArchive
        {
            public string DatabaseName { get; set; } = string.Empty;
            public DateTime Start { get; set; }
            public DateTime End { get; set; }
        }
        // ── which source was actually used on the last alarm fetch ──────────────
        private string _lastAlarmSource = string.Empty;

        public AlarmReader(BatchDataOptions batch, AlarmDatabaseOptions alarmDb)
            : this(batch, alarmDb, null)
        {
        }

        public AlarmReader(BatchDataOptions batch, AlarmDatabaseOptions alarmDb, ReportingOptions? report)
        {
            _batch = batch;
            _alarmDb = alarmDb;
            _report = report;
        }
        public string GetEffectiveAlarmConnectionString()
        {
            var raw = !string.IsNullOrWhiteSpace(_alarmDb.ConnectionString)
                ? _alarmDb.ConnectionString.Trim()
                : (!string.IsNullOrWhiteSpace(_batch.ConnectionString)
                    ? _batch.ConnectionString.Trim()
                    : _report?.WinCcArchive?.ConnectionString?.Trim());

            if (string.IsNullOrWhiteSpace(raw))
                return string.Empty;

            try
            {
                var builder = new SqlConnectionStringBuilder(raw)
                {
                    InitialCatalog = "master"
                };
                return builder.ConnectionString;
            }
            catch
            {
                return !string.IsNullOrWhiteSpace(_alarmDb.ConnectionString) ? (raw ?? string.Empty) : string.Empty;
            }
        }

        private static bool TryParseArchiveTimestamp(string raw, out DateTime utcTimestamp)
        {
            return DateTime.TryParseExact(
                       raw,
                       "yyyyMMddHHmm",
                       CultureInfo.InvariantCulture,
                       DateTimeStyles.None,
                       out utcTimestamp) ||
                   DateTime.TryParseExact(
                       raw,
                       "yyyyMMddHHmmss",
                       CultureInfo.InvariantCulture,
                       DateTimeStyles.None,
                       out utcTimestamp);
        }

        private static bool TryParseArchiveName(
            string databaseName,
            out AlarmArchive archive)
        {
            archive = new AlarmArchive();

            const string marker = "_ALG_";

            var markerIndex = databaseName.LastIndexOf(
                marker,
                StringComparison.OrdinalIgnoreCase);

            if (markerIndex < 0)
                return false;

            var timestampPart =
                databaseName.Substring(markerIndex + marker.Length);

            var parts = timestampPart.Split('_');

            if (parts.Length == 2)
            {
                if (!TryParseArchiveTimestamp(parts[0], out var start))
                    return false;

                if (!TryParseArchiveTimestamp(parts[1], out var end))
                    return false;

                if (end < start)
                    return false;

                archive = new AlarmArchive
                {
                    DatabaseName = databaseName,
                    Start = start,
                    End = end
                };

                return true;
            }
            else if (parts.Length == 1)
            {
                if (!TryParseArchiveTimestamp(parts[0], out var start))
                    return false;

                archive = new AlarmArchive
                {
                    DatabaseName = databaseName,
                    Start = start,
                    End = DateTime.MaxValue
                };

                return true;
            }

            return false;
        }

        private async Task<List<AlarmArchive>> GetAlarmArchivesAsync(
            CancellationToken ct)
        {
            var archives = new List<AlarmArchive>();
            var connStr = GetEffectiveAlarmConnectionString();
            if (string.IsNullOrWhiteSpace(connStr))
                return archives;

            using (var master = new SqlConnection(connStr))
            {
                await master.OpenAsync(ct).ConfigureAwait(false);

                const string sql = @"
SELECT name
FROM sys.databases
WHERE name LIKE @Pattern
  AND state_desc = 'ONLINE'
ORDER BY name;";

                var pattern = !string.IsNullOrWhiteSpace(_alarmDb.DatabasePattern)
                    ? _alarmDb.DatabasePattern
                    : "%_ALG_%";

                var rows = await SqlHelper.QueryAsync(
                    master,
                    sql,
                    new
                    {
                        Pattern = pattern
                    },
                    _alarmDb.CommandTimeoutSeconds,
                    ct).ConfigureAwait(false);

                foreach (var row in rows)
                {
                    var name = Convert.ToString(row["name"]);

                    if (string.IsNullOrWhiteSpace(name))
                        continue;

                    if (TryParseArchiveName(name, out var archive))
                        archives.Add(archive);
                }
            }

            var sorted = archives
                .OrderBy(a => a.Start)
                .ThenBy(a => a.End)
                .ToList();

            // Bridge open-ended single-timestamp segments to the subsequent segment's Start
            for (int i = 0; i < sorted.Count - 1; i++)
            {
                if (sorted[i].End == DateTime.MaxValue)
                {
                    sorted[i].End = sorted[i + 1].Start;
                }
            }

            return sorted;
        }

        private static bool Overlaps(
            AlarmArchive archive,
            DateTime windowStartUtc,
            DateTime windowEndUtc)
        {
            return archive.Start <= windowEndUtc &&
                   archive.End >= windowStartUtc;
        }
        // ── IAlarmReader surface ───────────────────────────────────────────────

        /// <summary>
        /// True when the WinCC alarm archive is enabled and has a valid connection string.
        /// Alarms are read exclusively from the WinCC alarm archive; internal CCS alarm history is not used.
        /// </summary>
        public bool HasAlarmQuery =>
            _alarmDb.Enabled && !string.IsNullOrWhiteSpace(GetEffectiveAlarmConnectionString());

        public bool HasTrendQuery => (_report?.WinCcArchive != null && _report.WinCcArchive.Mode == TrendSourceMode.WinCcArchive)
            ? true
            : _batch.HasTrends;

        public int AlarmOffsetMinutes => _alarmDb.UtcOffsetMinutes;

        public string AlarmSourceDescription =>
            string.IsNullOrEmpty(_lastAlarmSource)
                ? DetermineSourceDescription()
                : _lastAlarmSource;

        // ── Alarms ────────────────────────────────────────────────────────────

        public async Task<IReadOnlyList<AlarmRow>> QueryAlarmsAsync(
            DateTime fromLocal, DateTime toLocal,
            string? batchId, string? lotNo, CancellationToken ct)
        {
            if (!HasAlarmQuery)
            {
                _lastAlarmSource = "WinCC alarm archive is disabled or not configured";
                return Array.Empty<AlarmRow>();
            }

            var effectiveAlarmConn = GetEffectiveAlarmConnectionString();
            if (!_alarmDb.Enabled || string.IsNullOrWhiteSpace(effectiveAlarmConn))
            {
                _lastAlarmSource = "WinCC alarm archive is disabled or not configured";
                return Array.Empty<AlarmRow>();
            }

            // Exclusively query Siemens WinCC alarm archive (MsArcLong / all matching rotating archives)
            try
            {
                var result = await QueryAlarmSegmentsAsync(
                    _alarmDb.AlarmQuery,
                    fromLocal,
                    toLocal,
                    batchId,
                    lotNo,
                    ct)
                .ConfigureAwait(false);
                var list = MapAlarmRows(result.Rows);
                _lastAlarmSource = $"WinCC alarm archive ({_alarmDb.DatabasePattern})" +
                                   $" · {result.MatchedArchiveCount} db(s) · {list.Count} alarms · offset {_alarmDb.UtcOffsetMinutes} min";
                return list;
            }
            catch (Exception ex)
            {
                _lastAlarmSource = $"WinCC alarm archive query failed: {ex.Message}";
                return Array.Empty<AlarmRow>();
            }
        }

        // ── Reasons for Change ────────────────────────────────────────────────

        /// <summary>
        /// Reasons for Change come from WinCC alarm archive (MsArcLong Class=18 Type=274).
        /// There is no equivalent table in the CCS database, so if the archive is not
        /// configured or not reachable the section prints empty — this matches the
        /// desktop reporter's behaviour on sites that have no WinCC archive.
        /// </summary>
        public async Task<IReadOnlyList<ReasonForChangeRow>> QueryReasonsAsync(
            DateTime fromLocal, DateTime toLocal, CancellationToken ct)
        {
            var effectiveAlarmConn = GetEffectiveAlarmConnectionString();
            if (!_alarmDb.Enabled
                || string.IsNullOrWhiteSpace(effectiveAlarmConn)
                || string.IsNullOrWhiteSpace(_alarmDb.ReasonForChangeQuery))
                return Array.Empty<ReasonForChangeRow>();

            try
            {
                //var rows = await QueryAlarmDbAsync(
                //    _alarmDb.ReasonForChangeQuery,
                //    ArchiveParams(fromLocal, toLocal, null, null),
                //    ct).ConfigureAwait(false);
                var rows = await QueryAlarmDbAsync(
                    _alarmDb.ReasonForChangeQuery,
                    fromLocal,
                    toLocal,
                    null,
                    null,
                    ct).ConfigureAwait(false);
                var list = new List<ReasonForChangeRow>(rows.Count);
                foreach (var d in rows)
                {
                    list.Add(new ReasonForChangeRow
                    {
                        Date = AuditTrailReader.Str(d, "Date"),
                        Time = AuditTrailReader.Str(d, "Time"),
                        Parameter = AuditTrailReader.Str(d, "Parameter"),
                        Reason = AuditTrailReader.Str(d, "Reason"),
                        OldValue = AuditTrailReader.Str(d, "OldValue"),
                        NewValue = AuditTrailReader.Str(d, "NewValue"),
                        User = AuditTrailReader.Str(d, "User"),
                    });
                }
                return list;
            }
            catch
            {
                // Archive not accessible — RFC section prints empty.
                return Array.Empty<ReasonForChangeRow>();
            }
        }

        // ── Trends ────────────────────────────────────────────────────────────

        public Task<IReadOnlyList<TrendRow>> QueryTrendsAsync(
            DateTime fromLocal, DateTime toLocal,
            string? batchId, string? lotNo, CancellationToken ct) =>
            QueryTrendsAsync(fromLocal, toLocal, batchId, lotNo, null, ct);

        public async Task<IReadOnlyList<TrendRow>> QueryTrendsAsync(
            DateTime fromLocal, DateTime toLocal,
            string? batchId, string? lotNo, string? recipeType, CancellationToken ct)
        {
            if (_report?.WinCcArchive != null && _report.WinCcArchive.Mode == TrendSourceMode.WinCcArchive)
            {
                return await QueryWinCcArchiveTrendsAsync(fromLocal, toLocal, recipeType, ct).ConfigureAwait(false);
            }

            if (!_batch.HasTrends) return Array.Empty<TrendRow>();

            IReadOnlyList<IDictionary<string, object?>> rows;
            using (var conn = new SqlConnection(_batch.ConnectionString))
            {
                await conn.OpenAsync(ct).ConfigureAwait(false);
                rows = await SqlHelper.QueryAsync(conn, _batch.TrendsQuery,
                    ArchiveParams(fromLocal, toLocal, batchId, lotNo),
                    _batch.CommandTimeoutSeconds, ct).ConfigureAwait(false);
            }

            var list = new List<TrendRow>();
            foreach (var d in rows)
            {
                list.Add(new TrendRow
                {
                    TimeText = AuditTrailReader.Str(d, "Time", "DateTime", "TimeStamp"),
                    Tag = AuditTrailReader.Str(d, "Tag", "TagName", "Source"),
                    Value = ExternalBatchProjection.ToDouble(
                                      AuditTrailReader.Get(d, "Value", "Val", "ProcessValue")),
                    Units = AuditTrailReader.Str(d, "Units", "Unit"),
                    Description = AuditTrailReader.Str(d, "Description", "Name", "LongName"),
                });
                if (_batch.MaxTrendRows > 0 && list.Count >= _batch.MaxTrendRows) break;
            }
            return ApplyTagOrder(list);
        }

        private async Task<IReadOnlyList<TrendRow>> QueryWinCcArchiveTrendsAsync(
            DateTime fromLocal,
            DateTime toLocal,
            string? recipeType,
            CancellationToken ct)
        {
            var arch = _report?.WinCcArchive;
            if (arch == null) return Array.Empty<TrendRow>();

            // 1. Determine tag list (ValueIDs) - In CCS there is no recipe type
            string? tagList = null;
            if (!string.IsNullOrWhiteSpace(arch.TagIds))
            {
                tagList = arch.TagIds.Trim();
            }
            else if (!string.IsNullOrWhiteSpace(arch.ValueIds))
            {
                tagList = arch.ValueIds.Trim();
            }
            else if (!string.IsNullOrWhiteSpace(recipeType) &&
                arch.RecipeTagIds.TryGetValue(recipeType.Trim(), out var rTags) &&
                !string.IsNullOrWhiteSpace(rTags))
            {
                tagList = rTags.Trim();
            }
            else if (arch.RecipeTagIds.TryGetValue("Default", out var dTags) &&
                     !string.IsNullOrWhiteSpace(dTags))
            {
                tagList = dTags.Trim();
            }
            else
            {
                tagList = arch.RecipeTagIds.Values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim();
            }

            if (string.IsNullOrWhiteSpace(tagList))
            {
                return Array.Empty<TrendRow>();
            }

            // 2. Connection string: use arch.ConnectionString if configured, otherwise fallback to _batch.ConnectionString
            var connStr = !string.IsNullOrWhiteSpace(arch.ConnectionString)
                ? arch.ConnectionString.Trim()
                : _batch.ConnectionString;

            if (string.IsNullOrWhiteSpace(connStr))
            {
                return Array.Empty<TrendRow>();
            }

            // 3. Time window: CC_SP_ReadTags expects UTC timestamps
            var fromUtc = fromLocal.Kind == DateTimeKind.Utc ? fromLocal : fromLocal.ToUniversalTime();
            var toUtc = toLocal.Kind == DateTimeKind.Utc ? toLocal : toLocal.ToUniversalTime();

            if (fromUtc > toUtc)
            {
                var tmp = fromUtc;
                fromUtc = toUtc;
                toUtc = tmp;
            }

            string timeBeginStr = fromUtc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            string timeEndStr = toUtc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

            // 4. Timestep and parameters
            string timestep = !string.IsNullOrWhiteSpace(arch.Timestep)
                ? arch.Timestep
                : $"TIMESTEP={(arch.IntervalSeconds > 0 ? arch.IntervalSeconds : 60)},2";
            int aggMode = arch.AggregationMode;
            string lsName = !string.IsNullOrWhiteSpace(arch.LinkedServerName)
                ? arch.LinkedServerName
                : "LnkRtDb_WinCCOLEDB";

            // 5. Query execution using confirmed WinCC stored procedure
            const string sql = @"
EXEC [dbo].[CC_SP_ReadTags]
      @List = @pList,
      @TimeBegin = @pTimeBegin,
      @TimeEnd = @pTimeEnd,
      @WHEREClause = DEFAULT,
      @ORDERBYClause = N'TimeStamp ASC',
      @Timestep = @pTimestep,
      @Aggregationmode = @pAggMode,
      @SymDataSource = DEFAULT,
      @SymCatalog = DEFAULT,
      @LS_Name = @pLsName;";

            var list = new List<TrendRow>();

            using (var conn = new SqlConnection(connStr))
            {
                await conn.OpenAsync(ct).ConfigureAwait(false);

                // Auto-resolve any missing tag names from dbo.Archive table
                var missingIds = new List<int>();
                foreach (var part in tagList.Split(new[] { ';', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (int.TryParse(part.Trim(), out var vid) &&
                        (!arch.ValueIdToName.ContainsKey(vid) || string.IsNullOrWhiteSpace(arch.ValueIdToName[vid])))
                    {
                        missingIds.Add(vid);
                    }
                }

                if (missingIds.Count > 0)
                {
                    try
                    {
                        var idListStr = string.Join(",", missingIds);
                        using (var nameCmd = new SqlCommand($"SELECT ValueID, ValueName FROM dbo.Archive WHERE ValueID IN ({idListStr})", conn))
                        {
                            nameCmd.CommandTimeout = 15;
                            using (var nameReader = await nameCmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
                            {
                                while (await nameReader.ReadAsync(ct).ConfigureAwait(false))
                                {
                                    if (int.TryParse(nameReader["ValueID"]?.ToString(), out var foundId))
                                    {
                                        var vName = nameReader["ValueName"]?.ToString();
                                        if (!string.IsNullOrWhiteSpace(vName))
                                        {
                                            arch.ValueIdToName[foundId] = vName.Trim();
                                            arch.TagNameToId[vName.Trim()] = foundId;
                                        }
                                    }
                                }
                            }
                        }
                    }
                    catch
                    {
                        // Graceful fallback: continue without throwing
                    }
                }

                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.CommandTimeout = (_batch != null && _batch.CommandTimeoutSeconds > 0) ? _batch.CommandTimeoutSeconds : 60;
                    cmd.Parameters.Add(new SqlParameter("@pList", SqlDbType.NVarChar) { Value = tagList });
                    cmd.Parameters.Add(new SqlParameter("@pTimeBegin", SqlDbType.NVarChar) { Value = timeBeginStr });
                    cmd.Parameters.Add(new SqlParameter("@pTimeEnd", SqlDbType.NVarChar) { Value = timeEndStr });
                    cmd.Parameters.Add(new SqlParameter("@pTimestep", SqlDbType.NVarChar) { Value = timestep });
                    cmd.Parameters.Add(new SqlParameter("@pAggMode", SqlDbType.Int) { Value = aggMode });
                    cmd.Parameters.Add(new SqlParameter("@pLsName", SqlDbType.NVarChar) { Value = lsName });

                    using (var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false))
                    {
                        while (await reader.ReadAsync(ct).ConfigureAwait(false))
                        {
                            int valId = 0;
                            var valIdObj = reader["ValueID"];
                            if (valIdObj != null && valIdObj != DBNull.Value)
                            {
                                int.TryParse(valIdObj.ToString(), out valId);
                            }

                            string tagName = $"Tag_{valId}";
                            if (arch.ValueIdToName.TryGetValue(valId, out var mappedName) && !string.IsNullOrWhiteSpace(mappedName))
                            {
                                tagName = mappedName;
                            }

                            string timeText = string.Empty;
                            string dtFmt = _report?.DateTimeFormat ?? "dd.MM.yyyy HH:mm:ss";
                            var tsObj = reader["Timestamp"];
                            if (tsObj is DateTime dt)
                            {
                                var localDt = dt.Kind == DateTimeKind.Utc ? dt.ToLocalTime() : DateTime.SpecifyKind(dt, DateTimeKind.Utc).ToLocalTime();
                                timeText = localDt.ToString(dtFmt, CultureInfo.InvariantCulture);
                            }
                            else if (tsObj != null && tsObj != DBNull.Value)
                            {
                                if (DateTime.TryParse(tsObj.ToString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsedDt))
                                {
                                    timeText = parsedDt.ToLocalTime().ToString(dtFmt, CultureInfo.InvariantCulture);
                                }
                                else
                                {
                                    timeText = tsObj.ToString() ?? string.Empty;
                                }
                            }

                            double val = 0.0;
                            var rvObj = reader["RealValue"];
                            if (rvObj != null && rvObj != DBNull.Value)
                            {
                                val = ExternalBatchProjection.ToDouble(rvObj) ?? 0.0;
                            }

                            string unit = string.Empty;
                            string desc = string.Empty;

                            list.Add(new TrendRow
                            {
                                TimeText = timeText,
                                Tag = tagName,
                                Value = val,
                                Units = unit,
                                Description = desc
                            });

                            if (_batch != null && _batch.MaxTrendRows > 0 && list.Count >= _batch.MaxTrendRows)
                                break;
                        }
                    }
                }
            }

            return ApplyTagOrder(list);
        }

        // ── WinCC archive multi-segment query ────────────────────────────────

        private static readonly string[] RowTimestampFormats =
        {
            "dd.MM.yyyy HH:mm:ss",
            "dd-MM-yyyy HH:mm:ss",
            "yyyy-MM-dd HH:mm:ss",
            "MM/dd/yyyy HH:mm:ss"
        };

        private static DateTime TryExtractRowTimestamp(IDictionary<string, object?> row)
        {
            var dateStr = AuditTrailReader.Str(row, "Date");
            var timeStr = AuditTrailReader.Str(row, "Time");
            if (!string.IsNullOrWhiteSpace(dateStr) && !string.IsNullOrWhiteSpace(timeStr))
            {
                if (DateTime.TryParseExact(
                        $"{dateStr.Trim()} {timeStr.Trim()}",
                        RowTimestampFormats,
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.None,
                        out var parsed))
                {
                    return parsed;
                }
            }

            if (row.TryGetValue("DateTime", out var dtObj) && dtObj != null && dtObj != DBNull.Value)
            {
                var dt = ExternalBatchProjection.ToDateTime(dtObj);
                if (dt.HasValue) return dt.Value;
            }

            return DateTime.MaxValue;
        }

        private Task<IReadOnlyList<IDictionary<string, object?>>> QueryAlarmDbAsync(
            string sql,
            DateTime fromLocal,
            DateTime toLocal,
            string? batchId,
            string? lotNo,
            CancellationToken ct) =>
            QueryAlarmSegmentsAsync(sql, fromLocal, toLocal, batchId, lotNo, ct)
                .ContinueWith(t => t.Result.Rows, ct, TaskContinuationOptions.OnlyOnRanToCompletion, TaskScheduler.Default);

        private async Task<(IReadOnlyList<IDictionary<string, object?>> Rows, int MatchedArchiveCount)> QueryAlarmSegmentsAsync(
            string sql,
            DateTime fromLocal,
            DateTime toLocal,
            string? batchId,
            string? lotNo,
            CancellationToken ct)
        {
            var masterConnStr = GetEffectiveAlarmConnectionString();
            if (string.IsNullOrWhiteSpace(masterConnStr))
                throw new InvalidOperationException("No alarm archive connection string configured.");

            if (string.IsNullOrWhiteSpace(sql))
                return (Array.Empty<IDictionary<string, object?>>(), 0);

            var archives = await GetAlarmArchivesAsync(ct).ConfigureAwait(false);
            if (archives.Count == 0)
            {
                var pattern = !string.IsNullOrWhiteSpace(_alarmDb.DatabasePattern)
                    ? _alarmDb.DatabasePattern
                    : "%_ALG_%";
                throw new InvalidOperationException(
                    $"No online database matching pattern '{pattern}' was found on the alarm SQL Server.");
            }

            // MsArcLong.DateTime and _ALG_ archive names are in UTC. Convert local window once.
            var fromUtc = fromLocal.AddMinutes(_alarmDb.UtcOffsetMinutes);
            var toUtc = toLocal.AddMinutes(_alarmDb.UtcOffsetMinutes);
            if (fromUtc > toUtc)
            {
                var tmp = fromUtc;
                fromUtc = toUtc;
                toUtc = tmp;
            }

            var matchingArchives = archives
                .Where(a => Overlaps(a, fromUtc, toUtc))
                .OrderBy(a => a.Start)
                .ThenBy(a => a.End)
                .ToList();

            if (matchingArchives.Count == 0)
                return (Array.Empty<IDictionary<string, object?>>(), 0);

            var allRows = new List<IDictionary<string, object?>>();

            foreach (var archive in matchingArchives)
            {
                ct.ThrowIfCancellationRequested();

                var segStartUtc = fromUtc > archive.Start ? fromUtc : archive.Start;
                var segEndUtc = toUtc < archive.End ? toUtc : archive.End;

                if (segEndUtc < segStartUtc)
                    continue;

                var parameters = ArchiveParamsUtc(segStartUtc, segEndUtc, batchId, lotNo);
                var builder = new SqlConnectionStringBuilder(masterConnStr)
                {
                    InitialCatalog = archive.DatabaseName
                };

                using (var conn = new SqlConnection(builder.ConnectionString))
                {
                    await conn.OpenAsync(ct).ConfigureAwait(false);

                    var rows = await SqlHelper.QueryAsync(
                        conn,
                        sql,
                        parameters,
                        _alarmDb.CommandTimeoutSeconds,
                        ct).ConfigureAwait(false);

                    allRows.AddRange(rows);
                }
            }

            if (matchingArchives.Count > 1 && allRows.Count > 1)
            {
                allRows = allRows.OrderBy(TryExtractRowTimestamp).ToList();
            }

            return (allRows, matchingArchives.Count);
        }
        // ── Parameter builders ────────────────────────────────────────────────

        /// <summary>
        /// Parameters for WinCC alarm archive queries where start/stop are already in UTC.
        /// <c>@OffsetMinutes</c> is set to <c>_alarmDb.UtcOffsetMinutes</c> (negative)
        /// so the SQL display expression <c>DATEADD(MINUTE,-@OffsetMinutes,DateTime)</c>
        /// shifts the UTC value back to local time in the printed column.
        /// </summary>
        private object ArchiveParamsUtc(
            DateTime segStartUtc, DateTime segEndUtc,
            string? batchId, string? lotNo)
        {
            return new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
            {
                ["BatchStart"] = segStartUtc,
                ["BatchStop"] = segEndUtc,
                ["AuditStart"] = segStartUtc,
                ["AuditStop"] = segEndUtc,
                ["OffsetMinutes"] = _alarmDb.UtcOffsetMinutes,
                ["BatchId"] = batchId ?? string.Empty,
                ["LotNo"] = lotNo,
                ["MaxRows"] = _batch.MaxTrendRows <= 0 ? 100000 : _batch.MaxTrendRows,
            };
        }
            
        private object ArchiveParams(
            DateTime fromLocal, DateTime toLocal,
            string? batchId, string? lotNo)
        {
            // Convert local window to UTC for the archive filter
            var batchStart = fromLocal.AddMinutes(_alarmDb.UtcOffsetMinutes);
            var batchStop = toLocal.AddMinutes(_alarmDb.UtcOffsetMinutes);
            return ArchiveParamsUtc(batchStart, batchStop, batchId, lotNo);
        }



        // ── Row mappers ───────────────────────────────────────────────────────

        private IReadOnlyList<AlarmRow> MapAlarmRows(
            IReadOnlyList<IDictionary<string, object?>> rows)
        {
            var list = new List<AlarmRow>(rows.Count);
            string dateFmt = _report?.DateFormat ?? "dd.MM.yyyy";
            string timeFmt = _report?.TimeFormat ?? "HH:mm:ss";
            foreach (var d in rows)
            {
                string? dateStr = AuditTrailReader.Str(d, "Date");
                string? timeStr = AuditTrailReader.Str(d, "Time");
                if (!string.IsNullOrWhiteSpace(dateStr))
                {
                    var parsedDate = ExternalBatchProjection.ToDateTime(dateStr);
                    if (parsedDate.HasValue)
                        dateStr = parsedDate.Value.ToString(dateFmt, CultureInfo.InvariantCulture);
                }
                if (!string.IsNullOrWhiteSpace(timeStr))
                {
                    var parsedTime = ExternalBatchProjection.ToDateTime(timeStr);
                    if (parsedTime.HasValue)
                        timeStr = parsedTime.Value.ToString(timeFmt, CultureInfo.InvariantCulture);
                }

                list.Add(new AlarmRow
                {
                    DateText = dateStr,
                    TimeText = timeStr,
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

        // ── Trend tag ordering ────────────────────────────────────────────────

        private List<TrendRow> ApplyTagOrder(List<TrendRow> rows)
        {
            var order = _batch.TrendTagOrder
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Select(t => t.Trim())
                .ToList();

            IEnumerable<IGrouping<string, TrendRow>> groups = rows
                .Where(r => !string.IsNullOrWhiteSpace(r.Tag))
                .GroupBy(r => r.Tag!, StringComparer.OrdinalIgnoreCase);

            if (order.Count > 0)
            {
                var rank = order
                    .Select((t, i) => new { t, i })
                    .ToDictionary(x => x.t, x => x.i, StringComparer.OrdinalIgnoreCase);
                groups = groups
                    .Where(g => rank.ContainsKey(g.Key))
                    .OrderBy(g => rank[g.Key]);
            }

            var kept = groups.ToList();
            if (_batch.MaxTrendSeries > 0 && kept.Count > _batch.MaxTrendSeries)
                kept = kept.Take(_batch.MaxTrendSeries).ToList();

            return kept.SelectMany(g => g).ToList();
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private string DetermineSourceDescription()
        {
            var effectiveAlarmConn = GetEffectiveAlarmConnectionString();
            if (_alarmDb.Enabled && !string.IsNullOrWhiteSpace(effectiveAlarmConn))
                return $"WinCC alarm archive ({_alarmDb.DatabasePattern})" +
                       $" · offset {_alarmDb.UtcOffsetMinutes} min";
            return "WinCC alarm archive not configured";
        }

        private static string NormaliseState(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "C";
            var s = raw!.Trim();

            if (s == "C" || s == "G" || s == "QS" || s == "CG") return s;

            if (int.TryParse(s, out var n))
            {
                bool cameIn = (n & 1) != 0;
                bool wentOut = (n & 2) != 0;
                bool acked = (n & 4) != 0;
                if (cameIn && wentOut) return "CG";
                if (cameIn) return "C";
                if (wentOut) return "G";
                if (acked) return "QS";
                return s;
            }

            switch (s.ToLowerInvariant())
            {
                case "+":
                case "in":
                case "raised":
                case "active":
                case "came in":
                case "on":
                case "true":
                case "1": return "C";
                case "-":
                case "out":
                case "cleared":
                case "inactive":
                case "went out":
                case "off":
                case "false":
                case "0": return "G";
                default: return s;
            }
        }
    }
}
