using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using Maximus.Reporting.Engine.Models;

namespace Maximus.Reporting.Engine.Data
{
    /// <summary>
    /// Projects a <see cref="UniversalReportPayload"/> into a single <see cref="DataSet"/>
    /// containing <c>BatchHeader</c> plus every dynamic table in <c>DynamicTables</c>,
    /// so DevExpress <c>.repx</c>, <c>DynamicReportDocument</c>, and Crystal <c>.xsd</c>
    /// automatically see every customer-configured SQL/CSV/REST/Archive table.
    /// </summary>
    public static class UniversalDataSetBuilder
    {
        public const string HeaderTableName = "BatchHeader";
        public const string PlaceholderColumnName = "IsPlaceholder";

        public static DataSet Build(UniversalReportPayload payload, bool addEmptyPlaceholders = true)
        {
            if (payload == null) throw new ArgumentNullException(nameof(payload));

            var ds = new DataSet("MaximusReportDataSet");

            // 1. Build BatchHeader (always present, 1 row)
            var headerTable = BuildHeaderTable(payload);
            ds.Tables.Add(headerTable);

            // 2. Inject every DynamicTable safely (skipping BatchHeader if already added separately)
            foreach (var kv in payload.DynamicTables)
            {
                if (kv.Key.Equals(HeaderTableName, StringComparison.OrdinalIgnoreCase))
                    continue;

                var clone = kv.Value.Copy();
                clone.TableName = SanitizeTableName(kv.Key, ds);

                if (addEmptyPlaceholders)
                {
                    if (!clone.Columns.Contains(PlaceholderColumnName))
                        clone.Columns.Add(PlaceholderColumnName, typeof(bool));

                    foreach (DataRow r in clone.Rows)
                        r[PlaceholderColumnName] = false;

                    if (clone.Rows.Count == 0)
                    {
                        var emptyRow = clone.NewRow();
                        emptyRow[PlaceholderColumnName] = true;
                        clone.Rows.Add(emptyRow);
                    }
                }

                ds.Tables.Add(clone);
            }

            payload.DataSet = ds;
            return ds;
        }

        public static void WriteSchema(DataSet ds, string xsdPath)
        {
            if (ds == null) throw new ArgumentNullException(nameof(ds));
            var dir = Path.GetDirectoryName(xsdPath);
            if (!string.IsNullOrWhiteSpace(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);
            ds.WriteXmlSchema(xsdPath);
        }

        public static void WriteXml(DataSet ds, string xmlPath)
        {
            if (ds == null) throw new ArgumentNullException(nameof(ds));
            var dir = Path.GetDirectoryName(xmlPath);
            if (!string.IsNullOrWhiteSpace(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);
            ds.WriteXml(xmlPath, XmlWriteMode.WriteSchema);
        }

        private static DataTable BuildHeaderTable(UniversalReportPayload payload)
        {
            var dt = new DataTable(HeaderTableName);
            dt.Columns.Add("ReportKey", typeof(string));
            dt.Columns.Add("DisplayTitle", typeof(string));
            dt.Columns.Add("TemplateKey", typeof(string));
            dt.Columns.Add("RecipeType", typeof(string));
            dt.Columns.Add("BatchId", typeof(string));
            dt.Columns.Add("LotNo", typeof(string));
            dt.Columns.Add("Machine", typeof(string));
            dt.Columns.Add("PrintedBy", typeof(string));
            dt.Columns.Add("PrintedOn", typeof(DateTime));
            dt.Columns.Add("CheckedBy", typeof(string));
            dt.Columns.Add("ApprovedBy", typeof(string));
            dt.Columns.Add("IsApproved", typeof(bool));
            dt.Columns.Add("CompanyName", typeof(string));
            dt.Columns.Add("SiteName", typeof(string));

            foreach (var key in payload.Raw.Keys)
            {
                if (!dt.Columns.Contains(key))
                    dt.Columns.Add(key, typeof(string));
            }

            var row = dt.NewRow();
            row["ReportKey"] = payload.ReportKey;
            row["DisplayTitle"] = payload.DisplayTitle;
            row["TemplateKey"] = payload.TemplateKey;
            row["RecipeType"] = payload.RecipeType;
            row["BatchId"] = payload.BatchId;
            row["LotNo"] = payload.LotNo ?? string.Empty;
            row["Machine"] = payload.Machine ?? string.Empty;
            row["PrintedBy"] = payload.PrintedBy ?? string.Empty;
            row["PrintedOn"] = payload.PrintedOn;
            row["CheckedBy"] = payload.CheckedBy ?? string.Empty;
            row["ApprovedBy"] = payload.ApprovedBy ?? string.Empty;
            row["IsApproved"] = payload.IsApproved;
            row["CompanyName"] = payload.SiteConfiguration?.CompanyName ?? string.Empty;
            row["SiteName"] = payload.SiteConfiguration?.SiteName ?? string.Empty;

            foreach (var kv in payload.Raw)
            {
                row[kv.Key] = kv.Value?.ToString() ?? string.Empty;
            }

            dt.Rows.Add(row);
            return dt;
        }

        private static string SanitizeTableName(string name, DataSet ds)
        {
            var clean = string.IsNullOrWhiteSpace(name) ? "CustomTable" : name.Trim();
            var candidate = clean;
            int idx = 1;
            while (ds.Tables.Contains(candidate))
                candidate = $"{clean}_{idx++}";
            return candidate;
        }
    }
}
