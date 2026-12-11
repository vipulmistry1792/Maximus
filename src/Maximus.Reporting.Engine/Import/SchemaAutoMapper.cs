#if !NETFRAMEWORK
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Maximus.Reporting.Engine.Abstractions;

namespace Maximus.Reporting.Engine.Import
{
    /// <summary>
    /// Fuzzy/synonym column matcher mapping extracted sample headers/labels onto real SQL/CSV schema columns.
    /// </summary>
    public static class SchemaAutoMapper
    {
        private static readonly Regex NonAlphaNum = new(@"[^a-z0-9]", RegexOptions.Compiled);

        private static readonly Dictionary<string, string[]> Synonyms = new(StringComparer.OrdinalIgnoreCase)
        {
            ["batchno"] = new[] { "Batch_Number", "Batch_ID", "BatchId" },
            ["batchid"] = new[] { "Batch_ID", "BatchId", "Batch_Number" },
            ["lotno"] = new[] { "LotNo", "Lot_No" },
            ["productname"] = new[] { "Product_Name", "ProductName" },
            ["recipename"] = new[] { "Recipe_Name", "RecipeName" },
            ["machine"] = new[] { "Machine", "EquipmentCode", "EquipmentId" },
            ["date"] = new[] { "Date_DT", "Date", "BusinessDate", "Timestamp" },
            ["time"] = new[] { "Time_TM", "Time", "SampleTimeUtc" },
            ["rollforce"] = new[] { "ROLLS_FORCE", "RollForce" },
            ["rollgap"] = new[] { "ROLLS_GAP", "RollGap" },
            ["kwh"] = new[] { "ConsumptionKwh", "TotalKwh", "Kwh" },
            ["powerfactor"] = new[] { "AvgPf", "PowerFactor", "PF" }
        };

        public static void AutoMap(TemplateBlueprint blueprint, IReadOnlyList<SchemaColumnInfo> availableColumns)
        {
            if (blueprint == null || availableColumns == null || availableColumns.Count == 0) return;

            var normalizedLookup = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var col in availableColumns)
            {
                var norm = Normalize(col.ColumnName);
                if (!normalizedLookup.ContainsKey(norm))
                    normalizedLookup[norm] = col.ColumnName;
            }

            foreach (var hf in blueprint.HeaderFields)
            {
                var (mapped, conf) = FindBestMatch(hf.Label, availableColumns, normalizedLookup);
                hf.MappedColumn = mapped;
                hf.Confidence = conf;
            }

            foreach (var tbl in blueprint.Tables)
            {
                foreach (var col in tbl.Columns)
                {
                    var (mapped, conf) = FindBestMatch(col.HeaderText, availableColumns, normalizedLookup);
                    col.MappedColumn = mapped;
                    col.Confidence = conf;
                }
            }
        }

        private static (string? Match, double Confidence) FindBestMatch(
            string label,
            IReadOnlyList<SchemaColumnInfo> columns,
            Dictionary<string, string> normalizedLookup)
        {
            var norm = Normalize(label);
            if (string.IsNullOrEmpty(norm)) return (null, 0);

            if (normalizedLookup.TryGetValue(norm, out var exact))
                return (exact, 1.0);

            if (Synonyms.TryGetValue(norm, out var candidates))
            {
                foreach (var cand in candidates)
                {
                    var match = columns.FirstOrDefault(c => c.ColumnName.Equals(cand, StringComparison.OrdinalIgnoreCase));
                    if (match != null) return (match.ColumnName, 0.9);
                }
            }

            // Substring / token overlap fallback
            foreach (var col in columns)
            {
                var colNorm = Normalize(col.ColumnName);
                if (colNorm.Contains(norm) || norm.Contains(colNorm))
                    return (col.ColumnName, 0.7);
            }

            return (null, 0);
        }

        private static string Normalize(string s) =>
            NonAlphaNum.Replace((s ?? string.Empty).ToLowerInvariant(), string.Empty);
    }
}
#endif
