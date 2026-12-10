using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.IO;

using System.Globalization;

namespace Maximus.Reporting.BlenderWinCC.Data
{
/// <summary>
/// Turns a flat Batch_Data_{Prod|CIP|SIP|Drain} row (60–175 unstructured columns)
/// into the structured Parameters/Phases collections the report renders. It works
/// by convention, not by a hard-coded column list, so the same code handles all four
/// recipe types and survives new columns being added to the external tables — the
/// same "zero recompilation" principle the rest of the platform follows.
///
/// Conventions recognised:
///   Metrics:  {Param}_SP _LL _L _H _HH _Min _Max _Avg
///   Phases:   {Phase}_Start_Date _End_Date _ET _PT _Duration
///   Phase prefixes: Path1..Path4, Warmup, Prime, Run, Seq
/// </summary>
public static class ExternalBatchProjection
{
    private static readonly (string Suffix, string Metric)[] MetricSuffixes =
    {
        ("_SP", "SetPoint"), ("_LL", "LowLow"), ("_HH", "HighHigh"),
        ("_L", "Low"), ("_H", "High"),
        ("_Min", "Minimum"), ("_Max", "Maximum"), ("_Avg", "Average"),
    };

    private static readonly string[] PhasePrefixes =
        { "Path1", "Path2", "Path3", "Path4", "Warmup", "Prime", "Run", "Seq" };

    private static readonly string[] TimingSuffixes =
        { "_Start_Date", "_End_Date", "_Duration", "_ET", "_PT" };

    /// <summary>Populate Parameters, Phases and Raw on the model from a Dapper row dictionary.</summary>
    public static void Apply(BatchReportModel model, IDictionary<string, object?> row)
    {
        foreach (var kv in row) model.Raw[kv.Key] = kv.Value;

        BuildParameters(model, row);
        //BuildPhases(model, row);
        //BuildSetpoints(model);
    }

    // ---------------------------------------------------------------- setpoints
    /// <summary>
    /// Flattens the already-parsed Parameters/Phases into the label/value "Setpoints"
    /// table printed on the legacy paper reports (e.g. "SIP Setpoints", one row per
    /// phase Duration plus one row per SP/LD/HD/LLD/HHD deviation limit). Derived from
    /// data already on the model, so it needs no new external columns and stays in sync
    /// automatically as parameters/phases are added.
    /// </summary>
    //private static void BuildSetpoints(BatchReportModel model)
    //{
    //    foreach (var ph in model.Phases)
    //    {
    //        if (!string.IsNullOrWhiteSpace(ph.Duration))
    //            model.Setpoints.Add(new SetpointRow { Phase = ph.Name, Label = "Duration", Value = ph.Duration! });
    //    }

    //    foreach (var p in model.Parameters)
    //    {
    //        void Add(string suffix, double? v)
    //        {
    //            if (v is null) return;
    //            model.Setpoints.Add(new SetpointRow
    //            {
    //                Phase = p.Phase,
    //                Label = $"{p.Name} {suffix}",
    //                Value = FormatSetpoint(v.Value, p.Units),
    //            });
    //        }

    //        Add("SP", p.SetPoint);
    //        Add("LD", p.Low);
    //        Add("HD", p.High);
    //        Add("LLD", p.LowLow);
    //        Add("HHD", p.HighHigh);
    //    }
    //}

    private static string FormatSetpoint(double v, string? units)
    {
        var num = v.ToString("0.##", CultureInfo.InvariantCulture);
        return string.IsNullOrWhiteSpace(units) ? num : $"{num} {units}";
    }

    // ---------------------------------------------------------------- parameters
    private static void BuildParameters(BatchReportModel model, IDictionary<string, object?> row)
    {
        // Preserve column order so parameters read in the same order as the source table.
        var groups = new List<ParameterGroup>();
        var byBase = new Dictionary<string, ParameterGroup>(StringComparer.OrdinalIgnoreCase);

        foreach (var col in row.Keys)
        {
            if (!TryStripMetric(col, out var baseName, out var metric)) continue;

            if (!byBase.TryGetValue(baseName, out var grp))
            {
                grp = new ParameterGroup(baseName);
                byBase[baseName] = grp;
                groups.Add(grp);
            }
            grp.Set(metric, ToDouble(row[col]));
        }

        foreach (var grp in groups)
        {
            // Keep a parameter only if it carries at least one measured value or a limit.
            if (!grp.HasAnyValue) continue;

            SplitPhase(grp.BaseName, out var phase, out var name);
            model.Parameters.Add(new ParameterRow
            {
                Phase = Prettify(phase),
                Name = Prettify(name),
                Units = InferUnits(name),
                SetPoint = grp.SetPoint,
                LowLow = grp.LowLow,
                Low = grp.Low,
                High = grp.High,
                HighHigh = grp.HighHigh,
                Minimum = grp.Minimum,
                Maximum = grp.Maximum,
                Average = grp.Average,
            });
        }

        // Global (unphased) parameters first, then Path1..4, Warmup, Prime, Run.
        model.Parameters.Sort((a, b) => PhaseRank(a.Phase).CompareTo(PhaseRank(b.Phase)));
    }

    // ---------------------------------------------------------------- phases
    private static void BuildPhases(BatchReportModel model, IDictionary<string, object?> row)
    {
        var seen = new List<string>();
        var byPhase = new Dictionary<string, PhaseRow>(StringComparer.OrdinalIgnoreCase);

        foreach (var col in row.Keys)
        {
            foreach (var suffix in TimingSuffixes)
            {
                if (!col.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) continue;
                var prefix = col.Substring(0, col.Length - suffix.Length);
                if (prefix.Length == 0) continue;
                // Only treat known phase prefixes (and Seq handled in header) as phases.
                if (!IsPhasePrefix(prefix)) continue;
                if (prefix.Equals("Seq", StringComparison.OrdinalIgnoreCase)) break; // header, not a phase row

                if (!byPhase.TryGetValue(prefix, out var pr))
                {
                    pr = new PhaseRow { Name = Prettify(prefix) };
                    byPhase[prefix] = pr;
                    seen.Add(prefix);
                }

                switch (suffix)
                {
                    case "_Start_Date": pr.StartTime = ToDateTime(row[col]); break;
                    case "_End_Date": pr.EndTime = ToDateTime(row[col]); break;
                    case "_ET": pr.ElapsedTime = ToTime(row[col]); break;
                    case "_PT": pr.ProcessTime = ToTime(row[col]); break;
                    case "_Duration": pr.Duration = ToTime(row[col]); break;
                }
                break;
            }
        }

        //foreach (var p in seen)
        //{
        //    var pr = byPhase[p];
        //    if (pr.StartTime is not null || pr.ElapsedTime is not null || pr.Duration is not null)
        //        model.Phases.Add(pr);
        //}

        //model.Phases.Sort((a, b) => PhaseRank(a.Name).CompareTo(PhaseRank(b.Name)));
    }

    // ---------------------------------------------------------------- helpers
    private sealed class ParameterGroup
    {
        public ParameterGroup(string baseName) => BaseName = baseName;
        public string BaseName { get; }
        public double? SetPoint, LowLow, Low, High, HighHigh, Minimum, Maximum, Average;

        public bool HasAnyValue =>
            SetPoint is not null || LowLow is not null || Low is not null || High is not null ||
            HighHigh is not null || Minimum is not null || Maximum is not null || Average is not null;

        public void Set(string metric, double? v)
        {
            switch (metric)
            {
                case "SetPoint": SetPoint = v; break;
                case "LowLow": LowLow = v; break;
                case "Low": Low = v; break;
                case "High": High = v; break;
                case "HighHigh": HighHigh = v; break;
                case "Minimum": Minimum = v; break;
                case "Maximum": Maximum = v; break;
                case "Average": Average = v; break;
            }
        }
    }

    private static bool TryStripMetric(string col, out string baseName, out string metric)
    {
        foreach (var (suffix, m) in MetricSuffixes)
        {
            if (col.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) && col.Length > suffix.Length)
            {
                baseName = col.Substring(0, col.Length - suffix.Length);
                metric = m;
                return true;
            }
        }
        baseName = col; metric = string.Empty;
        return false;
    }

    private static bool IsPhasePrefix(string prefix) =>
        PhasePrefixes.Any(p => prefix.Equals(p, StringComparison.OrdinalIgnoreCase));

    private static void SplitPhase(string baseName, out string phase, out string name)
    {
        foreach (var p in PhasePrefixes)
        {
            if (p.Equals("Seq", StringComparison.OrdinalIgnoreCase)) continue;
            if (baseName.StartsWith(p + "_", StringComparison.OrdinalIgnoreCase))
            {
                phase = p;
                name = baseName.Substring(p.Length + 1);
                return;
            }
        }
        phase = string.Empty;
        name = baseName;
    }

    private static int PhaseRank(string phase) => phase switch
    {
        "" => 0,
        "Prime" => 1,
        "Run" => 2,
        "Warmup" => 3,
        "Path 1" => 11, "Path1" => 11,
        "Path 2" => 12, "Path2" => 12,
        "Path 3" => 13, "Path3" => 13,
        "Path 4" => 14, "Path4" => 14,
        _ => 50,
    };

    private static string Prettify(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return raw;
        // Path1 -> Path 1 ; Outlet_Temp -> Outlet Temp
        var spaced = raw.Replace('_', ' ');
        for (var i = 1; i < 5; i++) spaced = spaced.Replace($"Path{i}", $"Path {i}");
        return spaced.Trim();
    }

    private static string? InferUnits(string name)
    {
        var n = name.ToLowerInvariant();
        if (n.Contains("temp")) return "\u00B0C";
        if (n.Contains("pressure")) return "bar";
        if (n.Contains("flow")) return "lpm";
        if (n.Contains("ct0") || n.Contains("cond")) return "mS/cm";
        if (n.Contains("speed")) return "rpm";
        return null;
    }

    // ---------------------------------------------------------------- value coercion
    public static double? ToDouble(object? v) => v switch
    {
        null or DBNull => null,
        double d => d,
        float f => f,
        decimal m => (double)m,
        int i => i,
        long l => l,
        short s => s,
        byte b => b,
        string str when double.TryParse(str, NumberStyles.Any, CultureInfo.InvariantCulture, out var p) => p,
        _ => null,
    };

    //public static DateTime? ToDateTime(object? v) => v switch
    //{
    //    null or DBNull => null,
    //    DateTime dt => dt,
    //    DateTimeOffset dto => dto.LocalDateTime,
    //    string s when DateTime.TryParse(s, out var p) => p,
    //    _ => null,
    //};
    private static readonly string[] _dateTimeParseFormats = new[]
    {
        "dd.MM.yyyy HH:mm:ss", "dd.MM.yyyy HH:mm", "dd.MM.yyyy",
        "dd/MM/yyyy HH:mm:ss", "dd/MM/yyyy HH:mm", "dd/MM/yyyy",
        "dd-MM-yyyy HH:mm:ss", "dd-MM-yyyy HH:mm", "dd-MM-yyyy",
        "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd HH:mm", "yyyy-MM-dd",
        "yyyy.MM.dd HH:mm:ss", "yyyy.MM.dd",
        "yyyy/MM/dd HH:mm:ss", "yyyy/MM/dd",
        "MM/dd/yyyy HH:mm:ss", "MM/dd/yyyy"
    };

    public static DateTime? ToDateTime(object? v) => v switch
    {
        null or DBNull => null,
        DateTime dt => dt,
        DateTimeOffset dto => dto.DateTime,        // <-- no +330 conversion
        string s when System.DateTime.TryParseExact(s.Trim(), _dateTimeParseFormats, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var ex) => ex,
        string s when System.DateTime.TryParse(s, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var p) => p,
        string s when System.DateTime.TryParse(s, System.Globalization.CultureInfo.CurrentCulture, System.Globalization.DateTimeStyles.None, out var p2) => p2,
        _ => null,
    };

    public static int? ToInt(object? v)
    {
        var d = ToDouble(v);
        return d is null ? null : (int)Math.Round(d.Value);
    }

    public static string? ToStringVal(object? v) => v switch
    {
        null or DBNull => null,
        string s => s,
        _ => v.ToString(),
    };

    public static string? ToTime(object? v) => v switch
    {
        null or DBNull => null,
        TimeSpan ts => ts.ToString(@"hh\:mm\:ss"),
        DateTime dt => dt.ToString("HH:mm:ss"),
        string s => s,
        _ => v.ToString(),
    };
}
}
