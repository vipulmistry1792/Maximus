using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Maximus.Core.Enums;
using Maximus.Infrastructure.Opc.S7;

namespace Maximus.ConfigUI.Services;

public enum WinCcAddressKind
{
    ValidS7 = 0,
    ValidOpcOrRaw = 1,
    SymbolicOms = 2,
    Unaddressed = 3,
    Internal = 4
}

public sealed class WinCcParsedConnectionDto
{
    public string Name { get; set; } = string.Empty;
    public string Driver { get; set; } = string.Empty;
    public string ChannelUnit { get; set; } = string.Empty;
    public string RawParameters { get; set; } = string.Empty;
    public string PlcName { get; set; } = string.Empty;
    public string Protocol { get; set; } = "S7";
    public string EndpointUrl { get; set; } = string.Empty;
    public string PlcIp { get; set; } = string.Empty;
    public int Rack { get; set; } = 0;
    public int Slot { get; set; } = 1;
}

public sealed class WinCcParsedTagDto
{
    public string WinCcName { get; set; } = string.Empty;
    public string Comment { get; set; } = string.Empty;
    public string WinCcDataType { get; set; } = string.Empty;
    public int WinCcLength { get; set; }
    public string FormatAdaptation { get; set; } = string.Empty;
    public string ConnectionName { get; set; } = string.Empty;
    public string GroupName { get; set; } = string.Empty;
    public string RawAddress { get; set; } = string.Empty;
    public string AsTagName { get; set; } = string.Empty;
    public string NameSpace { get; set; } = string.Empty;
    public string NodeId { get; set; } = string.Empty;
    public TagDataType DataType { get; set; } = TagDataType.Double;
    public WinCcAddressKind AddressKind { get; set; } = WinCcAddressKind.ValidS7;
    public string StatusNote { get; set; } = string.Empty;
    public bool IsExternal =>
        !string.IsNullOrWhiteSpace(ConnectionName) &&
        !ConnectionName.Equals("Internal tags", StringComparison.OrdinalIgnoreCase);
}

public sealed class WinCcTagExportParseResult
{
    public bool Success { get; set; } = true;
    public string Message { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string SourceFormat { get; set; } = string.Empty;
    public List<WinCcParsedConnectionDto> Connections { get; set; } = new();
    public List<string> Groups { get; set; } = new();
    public List<WinCcParsedTagDto> Tags { get; set; } = new();
}

public interface IWinCcTagExportParserService
{
    WinCcTagExportParseResult Parse(Stream stream, string fileName);
}

/// <summary>
/// Parses WinCC Explorer Tag Management exports in both tab-delimited <c>.txt</c>
/// and Excel <c>.xlsx</c> formats, translating connections and S7 operands into
/// <c>Maximus.DataService</c> <c>ServerConfiguration</c> and <c>TagMaster</c> models.
/// </summary>
public sealed class WinCcTagExportParserService : IWinCcTagExportParserService
{
    private static readonly XNamespace NsMain = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace NsRels = "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly XNamespace NsDocRels = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    private static readonly Regex Ipv4Regex = new(@"\b(?:\d{1,3}\.){3}\d{1,3}\b", RegexOptions.Compiled);
    private static readonly Regex DbBitCommaRegex = new(@"^DB(\d+)\s*,\s*D(?:X|BX)?(\d+)\.(\d+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex DbWordCommaRegex = new(@"^DB(\d+)\s*,\s*D(?:BW|W)(\d+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex DbDwordCommaRegex = new(@"^DB(\d+)\s*,\s*D(?:BD|D)(\d+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex DbByteCommaRegex = new(@"^DB(\d+)\s*,\s*D(?:BB|B)(\d+)(?:\.(\d+))?$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public WinCcTagExportParseResult Parse(Stream stream, string fileName)
    {
        var result = new WinCcTagExportParseResult
        {
            FileName = Path.GetFileName(fileName ?? string.Empty)
        };

        if (stream == null || !stream.CanRead)
        {
            result.Success = false;
            result.Message = "Uploaded file stream is empty or unreadable.";
            return result;
        }

        try
        {
            var ext = Path.GetExtension(result.FileName).ToLowerInvariant();
            if (ext == ".xlsx")
            {
                result.SourceFormat = "WinCC Excel (.xlsx)";
                ParseXlsx(stream, result);
            }
            else if (ext == ".txt" || ext == ".tsv" || ext == ".csv" || string.IsNullOrEmpty(ext))
            {
                result.SourceFormat = "WinCC Text (.txt)";
                ParseText(stream, result);
            }
            else
            {
                result.Success = false;
                result.Message = $"Unsupported file extension '{ext}'. Please upload a WinCC .txt or .xlsx export file.";
                return result;
            }

            if (result.Connections.Count == 0 && result.Tags.Count == 0)
            {
                result.Success = false;
                result.Message = "No WinCC connections or tags were found in the uploaded file.";
                return result;
            }

            result.Groups = result.Tags
                .Select(t => t.GroupName)
                .Concat(result.Groups)
                .Where(g => !string.IsNullOrWhiteSpace(g))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(g => g, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var extCount = result.Tags.Count(t => t.IsExternal);
            var validS7Count = result.Tags.Count(t => t.IsExternal && t.AddressKind == WinCcAddressKind.ValidS7);
            result.Message = $"Parsed {result.Connections.Count} connection(s) and {result.Tags.Count} tag(s) " +
                             $"({extCount} external, {validS7Count} valid S7 addresses) from {result.FileName}.";
            return result;
        }
        catch (Exception ex)
        {
            result.Success = false;
            result.Message = $"Failed to parse WinCC export: {ex.Message}";
            return result;
        }
    }

    // -------------------------------------------------------------------------
    // Tab-delimited .TXT parser (DmConnection, DmGroup, DmTag)
    // -------------------------------------------------------------------------
    private static void ParseText(Stream stream, WinCcTagExportParseResult result)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);

        string currentSection = string.Empty;
        Dictionary<string, int>? colMap = null;

        while (!reader.EndOfStream)
        {
            var line = reader.ReadLine();
            if (line == null) break;
            if (string.IsNullOrWhiteSpace(line))
            {
                colMap = null;
                continue;
            }

            var cells = line.Split('\t');
            var first = cells[0].Trim();

            if (IsSectionMarker(first))
            {
                currentSection = first;
                colMap = null;
                continue;
            }

            if (colMap == null && IsTokenHeaderRow(cells))
            {
                colMap = BuildTokenColumnMap(cells);
                continue;
            }

            if (colMap != null && IsDisplayHeaderRow(cells))
                continue;

            if (colMap == null)
                continue;

            ProcessSectionRow(currentSection, colMap, idx => idx >= 0 && idx < cells.Length ? cells[idx] : string.Empty, result);
        }
    }

    // -------------------------------------------------------------------------
    // Excel .XLSX parser (native ZipArchive + XDocument)
    // -------------------------------------------------------------------------
    private static void ParseXlsx(Stream stream, WinCcTagExportParseResult result)
    {
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);

        var sharedStrings = ReadSharedStrings(zip);
        var sheets = ReadSheetTargets(zip);

        if (sheets.Count == 0)
        {
            result.Success = false;
            result.Message = "Invalid Excel workbook: no worksheets found.";
            return;
        }

        foreach (var (sheetName, zipPath) in sheets)
        {
            var entry = zip.GetEntry(zipPath);
            if (entry == null) continue;

            using var s = entry.Open();
            var doc = XDocument.Load(s);

            string currentSection = InferSectionFromSheetName(sheetName);
            Dictionary<string, int>? colMap = null;

            foreach (var row in doc.Descendants(NsMain + "row"))
            {
                var rowValues = ExtractRowCells(row, sharedStrings);
                if (rowValues.Length == 0 || rowValues.All(string.IsNullOrWhiteSpace))
                    continue;

                var first = rowValues[0].Trim();
                if (IsSectionMarker(first))
                {
                    currentSection = first;
                    colMap = null;
                    continue;
                }

                if (colMap == null && IsTokenHeaderRow(rowValues))
                {
                    colMap = BuildTokenColumnMap(rowValues);
                    continue;
                }

                if (colMap != null && IsDisplayHeaderRow(rowValues))
                    continue;

                if (colMap == null)
                    continue;

                ProcessSectionRow(currentSection, colMap, idx => idx >= 0 && idx < rowValues.Length ? rowValues[idx] : string.Empty, result);
            }
        }
    }

    private static List<string> ReadSharedStrings(ZipArchive zip)
    {
        var list = new List<string>();
        var sstEntry = zip.GetEntry("xl/sharedStrings.xml");
        if (sstEntry == null) return list;

        using var s = sstEntry.Open();
        var doc = XDocument.Load(s);
        foreach (var si in doc.Descendants(NsMain + "si"))
        {
            list.Add(string.Concat(si.Descendants(NsMain + "t").Select(t => t.Value)));
        }
        return list;
    }

    private static List<(string Name, string ZipPath)> ReadSheetTargets(ZipArchive zip)
    {
        var list = new List<(string, string)>();
        var wbEntry = zip.GetEntry("xl/workbook.xml");
        var relsEntry = zip.GetEntry("xl/_rels/workbook.xml.rels");
        if (wbEntry == null || relsEntry == null) return list;

        var relMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        using (var rs = relsEntry.Open())
        {
            var rDoc = XDocument.Load(rs);
            foreach (var rel in rDoc.Descendants(NsRels + "Relationship"))
            {
                var id = rel.Attribute("Id")?.Value;
                var tgt = rel.Attribute("Target")?.Value;
                if (!string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(tgt))
                    relMap[id] = tgt;
            }
        }

        using (var ws = wbEntry.Open())
        {
            var wbDoc = XDocument.Load(ws);
            foreach (var sh in wbDoc.Descendants(NsMain + "sheet"))
            {
                var name = sh.Attribute("name")?.Value ?? string.Empty;
                var rid = sh.Attribute(NsDocRels + "id")?.Value ?? string.Empty;
                if (relMap.TryGetValue(rid, out var target))
                {
                    var normalized = target.TrimStart('/');
                    if (!normalized.StartsWith("xl/", StringComparison.OrdinalIgnoreCase))
                        normalized = "xl/" + normalized;
                    list.Add((name, normalized));
                }
            }
        }

        return list;
    }

    private static string[] ExtractRowCells(XElement row, List<string> sharedStrings)
    {
        var cells = new SortedDictionary<int, string>();
        int nextFallbackCol = 0;

        foreach (var c in row.Elements(NsMain + "c"))
        {
            var refAttr = c.Attribute("r")?.Value ?? string.Empty;
            var colLetters = Regex.Replace(refAttr, @"\d", string.Empty);
            int colIdx = string.IsNullOrEmpty(colLetters) ? nextFallbackCol : ColumnLettersToIndex(colLetters);
            nextFallbackCol = colIdx + 1;

            var tAttr = c.Attribute("t")?.Value;
            string val;
            if (string.Equals(tAttr, "inlineStr", StringComparison.OrdinalIgnoreCase))
            {
                val = string.Concat(c.Descendants(NsMain + "t").Select(t => t.Value));
            }
            else
            {
                var raw = c.Element(NsMain + "v")?.Value ?? string.Empty;
                if (string.Equals(tAttr, "s", StringComparison.OrdinalIgnoreCase) &&
                    int.TryParse(raw, out var sstIdx) &&
                    sstIdx >= 0 && sstIdx < sharedStrings.Count)
                {
                    val = sharedStrings[sstIdx];
                }
                else
                {
                    val = raw;
                }
            }

            cells[colIdx] = val;
        }

        if (cells.Count == 0) return Array.Empty<string>();
        int maxCol = cells.Keys.Max();
        var arr = new string[maxCol + 1];
        Array.Fill(arr, string.Empty);
        foreach (var kvp in cells) arr[kvp.Key] = kvp.Value;
        return arr;
    }

    private static int ColumnLettersToIndex(string letters)
    {
        int sum = 0;
        foreach (char ch in letters.ToUpperInvariant())
        {
            if (ch < 'A' || ch > 'Z') continue;
            sum = sum * 26 + (ch - 'A' + 1);
        }
        return Math.Max(0, sum - 1);
    }

    // -------------------------------------------------------------------------
    // Shared WinCC Section Decoding
    // -------------------------------------------------------------------------
    private static bool IsSectionMarker(string token) =>
        token.Equals("DmConnection", StringComparison.OrdinalIgnoreCase) ||
        token.Equals("DmGroup", StringComparison.OrdinalIgnoreCase) ||
        token.Equals("DmStructtype", StringComparison.OrdinalIgnoreCase) ||
        token.Equals("DmStructtypeElement", StringComparison.OrdinalIgnoreCase) ||
        token.Equals("DmStructtag", StringComparison.OrdinalIgnoreCase) ||
        token.Equals("DmTag", StringComparison.OrdinalIgnoreCase);

    private static string InferSectionFromSheetName(string sheetName) => sheetName.Trim().ToLowerInvariant() switch
    {
        "connections" => "DmConnection",
        "groups" => "DmGroup",
        "structure tags" => "DmStructtag",
        "tags" => "DmTag",
        _ => string.Empty
    };

    private static bool IsTokenHeaderRow(string[] cells) =>
        cells.Length > 0 && cells[0].Trim().StartsWith("[NAME]", StringComparison.OrdinalIgnoreCase);

    private static bool IsDisplayHeaderRow(string[] cells) =>
        cells.Length > 0 && cells[0].Trim().Equals("Name", StringComparison.OrdinalIgnoreCase);

    private static Dictionary<string, int> BuildTokenColumnMap(string[] cells)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < cells.Length; i++)
        {
            var token = cells[i].Trim();
            if (!token.StartsWith('[')) continue;
            int close = token.IndexOf(']');
            if (close > 1)
            {
                var key = token[1..close].Trim().ToUpperInvariant();
                if (!map.ContainsKey(key)) map[key] = i;
            }
        }
        return map;
    }

    private static string GetCol(Dictionary<string, int> colMap, Func<int, string> getCell, string key)
    {
        return colMap.TryGetValue(key, out var idx) ? getCell(idx).Trim() : string.Empty;
    }

    private static void ProcessSectionRow(
        string section,
        Dictionary<string, int> colMap,
        Func<int, string> getCell,
        WinCcTagExportParseResult result)
    {
        if (section.Equals("DmConnection", StringComparison.OrdinalIgnoreCase))
        {
            var name = GetCol(colMap, getCell, "NAME");
            if (string.IsNullOrWhiteSpace(name)) return;

            var conn = ParseConnection(
                name,
                GetCol(colMap, getCell, "CHANNEL"),
                GetCol(colMap, getCell, "CHANNELUNIT"),
                GetCol(colMap, getCell, "PARAMS"),
                GetCol(colMap, getCell, "PLCNAME"));

            result.Connections.Add(conn);
        }
        else if (section.Equals("DmGroup", StringComparison.OrdinalIgnoreCase))
        {
            var grp = GetCol(colMap, getCell, "NAME");
            if (!string.IsNullOrWhiteSpace(grp))
                result.Groups.Add(grp);
        }
        else if (section.Equals("DmTag", StringComparison.OrdinalIgnoreCase))
        {
            var name = GetCol(colMap, getCell, "NAME");
            if (string.IsNullOrWhiteSpace(name)) return;

            var dto = ParseTag(
                name,
                GetCol(colMap, getCell, "COMMENT"),
                GetCol(colMap, getCell, "TYPE"),
                GetCol(colMap, getCell, "LENGTH"),
                GetCol(colMap, getCell, "FORMAT"),
                GetCol(colMap, getCell, "CONNECTION"),
                GetCol(colMap, getCell, "GROUP"),
                GetCol(colMap, getCell, "ADDRPARAMS"),
                GetCol(colMap, getCell, "PLCVARIABLENAME"),
                GetCol(colMap, getCell, "PLCBLOCKNAME"));

            result.Tags.Add(dto);
        }
    }

    private static WinCcParsedConnectionDto ParseConnection(
        string name, string driver, string channelUnit, string rawParams, string plcName)
    {
        var dto = new WinCcParsedConnectionDto
        {
            Name = name,
            Driver = driver,
            ChannelUnit = channelUnit,
            RawParameters = rawParams,
            PlcName = plcName
        };

        var driverLower = driver.ToLowerInvariant();
        if (driverLower.Contains("opc ua") || rawParams.Contains("opc.tcp://", StringComparison.OrdinalIgnoreCase))
        {
            dto.Protocol = "Ua";
            var m = Regex.Match(rawParams, @"opc\.tcp://[^\s!;]+", RegexOptions.IgnoreCase);
            dto.EndpointUrl = m.Success ? m.Value : "opc.tcp://localhost:4840";
        }
        else if (driverLower.Contains("opc"))
        {
            dto.Protocol = "Da";
            dto.EndpointUrl = rawParams;
        }
        else
        {
            // SIMATIC S7-1200, S7-1500 Channel (OMS+) or SIMATIC S7 Protocol Suite
            dto.Protocol = "S7";
            var ipMatch = Ipv4Regex.Match(rawParams);
            dto.PlcIp = ipMatch.Success ? ipMatch.Value : string.Empty;

            // Classic S7 Protocol Suite params look like: IP,0,1 or IP,,0,2
            int rack = 0;
            int slot = 1;
            if (!string.IsNullOrEmpty(dto.PlcIp) && !rawParams.Contains('!'))
            {
                var tailParts = rawParams.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
                var nums = tailParts.Where(p => int.TryParse(p.Trim(), out _)).Select(p => int.Parse(p.Trim())).ToList();
                if (nums.Count >= 2)
                {
                    rack = nums[^2];
                    slot = nums[^1];
                }
            }
            dto.Rack = rack;
            dto.Slot = slot;
            dto.EndpointUrl = !string.IsNullOrEmpty(dto.PlcIp)
                ? $"s7://{dto.PlcIp}?rack={rack}&slot={slot}"
                : "s7://192.168.0.1?rack=0&slot=1";
        }

        return dto;
    }

    private static WinCcParsedTagDto ParseTag(
        string name, string comment, string winCcType, string lengthStr, string format,
        string connection, string group, string rawAddress, string asTagName, string nameSpace)
    {
        int.TryParse(lengthStr, out var length);
        var dataType = MapDataType(winCcType);
        bool isInternal = string.IsNullOrWhiteSpace(connection) ||
                          connection.Equals("Internal tags", StringComparison.OrdinalIgnoreCase);

        var (nodeId, kind, note) = ConvertAddress(rawAddress, dataType, isInternal);

        return new WinCcParsedTagDto
        {
            WinCcName = name,
            Comment = comment,
            WinCcDataType = winCcType,
            WinCcLength = length,
            FormatAdaptation = format,
            ConnectionName = connection,
            GroupName = group,
            RawAddress = rawAddress,
            AsTagName = asTagName,
            NameSpace = nameSpace,
            NodeId = nodeId,
            DataType = dataType,
            AddressKind = kind,
            StatusNote = note
        };
    }

    public static TagDataType MapDataType(string? winCcType)
    {
        var t = (winCcType ?? string.Empty).Trim().ToLowerInvariant();
        if (t.Contains("binary") || t.Contains("bool")) return TagDataType.Bool;
        if (t.Contains("8-bit") && !t.Contains("text")) return TagDataType.Int;
        if (t.Contains("16-bit") && !t.Contains("text")) return TagDataType.Int;
        if (t.Contains("32-bit") && !t.Contains("ieee") && !t.Contains("float")) return TagDataType.Long;
        if (t.Contains("64-bit") || t.Contains("lreal")) return TagDataType.Double;
        if (t.Contains("32-bit ieee") || t.Contains("float") || t.Contains("real")) return TagDataType.Float;
        if (t.Contains("text") || t.Contains("string")) return TagDataType.String;
        if (t.Contains("date")) return TagDataType.DateTime;
        return TagDataType.Double;
    }

    public static (string NodeId, WinCcAddressKind Kind, string Note) ConvertAddress(
        string? rawAddress, TagDataType dataType, bool isInternal)
    {
        if (isInternal)
            return (string.Empty, WinCcAddressKind.Internal, "WinCC Internal tag (no PLC address)");

        var raw = (rawAddress ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(raw))
            return (string.Empty, WinCcAddressKind.Unaddressed, "Blank address in WinCC export");

        if (raw.StartsWith("0001:TS:", StringComparison.OrdinalIgnoreCase))
            return (raw, WinCcAddressKind.SymbolicOms, "Symbolic OMS+ address (enter DB address or use OPC UA)");

        if (raw.StartsWith("ns=", StringComparison.OrdinalIgnoreCase))
            return (raw, WinCcAddressKind.ValidOpcOrRaw, "OPC UA NodeId");

        string candidate = NormalizeS7Address(raw);
        if (TryValidateS7(candidate, dataType))
            return (candidate, WinCcAddressKind.ValidS7, $"Converted from '{raw}'");

        return (candidate, WinCcAddressKind.ValidOpcOrRaw, $"Unverified S7 syntax '{candidate}'");
    }

    public static string NormalizeS7Address(string raw)
    {
        var s = raw.Trim();

        var mBit = DbBitCommaRegex.Match(s);
        if (mBit.Success)
            return $"DB{mBit.Groups[1].Value}.DBX{mBit.Groups[2].Value}.{mBit.Groups[3].Value}";

        var mDword = DbDwordCommaRegex.Match(s);
        if (mDword.Success)
            return $"DB{mDword.Groups[1].Value}.DBD{mDword.Groups[2].Value}";

        var mWord = DbWordCommaRegex.Match(s);
        if (mWord.Success)
            return $"DB{mWord.Groups[1].Value}.DBW{mWord.Groups[2].Value}";

        var mByte = DbByteCommaRegex.Match(s);
        if (mByte.Success)
        {
            return mByte.Groups[3].Success
                ? $"DB{mByte.Groups[1].Value}.DBB{mByte.Groups[2].Value}.{mByte.Groups[3].Value}"
                : $"DB{mByte.Groups[1].Value}.DBB{mByte.Groups[2].Value}";
        }

        // Fallback: comma -> dot for general forms like DB100,DBD0
        if (s.Contains(','))
            s = Regex.Replace(s, @"\s*,\s*", ".");

        return s;
    }

    private static bool TryValidateS7(string address, TagDataType dt)
    {
        try
        {
            S7Address.Parse(address, dt);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
