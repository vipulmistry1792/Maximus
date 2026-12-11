using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Maximus.Reporting.Engine.Reports
{
    /// <summary>
    /// Evaluates column summary aggregations (<c>Sum</c>, <c>Average</c>, <c>Min</c>, <c>Max</c>,
    /// <c>Count</c>, <c>First</c>, <c>Last</c>, <c>Delta</c>) and <c>OutOfSpecRule</c> conditional
    /// highlighting rules (e.g. <c>&lt; 0.90</c>, <c>&gt; 100</c>, <c>BETWEEN 10 AND 50</c>, <c>!= PASS</c>).
    /// </summary>
    public static class FormulaAndRuleEvaluator
    {
        private static readonly Regex BetweenRegex = new(
            @"^\s*(?:NOT\s+)?BETWEEN\s+([-+]?\d+(?:\.\d+)?)\s+AND\s+([-+]?\d+(?:\.\d+)?)\s*$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex NumericCompareRegex = new(
            @"^\s*(<=|>=|<>|!=|==|=|<|>)\s*([-+]?\d+(?:\.\d+)?)\s*$",
            RegexOptions.Compiled);

        private static readonly Regex StringCompareRegex = new(
            @"^\s*(==|=|!=|<>)\s*['""]?([^'""]+)['""]?\s*$",
            RegexOptions.Compiled);

        /// <summary>
        /// Returns true when the cell value triggers the out-of-spec alert rule.
        /// For <c>BETWEEN a AND b</c>, returns true if the value is OUTSIDE [a, b] unless <c>NOT BETWEEN</c> is specified.
        /// </summary>
        public static bool IsOutOfSpec(object? value, string? rule)
        {
            if (string.IsNullOrWhiteSpace(rule) || value == null || value is DBNull)
                return false;

            var trimmed = rule!.Trim();

            var between = BetweenRegex.Match(trimmed);
            if (between.Success && TryToDouble(value, out var numBetween))
            {
                var min = double.Parse(between.Groups[1].Value, CultureInfo.InvariantCulture);
                var max = double.Parse(between.Groups[2].Value, CultureInfo.InvariantCulture);
                bool inside = numBetween >= min && numBetween <= max;
                bool isNotBetween = trimmed.StartsWith("NOT", StringComparison.OrdinalIgnoreCase);
                return isNotBetween ? inside : !inside;
            }

            var numCmp = NumericCompareRegex.Match(trimmed);
            if (numCmp.Success && TryToDouble(value, out var num))
            {
                var target = double.Parse(numCmp.Groups[2].Value, CultureInfo.InvariantCulture);
                return numCmp.Groups[1].Value switch
                {
                    "<" => num < target,
                    "<=" => num <= target,
                    ">" => num > target,
                    ">=" => num >= target,
                    "=" or "==" => Math.Abs(num - target) < 1e-9,
                    "!=" or "<>" => Math.Abs(num - target) >= 1e-9,
                    _ => false
                };
            }

            var strCmp = StringCompareRegex.Match(trimmed);
            if (strCmp.Success)
            {
                var actual = Convert.ToString(value, CultureInfo.InvariantCulture)?.Trim() ?? string.Empty;
                var expected = strCmp.Groups[2].Value.Trim();
                bool eq = actual.Equals(expected, StringComparison.OrdinalIgnoreCase);
                return strCmp.Groups[1].Value is "==" or "=" ? eq : !eq;
            }

            return false;
        }

        public static string ComputeAggregationText(
            DataTable table,
            string columnName,
            string? aggregationType,
            string? formatString)
        {
            if (table == null || string.IsNullOrWhiteSpace(aggregationType) ||
                aggregationType!.Equals("None", StringComparison.OrdinalIgnoreCase) ||
                !table.Columns.Contains(columnName))
            {
                return string.Empty;
            }

            var agg = aggregationType.Trim();
            if (agg.Equals("Count", StringComparison.OrdinalIgnoreCase))
            {
                int count = 0;
                foreach (DataRow row in table.Rows)
                {
                    if (IsPlaceholderRow(row)) continue;
                    if (row[columnName] != DBNull.Value) count++;
                }
                return count.ToString(CultureInfo.InvariantCulture);
            }

            var values = new List<double>();
            object? firstObj = null;
            object? lastObj = null;

            foreach (DataRow row in table.Rows)
            {
                if (IsPlaceholderRow(row)) continue;
                var raw = row[columnName];
                if (raw == null || raw == DBNull.Value) continue;
                firstObj ??= raw;
                lastObj = raw;
                if (TryToDouble(raw, out var d))
                    values.Add(d);
            }

            if (agg.Equals("First", StringComparison.OrdinalIgnoreCase))
                return TokenResolver.FormatValue(firstObj, formatString);
            if (agg.Equals("Last", StringComparison.OrdinalIgnoreCase))
                return TokenResolver.FormatValue(lastObj, formatString);

            if (values.Count == 0) return string.Empty;

            double computed = agg.ToUpperInvariant() switch
            {
                "SUM" => values.Sum(),
                "AVG" or "AVERAGE" => values.Average(),
                "MIN" => values.Min(),
                "MAX" => values.Max(),
                "DELTA" => values[values.Count - 1] - values[0],
                _ => double.NaN
            };

            if (double.IsNaN(computed)) return string.Empty;
            var fmt = string.IsNullOrWhiteSpace(formatString) ? "0.##" : formatString;
            return computed.ToString(fmt, CultureInfo.InvariantCulture);
        }

        public static bool IsPlaceholderRow(DataRow row) =>
            row.Table.Columns.Contains("IsPlaceholder") &&
            row["IsPlaceholder"] is bool b && b;

        public static bool TryToDouble(object? value, out double result)
        {
            result = 0;
            if (value == null || value is DBNull) return false;
            if (value is double d) { result = d; return true; }
            if (value is float f) { result = f; return true; }
            if (value is decimal dec) { result = (double)dec; return true; }
            if (value is int i) { result = i; return true; }
            if (value is long l) { result = l; return true; }
            return double.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out result);
        }
    }
}
