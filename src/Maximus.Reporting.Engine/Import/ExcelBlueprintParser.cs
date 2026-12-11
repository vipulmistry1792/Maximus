#if !NETFRAMEWORK
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Maximus.Reporting.Engine.Import
{
    /// <summary>
    /// Zero-dependency OpenXML (.xlsx) parser that extracts title, page setup, header key-value pairs,
    /// tabular column headers/widths/formulas, and signature roles into a <see cref="TemplateBlueprint"/>.
    /// </summary>
    public static class ExcelBlueprintParser
    {
        private static readonly XNamespace NsMain = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private static readonly XNamespace NsRels = "http://schemas.openxmlformats.org/package/2006/relationships";
        private static readonly Regex CellRefRegex = new(@"^([A-Z]+)(\d+)$", RegexOptions.Compiled);
        private static readonly Regex UnitsParenRegex = new(@"^(.*?)\s*\(([^()]+)\)\s*$", RegexOptions.Compiled);

        public static TemplateBlueprint Parse(Stream stream, string fileName)
        {
            var bp = new TemplateBlueprint
            {
                SourceFileName = fileName,
                SourceKind = "Excel",
                SuggestedTemplateKey = SanitizeKey(Path.GetFileNameWithoutExtension(fileName))
            };

            using var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);

            var sharedStrings = ReadSharedStrings(zip);
            var sheetXmlPath = ResolveFirstSheetPath(zip);
            if (sheetXmlPath == null)
            {
                bp.Warnings.Add("No worksheet found inside workbook.");
                return bp;
            }

            var sheetEntry = zip.GetEntry(sheetXmlPath);
            if (sheetEntry == null)
            {
                bp.Warnings.Add($"Worksheet entry '{sheetXmlPath}' missing.");
                return bp;
            }

            XDocument sheetDoc;
            using (var ss = sheetEntry.Open())
                sheetDoc = XDocument.Load(ss);

            // Page setup
            var pageSetup = sheetDoc.Descendants(NsMain + "pageSetup").FirstOrDefault();
            if (pageSetup != null)
            {
                var orient = pageSetup.Attribute("orientation")?.Value;
                if (!string.IsNullOrWhiteSpace(orient) && orient.Equals("landscape", StringComparison.OrdinalIgnoreCase))
                    bp.Orientation = "Landscape";
                var paper = pageSetup.Attribute("paperSize")?.Value;
                if (paper == "1") bp.PageSize = "Letter";
                else if (paper == "8") bp.PageSize = "A3";
            }

            // Column widths
            var colWidths = new Dictionary<int, float>();
            foreach (var col in sheetDoc.Descendants(NsMain + "col"))
            {
                if (int.TryParse(col.Attribute("min")?.Value, out var min) &&
                    int.TryParse(col.Attribute("max")?.Value, out var max) &&
                    float.TryParse(col.Attribute("width")?.Value, NumberStyles.Any, CultureInfo.InvariantCulture, out var w))
                {
                    for (int c = min; c <= max; c++)
                        colWidths[c] = w;
                }
            }

            // Extract rows -> sorted cells
            var rows = new List<(int RowIndex, SortedDictionary<int, (string Text, string? Formula)> Cells)>();
            foreach (var rowEl in sheetDoc.Descendants(NsMain + "row"))
            {
                if (!int.TryParse(rowEl.Attribute("r")?.Value, out var rowIdx)) continue;
                var cells = new SortedDictionary<int, (string Text, string? Formula)>();

                foreach (var cEl in rowEl.Elements(NsMain + "c"))
                {
                    var refAttr = cEl.Attribute("r")?.Value;
                    if (string.IsNullOrWhiteSpace(refAttr)) continue;
                    int colIdx = ColumnLettersToIndex(refAttr!);
                    var text = ReadCellText(cEl, sharedStrings);
                    var formula = cEl.Element(NsMain + "f")?.Value;
                    if (!string.IsNullOrWhiteSpace(text) || !string.IsNullOrWhiteSpace(formula))
                        cells[colIdx] = (text.Trim(), formula);
                }

                if (cells.Count > 0)
                    rows.Add((rowIdx, cells));
            }

            if (rows.Count == 0)
            {
                bp.Warnings.Add("Worksheet appears empty.");
                return bp;
            }

            // Title detection (first row with 1-2 cells)
            int startIdx = 0;
            if (rows[0].Cells.Count <= 2)
            {
                bp.Title = rows[0].Cells.First().Value.Text;
                startIdx = 1;
            }

            // Find main table header row: first row with >= 3 non-empty text cells (after optional header metadata)
            int tableHeaderRowIdx = -1;
            for (int i = startIdx; i < rows.Count; i++)
            {
                if (rows[i].Cells.Count >= 3 && rows[i].Cells.Values.All(v => !double.TryParse(v.Text, out _)))
                {
                    tableHeaderRowIdx = i;
                    break;
                }
            }

            // Rows before table header with 2 or 4 cells become HeaderFields
            int headerLimit = tableHeaderRowIdx > 0 ? tableHeaderRowIdx : Math.Min(rows.Count, 8);
            for (int i = startIdx; i < headerLimit; i++)
            {
                var list = rows[i].Cells.Values.ToList();
                for (int k = 0; k + 1 < list.Count; k += 2)
                {
                    var lbl = list[k].Text.TrimEnd(':').Trim();
                    if (string.IsNullOrWhiteSpace(lbl)) continue;
                    bp.HeaderFields.Add(new BlueprintHeaderField
                    {
                        Label = lbl,
                        SampleValue = list[k + 1].Text
                    });
                }
            }

            // Build main table columns
            if (tableHeaderRowIdx >= 0)
            {
                var hdrCells = rows[tableHeaderRowIdx].Cells;
                var tbl = new BlueprintTable
                {
                    TableKey = "DataLog",
                    Title = "PROCESS DATA"
                };

                // Look at subsequent rows for sample values and formula aggregations (SUM/AVERAGE/MIN/MAX)
                var formulaByCol = new Dictionary<int, string>();
                var numericByCol = new Dictionary<int, bool>();
                for (int r = tableHeaderRowIdx + 1; r < rows.Count; r++)
                {
                    foreach (var kv in rows[r].Cells)
                    {
                        if (!string.IsNullOrWhiteSpace(kv.Value.Formula))
                        {
                            var f = kv.Value.Formula!.ToUpperInvariant();
                            if (f.StartsWith("SUM(")) formulaByCol[kv.Key] = "Sum";
                            else if (f.StartsWith("AVERAGE(") || f.StartsWith("AVG(")) formulaByCol[kv.Key] = "Average";
                            else if (f.StartsWith("MIN(")) formulaByCol[kv.Key] = "Min";
                            else if (f.StartsWith("MAX(")) formulaByCol[kv.Key] = "Max";
                        }
                        else if (double.TryParse(kv.Value.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out _))
                        {
                            numericByCol[kv.Key] = true;
                        }
                    }
                }

                foreach (var kv in hdrCells)
                {
                    var rawHeader = kv.Value.Text;
                    string caption = rawHeader;
                    string? units = null;
                    var m = UnitsParenRegex.Match(rawHeader);
                    if (m.Success)
                    {
                        caption = m.Groups[1].Value.Trim();
                        units = m.Groups[2].Value.Trim();
                    }

                    bool isNumeric = numericByCol.TryGetValue(kv.Key, out var n) && n;
                    tbl.Columns.Add(new BlueprintColumn
                    {
                        HeaderText = caption,
                        Units = units,
                        WidthWeight = colWidths.TryGetValue(kv.Key, out var w) ? Math.Max(40f, w * 8f) : 100f,
                        DataType = isNumeric ? "Number" : "Text",
                        Alignment = isNumeric ? "Right" : "Left",
                        FormatString = isNumeric ? "0.00" : null,
                        AggregationType = formulaByCol.TryGetValue(kv.Key, out var agg) ? agg : "None"
                    });
                }

                bp.Tables.Add(tbl);
            }

            // Detect signature roles near bottom rows
            int sigStep = 1;
            foreach (var r in rows.Skip(Math.Max(0, rows.Count - 6)))
            {
                foreach (var cell in r.Cells.Values)
                {
                    var txt = cell.Text;
                    if (txt.IndexOf("Prepared By", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        txt.IndexOf("Checked By", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        txt.IndexOf("Approved By", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        txt.IndexOf("Reviewed By", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        txt.IndexOf("QA", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        bp.Signatures.Add(new BlueprintSignatureRole
                        {
                            StepNumber = sigStep++,
                            Caption = txt.TrimEnd(':') + ":",
                            RoleName = txt.IndexOf("Approved", StringComparison.OrdinalIgnoreCase) >= 0 || txt.IndexOf("QA", StringComparison.OrdinalIgnoreCase) >= 0
                                ? "QAManager"
                                : "Supervisor"
                        });
                    }
                }
            }

            return bp;
        }

        private static List<string> ReadSharedStrings(ZipArchive zip)
        {
            var list = new List<string>();
            var entry = zip.GetEntry("xl/sharedStrings.xml");
            if (entry == null) return list;
            using var s = entry.Open();
            var doc = XDocument.Load(s);
            foreach (var si in doc.Descendants(NsMain + "si"))
                list.Add(string.Concat(si.Descendants(NsMain + "t").Select(t => t.Value)));
            return list;
        }

        private static string? ResolveFirstSheetPath(ZipArchive zip)
        {
            var wb = zip.GetEntry("xl/workbook.xml");
            var rels = zip.GetEntry("xl/_rels/workbook.xml.rels");
            if (wb == null || rels == null) return "xl/worksheets/sheet1.xml";

            var relMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            using (var rs = rels.Open())
            {
                var rdoc = XDocument.Load(rs);
                foreach (var r in rdoc.Descendants(NsRels + "Relationship"))
                {
                    var id = r.Attribute("Id")?.Value;
                    var target = r.Attribute("Target")?.Value;
                    if (!string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(target))
                        relMap[id!] = target!;
                }
            }

            using var ws = wb.Open();
            var wdoc = XDocument.Load(ws);
            var firstSheet = wdoc.Descendants(NsMain + "sheet").FirstOrDefault();
            var rid = firstSheet?.Attributes().FirstOrDefault(a => a.Name.LocalName == "id")?.Value;
            if (rid != null && relMap.TryGetValue(rid, out var targetPath))
            {
                var normalized = targetPath.TrimStart('/');
                return normalized.StartsWith("xl/", StringComparison.OrdinalIgnoreCase) ? normalized : "xl/" + normalized;
            }

            return "xl/worksheets/sheet1.xml";
        }

        private static string ReadCellText(XElement cEl, List<string> sharedStrings)
        {
            var t = cEl.Attribute("t")?.Value;
            if (t == "inlineStr")
                return string.Concat(cEl.Descendants(NsMain + "t").Select(x => x.Value));

            var v = cEl.Element(NsMain + "v")?.Value ?? string.Empty;
            if (t == "s" && int.TryParse(v, out var idx) && idx >= 0 && idx < sharedStrings.Count)
                return sharedStrings[idx];

            return v;
        }

        private static int ColumnLettersToIndex(string cellRef)
        {
            var m = CellRefRegex.Match(cellRef);
            if (!m.Success) return 0;
            int col = 0;
            foreach (char ch in m.Groups[1].Value)
                col = col * 26 + (ch - 'A' + 1);
            return col;
        }

        private static string SanitizeKey(string raw) =>
            Regex.Replace(string.IsNullOrWhiteSpace(raw) ? "IMPORTED" : raw.ToUpperInvariant(), @"[^A-Z0-9_-]", "-");
    }
}
#endif
