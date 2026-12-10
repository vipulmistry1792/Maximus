using System.Globalization;
using System.Text.RegularExpressions;
using Maximus.Core.Enums;

namespace Maximus.Infrastructure.Opc.S7;

/// <summary>
/// Parses classic Siemens STEP 7 operand addresses used in the tag NodeId field into a
/// normalised read descriptor. Supported forms:
///   DB&lt;n&gt;.DBX&lt;byte&gt;.&lt;bit&gt;   bool in a data block        (e.g. DB100.DBX0.3)
///   DB&lt;n&gt;.DBB&lt;byte&gt;          byte OR S7 STRING           (see rules below)
///   DB&lt;n&gt;.DBW&lt;byte&gt;          word / Int16 in a data block  (e.g. DB100.DBW4)
///   DB&lt;n&gt;.DBD&lt;byte&gt;          dword: DInt or Real           (e.g. DB100.DBD8)
///   M&lt;byte&gt;.&lt;bit&gt; / MB/ MW/ MD   bit-memory (merker)
///   I&lt;byte&gt;.&lt;bit&gt; / IB/ IW/ ID   process inputs
///   Q&lt;byte&gt;.&lt;bit&gt; / QB/ QW/ QD   process outputs
///
/// S7 STRING rule:
///   When the TagDataType is String, the DBB form is treated as an S7 STRING and the
///   default read length is 256 bytes (byte 0 = max, byte 1 = actual length, followed
///   by up to 254 characters). If the tag's declared max is smaller, the seed can pin
///   it with a trailing ".L" — e.g. DB38.DBB1024.32 → read 34 bytes (2 header + 32 chars).
///
/// The Sharp7 area codes are: DB=0x84, Inputs(PE)=0x81, Outputs(PA)=0x82, Merker(MK)=0x83.
/// The byte length to read is derived from the tag's TagDataType (Bool/Byte=1, Int=2,
/// DInt/Real=4, Double(LReal)=8, String=maxChars+2), so DBD can serve both DInt and Real.
/// </summary>
public sealed record S7Address(int Area, int DbNumber, int StartByte, int Bit, int ByteCount, TagDataType DataType)
{
    public const int AreaPe = 0x81, AreaPa = 0x82, AreaMk = 0x83, AreaDb = 0x84;

    /// <summary>Default S7 STRING max length when the seed does not pin one — matches STRING[254].</summary>
    public const int DefaultStringMax = 254;

    // Accepts trailing ".L" ONLY on DBB when the tag is a String (max chars). For DBX it's the bit.
    private static readonly Regex DbRe = new(
        @"^DB(\d+)\.DB([XBWD])(\d+)(?:\.(\d+))?$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex MemRe = new(
        @"^([MIQ])([XBWD]?)(\d+)(?:\.(\d+))?$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static S7Address Parse(string address, TagDataType dt)
    {
        if (string.IsNullOrWhiteSpace(address))
            throw new FormatException("Empty S7 address.");
        address = address.Trim();

        var m = DbRe.Match(address);
        if (m.Success)
        {
            int db = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            char size = char.ToUpperInvariant(m.Groups[2].Value[0]);
            int start = int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
            int tail = m.Groups[4].Success ? int.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture) : 0;

            // For DBX the trailing number is the bit.  For DBB + String the trailing
            // number is the STRING max length (chars).  Anywhere else it is ignored.
            int bit = size == 'X' ? tail : 0;
            int stringMax = (size == 'B' && dt == TagDataType.String)
                ? (tail > 0 ? tail : DefaultStringMax)
                : 0;

            return new S7Address(AreaDb, db, start, bit, ByteCountFor(size, dt, stringMax), dt);
        }

        var mm = MemRe.Match(address);
        if (mm.Success)
        {
            int area = char.ToUpperInvariant(mm.Groups[1].Value[0]) switch
            {
                'M' => AreaMk,
                'I' => AreaPe,
                'Q' => AreaPa,
                _ => AreaMk
            };
            char size = mm.Groups[2].Success && mm.Groups[2].Value.Length > 0
                ? char.ToUpperInvariant(mm.Groups[2].Value[0]) : 'X';
            int start = int.Parse(mm.Groups[3].Value, CultureInfo.InvariantCulture);
            int bit = mm.Groups[4].Success ? int.Parse(mm.Groups[4].Value, CultureInfo.InvariantCulture) : 0;
            return new S7Address(area, 0, start, bit, ByteCountFor(size, dt, 0), dt);
        }
        throw new FormatException($"Unrecognised S7 address '{address}'. " +
            "Use e.g. DB100.DBD0, DB100.DBW4, DB100.DBX0.1, MW10, I0.0, Q0.1, DB38.DBB0 (string).");
    }

    private static int ByteCountFor(char sizeToken, TagDataType dt, int stringMax) => dt switch
    {
        TagDataType.Bool => 1,
        TagDataType.Int => 2,
        TagDataType.Long => 4,
        TagDataType.Float => 4,
        TagDataType.Double => 8,
        TagDataType.String => (stringMax > 0 ? stringMax : DefaultStringMax) + 2, // header (max, len)
        _ => sizeToken switch { 'X' or 'B' => 1, 'W' => 2, 'D' => 4, _ => 2 }
    };
}
