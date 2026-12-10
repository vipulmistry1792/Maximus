using System.Globalization;
using System.Text.RegularExpressions;
using Maximus.Core.Enums;

namespace Maximus.Infrastructure.Opc.Modbus;

public enum ModbusArea
{
    Coil = 1,
    DiscreteInput = 2,
    HoldingRegister = 3,
    InputRegister = 4
}

public enum ModbusWordOrder
{
    AbCd = 0, // Big-endian word & byte order (standard)
    CdAb = 1, // Swapped 16-bit words (Schneider/Delta/Siemens/Wago floats)
    BaDc = 2, // Byte-swapped within words
    DcBa = 3  // Little-endian
}

/// <summary>
/// Enterprise Modbus address descriptor supporting Modicon 5/6-digit, IEC/prefix syntax,
/// bit-of-register extraction (HR:100.3), unit ID overrides (2@HR:100), endianness swaps,
/// unsigned decoding (?unsigned=true), and linear engineering scaling (?scale=0.1&amp;offset=0).
/// </summary>
public sealed record ModbusAddress(
    ModbusArea Area,
    ushort Address,
    ushort RegisterCount,
    int? BitIndex,
    byte? UnitIdOverride,
    ModbusWordOrder? WordOrderOverride,
    TagDataType DataType,
    bool Unsigned = false,
    double Scale = 1.0,
    double Offset = 0.0)
{
    private static readonly Regex ExplicitRe = new(
        @"^(?:(\d+)@)?(HR|HREG|4X|IR|IREG|3X|DI|1X|COIL|C|0X)[:\.](\d+)(?:\.(\d+))?(?::(\d+))?$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex NumericRe = new(
        @"^(?:(\d+)@)?(\d{1,6})(?:\.(\d+))?(?::(\d+))?$",
        RegexOptions.Compiled);

    public static ModbusAddress Parse(string nodeId, TagDataType dt, ModbusWordOrder defaultOrder = ModbusWordOrder.AbCd)
    {
        if (string.IsNullOrWhiteSpace(nodeId))
            throw new FormatException("Modbus address cannot be empty.");

        var raw = nodeId.Trim();
        byte? unitOverride = null;
        ModbusWordOrder? orderOverride = null;
        int? lenOverride = null;
        bool unsigned = false;
        double scale = 1.0;
        double offset = 0.0;

        var metaIdx = raw.IndexOfAny(new[] { '?', ';' });
        if (metaIdx >= 0)
        {
            var meta = raw[(metaIdx + 1)..];
            raw = raw[..metaIdx].Trim();
            foreach (var part in meta.Split(new[] { '&', ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = part.Split('=', 2);
                if (kv.Length == 2)
                {
                    var k = kv[0].Trim().ToLowerInvariant();
                    var v = kv[1].Trim();
                    if (k is "unit" or "unitid" or "slave" or "slaveid" && byte.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var u))
                        unitOverride = u;
                    else if (k is "swap" or "order" or "wordorder")
                        orderOverride = ParseWordOrder(v);
                    else if (k is "len" or "regs" or "count" && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var l) && l > 0)
                        lenOverride = l;
                    else if (k is "unsigned" && bool.TryParse(v, out var us))
                        unsigned = us;
                    else if (k is "scale" && double.TryParse(v, NumberStyles.Any, CultureInfo.InvariantCulture, out var sc))
                        scale = sc;
                    else if (k is "offset" && double.TryParse(v, NumberStyles.Any, CultureInfo.InvariantCulture, out var of))
                        offset = of;
                }
                else
                {
                    var tok = part.Trim();
                    if (tok.Equals("unsigned", StringComparison.OrdinalIgnoreCase))
                        unsigned = true;
                    else if (TryParseWordOrder(tok, out var wo))
                        orderOverride = wo;
                }
            }
        }

        ModbusArea area;
        ushort address;
        int? bitIndex = null;
        ushort count;

        var mExp = ExplicitRe.Match(raw);
        if (mExp.Success)
        {
            if (mExp.Groups[1].Success)
                unitOverride ??= byte.Parse(mExp.Groups[1].Value, CultureInfo.InvariantCulture);

            area = mExp.Groups[2].Value.ToUpperInvariant() switch
            {
                "HR" or "HREG" or "4X" => ModbusArea.HoldingRegister,
                "IR" or "IREG" or "3X" => ModbusArea.InputRegister,
                "DI" or "1X" => ModbusArea.DiscreteInput,
                "COIL" or "C" or "0X" => ModbusArea.Coil,
                _ => throw new FormatException($"Unknown Modbus area in '{nodeId}'.")
            };

            uint parsedAddr = uint.Parse(mExp.Groups[3].Value, CultureInfo.InvariantCulture);
            if (parsedAddr > ushort.MaxValue)
                throw new FormatException($"Modbus address out of range in '{nodeId}'.");
            address = (ushort)parsedAddr;

            if (mExp.Groups[4].Success)
                bitIndex = int.Parse(mExp.Groups[4].Value, CultureInfo.InvariantCulture);
            if (mExp.Groups[5].Success)
                lenOverride ??= int.Parse(mExp.Groups[5].Value, CultureInfo.InvariantCulture);
        }
        else
        {
            var mNum = NumericRe.Match(raw);
            if (!mNum.Success)
                throw new FormatException(
                    $"Unrecognised Modbus address '{nodeId}'. Use e.g. HR:100, IR:10, C:0, DI:0, 40001, 30001, HR:100.3 (bit).");

            if (mNum.Groups[1].Success)
                unitOverride ??= byte.Parse(mNum.Groups[1].Value, CultureInfo.InvariantCulture);

            var numStr = mNum.Groups[2].Value;
            uint num = uint.Parse(numStr, CultureInfo.InvariantCulture);
            (area, address) = MapModiconNumber(numStr, num);

            if (mNum.Groups[3].Success)
                bitIndex = int.Parse(mNum.Groups[3].Value, CultureInfo.InvariantCulture);
            if (mNum.Groups[4].Success)
                lenOverride ??= int.Parse(mNum.Groups[4].Value, CultureInfo.InvariantCulture);
        }

        if (bitIndex is < 0 or > 15)
            throw new FormatException($"Modbus register bit index must be 0..15 in '{nodeId}'.");

        if (bitIndex.HasValue || area is ModbusArea.Coil or ModbusArea.DiscreteInput)
            count = 1;
        else if (lenOverride.HasValue)
            count = (ushort)Math.Clamp(lenOverride.Value, 1, 125);
        else
            count = DefaultRegisterCount(dt);

        return new ModbusAddress(area, address, count, bitIndex, unitOverride, orderOverride ?? defaultOrder, dt, unsigned, scale, offset);
    }

    private static (ModbusArea Area, ushort Addr) MapModiconNumber(string numStr, uint num)
    {
        if (numStr.Length >= 6)
        {
            if (num >= 400001 && num <= 465536) return (ModbusArea.HoldingRegister, (ushort)(num - 400001));
            if (num >= 300001 && num <= 365536) return (ModbusArea.InputRegister, (ushort)(num - 300001));
            if (num >= 100001 && num <= 165536) return (ModbusArea.DiscreteInput, (ushort)(num - 100001));
            if (num >= 1 && num <= 65536) return (ModbusArea.Coil, (ushort)(num - 1));
        }

        if (num >= 40001 && num <= 49999) return (ModbusArea.HoldingRegister, (ushort)(num - 40001));
        if (num >= 30001 && num <= 39999) return (ModbusArea.InputRegister, (ushort)(num - 30001));
        if (num >= 10001 && num <= 19999) return (ModbusArea.DiscreteInput, (ushort)(num - 10001));
        if (numStr.StartsWith('0') && num >= 1 && num <= 9999) return (ModbusArea.Coil, (ushort)(num - 1));

        if (num <= ushort.MaxValue) return (ModbusArea.HoldingRegister, (ushort)num);
        throw new FormatException($"Modicon number '{numStr}' is out of range.");
    }

    public static ushort DefaultRegisterCount(TagDataType dt) => dt switch
    {
        TagDataType.Bool => 1,
        TagDataType.Int => 1,
        TagDataType.Long => 2,
        TagDataType.Float => 2,
        TagDataType.Double => 4,
        TagDataType.String => 16,
        TagDataType.DateTime => 4,
        _ => 1
    };

    public static ModbusWordOrder ParseWordOrder(string s)
    {
        if (TryParseWordOrder(s, out var wo)) return wo;
        throw new FormatException($"Invalid Modbus word order '{s}'. Expected ABCD, CDAB, BADC, or DCBA.");
    }

    public static bool TryParseWordOrder(string s, out ModbusWordOrder order)
    {
        switch (s.Trim().ToUpperInvariant())
        {
            case "ABCD" or "BE" or "BIGENDIAN": order = ModbusWordOrder.AbCd; return true;
            case "CDAB" or "WORDSWAP" or "SWAPPED": order = ModbusWordOrder.CdAb; return true;
            case "BADC" or "BYTESWAP": order = ModbusWordOrder.BaDc; return true;
            case "DCBA" or "LE" or "LITTLEENDIAN": order = ModbusWordOrder.DcBa; return true;
            default: order = ModbusWordOrder.AbCd; return false;
        }
    }
}
