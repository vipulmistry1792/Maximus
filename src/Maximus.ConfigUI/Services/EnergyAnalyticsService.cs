using System.Data;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Maximus.Core.Domain.Entities;
using Maximus.Infrastructure.Sql.Context;
using Microsoft.EntityFrameworkCore;

namespace Maximus.ConfigUI.Services;

public sealed record ShiftEnergyRow(
    DateTime BusinessDate,
    string ShiftCode,
    string ShiftName,
    string MeterCode,
    string ActualMeterName,
    string Department,
    decimal? CapacityKw,
    double StartKwh,
    double EndKwh,
    double ConsumptionKwh,
    double AvgPf,
    double AvgKw,
    double PeakKw,
    double? LoadPercent,
    decimal EnergyCost,
    double Co2Kg,
    string CurrencySymbol);

/// <summary>
/// Dynamic Energy Analytics engine that computes Day-wise and Shift-wise consumption (kWh),
/// Avg PF, Avg/Peak kW, % Load vs Capacity, Tariff Cost, and CO2 emissions across per-meter
/// or shared energy log tables using MeterMaster + ShiftMaster.
/// </summary>
public sealed class EnergyAnalyticsService
{
    private static readonly Regex SafeIdent = new(@"^[A-Za-z_][A-Za-z0-9_]{0,127}$", RegexOptions.Compiled);
    private readonly CcsDbContext _db;

    public EnergyAnalyticsService(CcsDbContext db) => _db = db;

    public async Task<IReadOnlyList<ShiftEnergyRow>> QueryShiftAnalyticsAsync(
        DateTime fromDate,
        DateTime toDate,
        string? shiftCode = null,
        string? department = null,
        string? meterCode = null,
        CancellationToken ct = default)
    {
        var metersQuery = _db.MeterMaster.AsNoTracking().Where(m => m.IsActive);
        if (!string.IsNullOrWhiteSpace(department))
            metersQuery = metersQuery.Where(m => m.Department == department.Trim());
        if (!string.IsNullOrWhiteSpace(meterCode))
            metersQuery = metersQuery.Where(m => m.MeterCode == meterCode.Trim());

        var meters = await metersQuery.OrderBy(m => m.MeterCode).ToListAsync(ct);
        var shifts = (await _db.ShiftMaster.AsNoTracking().Where(s => s.IsActive).ToListAsync(ct))
            .OrderBy(s => s.StartTime)
            .ToList();

        if (meters.Count == 0)
            return Array.Empty<ShiftEnergyRow>();

        // Fallback full-day pseudo shift if no ShiftMaster entries exist yet
        if (shifts.Count == 0)
        {
            shifts.Add(new ShiftMaster
            {
                ShiftCode = "DAY",
                ShiftName = "Full Day",
                StartTime = TimeSpan.Zero,
                EndTime = new TimeSpan(23, 59, 59),
                CrossesMidnight = false,
                RatePerKwh = 0m,
                Co2KgPerKwh = 0.82m,
                CurrencySymbol = "₹"
            });
        }

        if (!string.IsNullOrWhiteSpace(shiftCode))
            shifts = shifts.Where(s => string.Equals(s.ShiftCode, shiftCode.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();

        var conn = _db.Database.GetDbConnection();
        if (conn.State != ConnectionState.Open)
            await conn.OpenAsync(ct);

        var startRange = fromDate.Date;
        var endRange = toDate.Date.AddDays(2); // include midnight-crossing tail
        var results = new List<ShiftEnergyRow>();

        foreach (var meter in meters)
        {
            var tableName = string.IsNullOrWhiteSpace(meter.TargetTable) ? meter.MeterCode : meter.TargetTable.Trim();
            if (!SafeIdent.IsMatch(tableName)) continue;

            var readings = await ReadMeterLogRowsAsync(conn, tableName, meter.MeterCode, startRange, endRange, ct);
            if (readings.Count == 0) continue;

            var buckets = new Dictionary<(DateTime BizDate, string ShiftCode), List<(DateTime Ts, double Kwh, double Pf, double Kw)>>();

            foreach (var r in readings)
            {
                var (bizDate, matchedShift) = ResolveShift(r.Ts, shifts);
                if (matchedShift == null) continue;
                if (bizDate < fromDate.Date || bizDate > toDate.Date) continue;

                var key = (bizDate, matchedShift.ShiftCode);
                if (!buckets.TryGetValue(key, out var list))
                {
                    list = new List<(DateTime, double, double, double)>();
                    buckets[key] = list;
                }
                list.Add(r);
            }

            foreach (var kv in buckets.OrderBy(k => k.Key.BizDate).ThenBy(k => k.Key.ShiftCode))
            {
                var shift = shifts.First(s => s.ShiftCode == kv.Key.ShiftCode);
                var pts = kv.Value.OrderBy(p => p.Ts).ToList();
                var startKwh = pts[0].Kwh;
                var endKwh = pts[^1].Kwh;
                var kwhConsumed = Math.Max(0.0, endKwh - startKwh);
                var avgPf = pts.Average(p => p.Pf);
                var avgKw = pts.Average(p => p.Kw);
                var peakKw = pts.Max(p => p.Kw);
                double? loadPct = meter.CapacityKw > 0 ? Math.Round((avgKw / (double)meter.CapacityKw.Value) * 100.0, 2) : null;
                var cost = Math.Round((decimal)kwhConsumed * shift.RatePerKwh, 2);
                var co2 = Math.Round(kwhConsumed * (double)shift.Co2KgPerKwh, 2);

                results.Add(new ShiftEnergyRow(
                    kv.Key.BizDate,
                    shift.ShiftCode,
                    shift.ShiftName,
                    meter.MeterCode,
                    meter.ActualMeterName,
                    meter.Department ?? "",
                    meter.CapacityKw,
                    Math.Round(startKwh, 3),
                    Math.Round(endKwh, 3),
                    Math.Round(kwhConsumed, 3),
                    Math.Round(avgPf, 3),
                    Math.Round(avgKw, 3),
                    Math.Round(peakKw, 3),
                    loadPct,
                    cost,
                    co2,
                    shift.CurrencySymbol));
            }
        }

        return results;
    }

    public static string BuildCsv(IReadOnlyList<ShiftEnergyRow> rows)
    {
        static string SafeCsv(string? v)
        {
            var s = (v ?? "").Replace("\"", "\"\"");
            if (s.Length > 0 && (s[0] == '=' || s[0] == '+' || s[0] == '-' || s[0] == '@'))
                s = "'" + s;
            return $"\"{s}\"";
        }

        var sb = new StringBuilder();
        sb.AppendLine("Date,ShiftCode,ShiftName,MeterCode,ActualMeterName,Department,CapacityKw,Start_kWh,End_kWh,Consumption_kWh,Avg_PF,Avg_kW,Peak_kW,LoadPct,EnergyCost,Currency,CO2_kg");
        foreach (var r in rows)
        {
            sb.AppendLine(string.Join(",",
                r.BusinessDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                SafeCsv(r.ShiftCode),
                SafeCsv(r.ShiftName),
                SafeCsv(r.MeterCode),
                SafeCsv(r.ActualMeterName),
                SafeCsv(r.Department),
                r.CapacityKw?.ToString(CultureInfo.InvariantCulture) ?? "",
                r.StartKwh.ToString(CultureInfo.InvariantCulture),
                r.EndKwh.ToString(CultureInfo.InvariantCulture),
                r.ConsumptionKwh.ToString(CultureInfo.InvariantCulture),
                r.AvgPf.ToString(CultureInfo.InvariantCulture),
                r.AvgKw.ToString(CultureInfo.InvariantCulture),
                r.PeakKw.ToString(CultureInfo.InvariantCulture),
                r.LoadPercent?.ToString(CultureInfo.InvariantCulture) ?? "",
                r.EnergyCost.ToString(CultureInfo.InvariantCulture),
                SafeCsv(r.CurrencySymbol),
                r.Co2Kg.ToString(CultureInfo.InvariantCulture)));
        }
        return sb.ToString();
    }

    private static (DateTime BizDate, ShiftMaster? Shift) ResolveShift(DateTime ts, List<ShiftMaster> shifts)
    {
        var tod = ts.TimeOfDay;
        foreach (var s in shifts)
        {
            if (!s.CrossesMidnight && s.StartTime <= s.EndTime)
            {
                if (tod >= s.StartTime && tod <= s.EndTime)
                    return (ts.Date, s);
            }
            else
            {
                if (tod >= s.StartTime)
                    return (ts.Date, s);
                if (tod <= s.EndTime)
                    return (ts.Date.AddDays(-1), s);
            }
        }
        return (ts.Date, null);
    }

    private static async Task<List<(DateTime Ts, double Kwh, double Pf, double Kw)>> ReadMeterLogRowsAsync(
        System.Data.Common.DbConnection conn,
        string tableName,
        string meterCode,
        DateTime fromUtc,
        DateTime toUtc,
        CancellationToken ct)
    {
        var list = new List<(DateTime, double, double, double)>();
        try
        {
            var connType = conn.GetType().Name;
            bool isSqlite = connType.Contains("Sqlite", StringComparison.OrdinalIgnoreCase);
            bool isPostgres = connType.Contains("Npgsql", StringComparison.OrdinalIgnoreCase)
                           || connType.Contains("Postgres", StringComparison.OrdinalIgnoreCase);
            bool isMySql = connType.Contains("MySql", StringComparison.OrdinalIgnoreCase);
            bool isOracle = connType.Contains("Oracle", StringComparison.OrdinalIgnoreCase);

            using var check = conn.CreateCommand();
            if (isSqlite)
            {
                check.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name=@t;";
                var pt = check.CreateParameter(); pt.ParameterName = "@t"; pt.Value = tableName; check.Parameters.Add(pt);
            }
            else if (isPostgres)
            {
                check.CommandText = "SELECT COUNT(*) FROM information_schema.tables WHERE table_schema = current_schema() AND lower(table_name) = lower(@t);";
                var pt = check.CreateParameter(); pt.ParameterName = "@t"; pt.Value = tableName; check.Parameters.Add(pt);
            }
            else if (isMySql)
            {
                check.CommandText = "SELECT COUNT(*) FROM information_schema.tables WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = @t;";
                var pt = check.CreateParameter(); pt.ParameterName = "@t"; pt.Value = tableName; check.Parameters.Add(pt);
            }
            else if (isOracle)
            {
                check.CommandText = "SELECT COUNT(*) FROM USER_TABLES WHERE UPPER(TABLE_NAME) = UPPER(:t)";
                var pt = check.CreateParameter(); pt.ParameterName = "t"; pt.Value = tableName; check.Parameters.Add(pt);
            }
            else
            {
                check.CommandText = "SELECT CASE WHEN OBJECT_ID(@t, 'U') IS NOT NULL THEN 1 ELSE 0 END;";
                var pt = check.CreateParameter(); pt.ParameterName = "@t"; pt.Value = $"dbo.{tableName}"; check.Parameters.Add(pt);
            }

            var exists = Convert.ToInt32(await check.ExecuteScalarAsync(ct), CultureInfo.InvariantCulture) > 0;
            if (!exists) return list;

            using var cmd = conn.CreateCommand();
            if (isOracle) cmd.GetType().GetProperty("BindByName")?.SetValue(cmd, true);

            string quotedTable = isSqlite || isPostgres || isOracle ? $"\"{tableName}\""
                               : isMySql ? $"`{tableName}`"
                               : $"[dbo].[{tableName}]";

            // Dynamically discover the actual timestamp column name in the target table.
            string? tsColName = null;
            using (var schemaCmd = conn.CreateCommand())
            {
                schemaCmd.CommandText = $"SELECT * FROM {quotedTable} WHERE 1 = 0";
                using var sr = await schemaCmd.ExecuteReaderAsync(ct);
                var cols = Enumerable.Range(0, sr.FieldCount).Select(sr.GetName).ToHashSet(StringComparer.OrdinalIgnoreCase);
                foreach (var candidate in new[] { "LoggedAt", "Timestamp", "CreatedAtUtc", "LogDate", "RecordedAt" })
                {
                    var match = cols.FirstOrDefault(c => c.Equals(candidate, StringComparison.OrdinalIgnoreCase));
                    if (match != null) { tsColName = match; break; }
                }
            }

            if (tsColName != null)
            {
                string quotedTs = isPostgres || isOracle || isSqlite ? $"\"{tsColName}\""
                                : isMySql ? $"`{tsColName}`"
                                : $"[{tsColName}]";
                string pFromName = isOracle ? "fromTs" : "@from";
                string pToName = isOracle ? "toTs" : "@to";
                string pFromExpr = isOracle ? ":fromTs" : "@from";
                string pToExpr = isOracle ? ":toTs" : "@to";

                cmd.CommandText = $"SELECT * FROM {quotedTable} WHERE {quotedTs} >= {pFromExpr} AND {quotedTs} < {pToExpr}";

                var pFrom = cmd.CreateParameter(); pFrom.ParameterName = pFromName; pFrom.Value = isSqlite ? fromUtc.ToString("O") : fromUtc;
                var pTo = cmd.CreateParameter(); pTo.ParameterName = pToName; pTo.Value = isSqlite ? toUtc.ToString("O") : toUtc;
                cmd.Parameters.Add(pFrom);
                cmd.Parameters.Add(pTo);
            }
            else
            {
                cmd.CommandText = $"SELECT * FROM {quotedTable}";
            }

            using var rdr = await cmd.ExecuteReaderAsync(ct);
            int idxTs = TryOrdinal(rdr, "LoggedAt", "Timestamp", "CreatedAtUtc");
            int idxMeter = TryOrdinal(rdr, "MeterCode", "MeterId");
            int idxKwh = TryOrdinal(rdr, "Total_kWh", "End_kWh", "kWh");
            int idxPf = TryOrdinal(rdr, "PowerFactor", "Avg_PF", "PF");
            int idxKw = TryOrdinal(rdr, "ActivePower_kW", "Avg_kW", "kW");

            if (idxTs < 0) return list;

            while (await rdr.ReadAsync(ct))
            {
                if (idxMeter >= 0 && !rdr.IsDBNull(idxMeter))
                {
                    var rowMeter = rdr.GetValue(idxMeter)?.ToString();
                    if (!string.IsNullOrWhiteSpace(rowMeter) &&
                        !string.Equals(rowMeter.Trim(), meterCode, StringComparison.OrdinalIgnoreCase))
                        continue;
                }

                if (rdr.IsDBNull(idxTs)) continue;
                DateTime ts = DateTime.TryParse(rdr.GetValue(idxTs)?.ToString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var parsedTs)
                    ? parsedTs
                    : DateTime.MinValue;
                if (ts == DateTime.MinValue) continue;

                double kwh = idxKwh >= 0 && !rdr.IsDBNull(idxKwh) ? Convert.ToDouble(rdr.GetValue(idxKwh), CultureInfo.InvariantCulture) : 0.0;
                double pf = idxPf >= 0 && !rdr.IsDBNull(idxPf) ? Convert.ToDouble(rdr.GetValue(idxPf), CultureInfo.InvariantCulture) : 0.0;
                double kw = idxKw >= 0 && !rdr.IsDBNull(idxKw) ? Convert.ToDouble(rdr.GetValue(idxKw), CultureInfo.InvariantCulture) : 0.0;

                list.Add((ts, kwh, pf, kw));
            }
        }
        catch
        {
            // Table may not have LoggedAt yet or differ in schema; return safely
        }
        return list;
    }

    private static int TryOrdinal(IDataRecord rec, params string[] names)
    {
        for (int i = 0; i < rec.FieldCount; i++)
        {
            var col = rec.GetName(i);
            foreach (var n in names)
                if (string.Equals(col, n, StringComparison.OrdinalIgnoreCase))
                    return i;
        }
        return -1;
    }
}
