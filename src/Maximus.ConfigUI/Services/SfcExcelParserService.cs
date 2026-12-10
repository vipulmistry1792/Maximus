using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Maximus.ConfigUI.Services;

public sealed class SfcStepDefinitionDto
{
    public int StepNo { get; set; }
    public string StepName { get; set; } = string.Empty;
}

public sealed class SfcExcelParseResult
{
    public bool Success { get; set; } = true;
    public string Message { get; set; } = string.Empty;
    public List<string> SheetNames { get; set; } = new();
    public string SelectedSheet { get; set; } = string.Empty;
    public List<SfcStepDefinitionDto> Steps { get; set; } = new();
}

public interface ISfcExcelParserService
{
    SfcExcelParseResult Parse(Stream stream, string? requestedSheet = null);
}

public sealed class SfcExcelParserService : ISfcExcelParserService
{
    private static readonly XNamespace NsMain = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace NsRels = "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly XNamespace NsDocRels = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    public SfcExcelParseResult Parse(Stream stream, string? requestedSheet = null)
    {
        var result = new SfcExcelParseResult();

        try
        {
            using var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);

            var sharedStrings = new List<string>();
            var sstEntry = zip.GetEntry("xl/sharedStrings.xml");
            if (sstEntry != null)
            {
                using var s = sstEntry.Open();
                var doc = XDocument.Load(s);
                foreach (var si in doc.Descendants(NsMain + "si"))
                {
                    var text = string.Concat(si.Descendants(NsMain + "t").Select(t => t.Value));
                    sharedStrings.Add(text);
                }
            }

            var wbEntry = zip.GetEntry("xl/workbook.xml");
            var relsEntry = zip.GetEntry("xl/_rels/workbook.xml.rels");

            if (wbEntry == null || relsEntry == null)
            {
                result.Success = false;
                result.Message = "Invalid Excel workbook format: missing workbook.xml or rels.";
                return result;
            }

            var relMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            using (var relsStream = relsEntry.Open())
            {
                var relsDoc = XDocument.Load(relsStream);
                foreach (var rel in relsDoc.Descendants(NsRels + "Relationship"))
                {
                    var id = rel.Attribute("Id")?.Value;
                    var target = rel.Attribute("Target")?.Value;
                    if (!string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(target))
                    {
                        relMap[id] = target;
                    }
                }
            }

            var sheetTargetMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            using (var wbStream = wbEntry.Open())
            {
                var wbDoc = XDocument.Load(wbStream);
                foreach (var sheet in wbDoc.Descendants(NsMain + "sheet"))
                {
                    var name = sheet.Attribute("name")?.Value ?? "";
                    var rId = sheet.Attribute(NsDocRels + "id")?.Value ?? "";
                    if (!string.IsNullOrEmpty(name) && relMap.TryGetValue(rId, out var target))
                    {
                        result.SheetNames.Add(name);
                        sheetTargetMap[name] = target.StartsWith("worksheets/") ? target : "worksheets/" + target.TrimStart('/');
                    }
                }
            }

            if (result.SheetNames.Count == 0)
            {
                result.Success = false;
                result.Message = "No worksheets found in Excel file.";
                return result;
            }

            var targetSheet = !string.IsNullOrWhiteSpace(requestedSheet) && sheetTargetMap.ContainsKey(requestedSheet)
                ? requestedSheet
                : result.SheetNames.FirstOrDefault(s => !s.StartsWith("Sheet", StringComparison.OrdinalIgnoreCase)) ?? result.SheetNames[0];

            result.SelectedSheet = targetSheet;
            var sheetPath = "xl/" + sheetTargetMap[targetSheet];

            var sheetEntry = zip.GetEntry(sheetPath);
            if (sheetEntry == null)
            {
                result.Success = false;
                result.Message = $"Worksheet '{targetSheet}' entry not found at path '{sheetPath}'.";
                return result;
            }

            using (var sheetStream = sheetEntry.Open())
            {
                var sheetDoc = XDocument.Load(sheetStream);
                foreach (var row in sheetDoc.Descendants(NsMain + "row"))
                {
                    var cells = row.Elements(NsMain + "c").ToList();
                    string? colAVal = null;
                    string? colBVal = null;

                    foreach (var c in cells)
                    {
                        var cellRef = c.Attribute("r")?.Value ?? "";
                        var colLetter = Regex.Replace(cellRef, @"[\d]", "");
                        var cellType = c.Attribute("t")?.Value;
                        var rawVal = c.Element(NsMain + "v")?.Value;

                        string resolvedVal = rawVal ?? "";
                        if (cellType == "s" && int.TryParse(rawVal, out var sstIdx) && sstIdx >= 0 && sstIdx < sharedStrings.Count)
                        {
                            resolvedVal = sharedStrings[sstIdx];
                        }

                        if (colLetter.Equals("A", StringComparison.OrdinalIgnoreCase))
                        {
                            colAVal = resolvedVal.Trim();
                        }
                        else if (colLetter.Equals("B", StringComparison.OrdinalIgnoreCase))
                        {
                            colBVal = resolvedVal.Trim();
                        }
                    }

                    if (int.TryParse(colAVal, out var stepNo) && stepNo > 0)
                    {
                        var stepName = !string.IsNullOrWhiteSpace(colBVal) ? colBVal : $"Step {stepNo}";
                        result.Steps.Add(new SfcStepDefinitionDto
                        {
                            StepNo = stepNo,
                            StepName = stepName
                        });
                    }
                }
            }

            result.Message = $"Successfully loaded {result.Steps.Count} steps from sheet '{targetSheet}'.";
            return result;
        }
        catch (Exception ex)
        {
            result.Success = false;
            result.Message = $"Failed to parse Excel file: {ex.Message}";
            return result;
        }
    }
}
