using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Maximus.Core.Enums;

namespace Maximus.Infrastructure.Opc.Bacnet;

public sealed record BacnetAddress(ushort ObjectType, uint Instance, uint PropertyId, uint? ArrayIndex, byte? WritePriority)
{
    public const uint PropPresentValue = 85;
    public const uint PropObjectName = 77;
    public const uint PropStatusFlags = 111;
    public const uint PropPriorityArray = 87;

    private static readonly Regex AddrRe = new(
        @"^([A-Za-z]+|\d+):(\d+)(?::([A-Za-z0-9_]+))?(?:\[(\d+)\])?(?:@(\d+))?$",
        RegexOptions.Compiled);

    public static BacnetAddress Parse(string nodeId)
    {
        if (string.IsNullOrWhiteSpace(nodeId))
            throw new FormatException("BACnet address cannot be empty.");

        var m = AddrRe.Match(nodeId.Trim());
        if (!m.Success)
            throw new FormatException($"Unrecognised BACnet address '{nodeId}'. Use e.g. AI:1, AV:10, BO:2, AV:1:87[8], AO:1:PresentValue@8.");

        ushort objType = ParseObjectType(m.Groups[1].Value);
        uint instance = uint.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
        uint propId = m.Groups[3].Success ? ParsePropertyId(m.Groups[3].Value) : PropPresentValue;
        uint? arrayIdx = m.Groups[4].Success ? uint.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture) : null;
        byte? priority = m.Groups[5].Success ? (byte)Math.Clamp(int.Parse(m.Groups[5].Value, CultureInfo.InvariantCulture), 1, 16) : null;

        return new BacnetAddress(objType, instance, propId, arrayIdx, priority);
    }

    public static ushort ParseObjectType(string s)
    {
        if (ushort.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var numeric))
            return numeric;

        return s.Trim().ToUpperInvariant() switch
        {
            "AI" or "ANALOGINPUT" => 0,
            "AO" or "ANALOGOUTPUT" => 1,
            "AV" or "ANALOGVALUE" => 2,
            "BI" or "BINARYINPUT" => 3,
            "BO" or "BINARYOUTPUT" => 4,
            "BV" or "BINARYVALUE" => 5,
            "DEV" or "DEVICE" => 8,
            "MI" or "MSI" or "MULTISTATEINPUT" => 13,
            "MO" or "MSO" or "MULTISTATEOUTPUT" => 14,
            "MV" or "MSV" or "MULTISTATEVALUE" => 19,
            "TREND" or "TL" or "TRENDLOG" => 20,
            "ACC" or "ACCUMULATOR" => 23,
            _ => throw new FormatException($"Unknown BACnet object type '{s}'.")
        };
    }

    public static uint ParsePropertyId(string s)
    {
        if (uint.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var num))
            return num;

        return s.Trim().ToUpperInvariant() switch
        {
            "PRESENTVALUE" or "PRESENT_VALUE" or "PV" => PropPresentValue,
            "OBJECTNAME" or "OBJECT_NAME" => PropObjectName,
            "STATUSFLAGS" or "STATUS_FLAGS" => PropStatusFlags,
            "PRIORITYARRAY" or "PRIORITY_ARRAY" => PropPriorityArray,
            "DESCRIPTION" => 28,
            "EVENTSTATE" or "EVENT_STATE" => 36,
            "OUTOFSERVICE" or "OUT_OF_SERVICE" => 81,
            "RELIABILITY" => 103,
            "RELINQUISHDEFAULT" or "RELINQUISH_DEFAULT" => 104,
            "UNITS" => 117,
            _ => throw new FormatException($"Unknown BACnet property '{s}'.")
        };
    }
}

public sealed record BacnetNetworkRoute(ushort? Dnet, byte[]? Dadr)
{
    public static BacnetNetworkRoute Parse(IReadOnlyDictionary<string, string> query)
    {
        ushort? dnet = query.TryGetValue("dnet", out var dn) && ushort.TryParse(dn, NumberStyles.Integer, CultureInfo.InvariantCulture, out var d)
            ? d : null;
        byte[]? dadr = null;
        if (query.TryGetValue("dadr", out var da) && !string.IsNullOrWhiteSpace(da))
        {
            var trimmed = da.Trim();
            if (byte.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out var mstpAddr))
            {
                dadr = new[] { mstpAddr };
            }
            else
            {
                var cleaned = trimmed.Replace(":", "").Replace("-", "");
                dadr = Convert.FromHexString(cleaned);
            }
        }
        return new BacnetNetworkRoute(dnet, dadr);
    }
}

/// <summary>
/// Enterprise ASHRAE 135 BACnet/IP codec supporting BVLC Foreign Device Registration,
/// DNET/DADR NPDU routing, ReadProperty (0x0C), ReadPropertyMultiple (0x0E),
/// WriteProperty (0x0F), Array Indexes, and WhoIs/IAm.
/// </summary>
public static class BacnetCodec
{
    public const byte BvlcType = 0x81;
    public const byte BvlcResult = 0x00;
    public const byte BvlcRegisterForeignDevice = 0x05;
    public const byte BvlcOriginalUnicast = 0x0A;
    public const byte BvlcOriginalBroadcast = 0x0B;

    public const byte PduConfirmedRequest = 0x00;
    public const byte PduUnconfirmedRequest = 0x10;
    public const byte PduSimpleAck = 0x20;
    public const byte PduComplexAck = 0x30;
    public const byte PduError = 0x50;
    public const byte PduReject = 0x60;
    public const byte PduAbort = 0x70;

    public const byte SvcWhoIs = 0x08;
    public const byte SvcReadProperty = 0x0C;
    public const byte SvcReadPropertyMultiple = 0x0E;
    public const byte SvcWriteProperty = 0x0F;

    public static byte[] BuildRegisterForeignDevicePacket(ushort ttlSeconds)
    {
        var buf = new byte[6];
        buf[0] = BvlcType;
        buf[1] = BvlcRegisterForeignDevice;
        BinaryPrimitives.WriteUInt16BigEndian(buf.AsSpan(2, 2), 6);
        BinaryPrimitives.WriteUInt16BigEndian(buf.AsSpan(4, 2), ttlSeconds);
        return buf;
    }

    public static byte[] BuildReadPropertyPacket(byte invokeId, BacnetAddress addr, BacnetNetworkRoute? route = null)
    {
        using var ms = new MemoryStream();
        WriteBvlcAndNpdu(ms, expectingReply: true, BvlcOriginalUnicast, route);

        ms.WriteByte(PduConfirmedRequest);
        ms.WriteByte(0x05);
        ms.WriteByte(invokeId);
        ms.WriteByte(SvcReadProperty);

        WriteContextObjectId(ms, 0, addr.ObjectType, addr.Instance);
        WriteContextUnsigned(ms, 1, addr.PropertyId);
        if (addr.ArrayIndex.HasValue)
            WriteContextUnsigned(ms, 2, addr.ArrayIndex.Value);

        return FinalizeBvlcLength(ms);
    }

    public static byte[] BuildReadPropertyMultiplePacket(byte invokeId, IReadOnlyList<BacnetAddress> addresses, BacnetNetworkRoute? route = null)
    {
        using var ms = new MemoryStream();
        WriteBvlcAndNpdu(ms, expectingReply: true, BvlcOriginalUnicast, route);

        ms.WriteByte(PduConfirmedRequest);
        ms.WriteByte(0x05);
        ms.WriteByte(invokeId);
        ms.WriteByte(SvcReadPropertyMultiple);

        foreach (var grp in addresses.GroupBy(a => (a.ObjectType, a.Instance)))
        {
            WriteContextObjectId(ms, 0, grp.Key.ObjectType, grp.Key.Instance);
            ms.WriteByte(0x1E); // Opening Tag 1: listOfPropertyReferences
            foreach (var addr in grp)
            {
                WriteContextUnsigned(ms, 0, addr.PropertyId);
                if (addr.ArrayIndex.HasValue)
                    WriteContextUnsigned(ms, 1, addr.ArrayIndex.Value);
            }
            ms.WriteByte(0x1F); // Closing Tag 1
        }

        return FinalizeBvlcLength(ms);
    }

    public static byte[] BuildWritePropertyPacket(byte invokeId, BacnetAddress addr, object? value, TagDataType dt, BacnetNetworkRoute? route = null)
    {
        using var ms = new MemoryStream();
        WriteBvlcAndNpdu(ms, expectingReply: true, BvlcOriginalUnicast, route);

        ms.WriteByte(PduConfirmedRequest);
        ms.WriteByte(0x05);
        ms.WriteByte(invokeId);
        ms.WriteByte(SvcWriteProperty);

        WriteContextObjectId(ms, 0, addr.ObjectType, addr.Instance);
        WriteContextUnsigned(ms, 1, addr.PropertyId);
        if (addr.ArrayIndex.HasValue)
            WriteContextUnsigned(ms, 2, addr.ArrayIndex.Value);

        ms.WriteByte(0x3E); // Opening Tag 3 (propertyValue)
        WriteApplicationValue(ms, value, addr, dt);
        ms.WriteByte(0x3F); // Closing Tag 3

        if (addr.WritePriority.HasValue)
            WriteContextUnsigned(ms, 4, addr.WritePriority.Value);

        return FinalizeBvlcLength(ms);
    }

    public static byte[] BuildWhoIsPacket() => new byte[]
    {
        BvlcType, BvlcOriginalBroadcast, 0x00, 0x08,
        0x01, 0x00,
        PduUnconfirmedRequest, SvcWhoIs
    };

    public static bool TryGetInvokeId(ReadOnlySpan<byte> udpPacket, out byte invokeId, out byte pduType)
    {
        invokeId = 0;
        pduType = 0;
        try
        {
            var apdu = ExtractApdu(udpPacket, out pduType);
            if (apdu.Length >= 2 && pduType is PduSimpleAck or PduComplexAck or PduError or PduReject or PduAbort)
            {
                invokeId = apdu[1];
                return true;
            }
            return false;
        }
        catch { return false; }
    }

    public static object? DecodeReadPropertyResponse(ReadOnlySpan<byte> udpPacket, byte expectedInvokeId, TagDataType expectedType)
    {
        var apdu = ExtractApdu(udpPacket, out byte pduType);
        ThrowIfApduError(pduType, apdu);
        if (pduType != PduComplexAck || apdu.Length < 4)
            throw new IOException($"Expected BACnet Complex-ACK (0x30), got 0x{pduType:X2}.");
        if (apdu[1] != expectedInvokeId)
            throw new IOException($"BACnet invokeId mismatch: expected {expectedInvokeId}, got {apdu[1]}.");

        int i = 3;
        while (i < apdu.Length && apdu[i] != 0x3E)
            i = SkipTag(apdu, i);

        if (i >= apdu.Length || apdu[i] != 0x3E)
            throw new IOException("BACnet ReadProperty response missing propertyValue opening tag (0x3E).");

        i++;
        if (i >= apdu.Length || apdu[i] == 0x3F)
            return null;

        return DecodeApplicationTag(apdu[i..], expectedType);
    }

    public sealed record RpmItemResult(ushort ObjectType, uint Instance, uint PropertyId, uint? ArrayIndex, bool IsError, object? Value);

    public static List<RpmItemResult> DecodeReadPropertyMultipleResponse(
        ReadOnlySpan<byte> udpPacket,
        byte expectedInvokeId,
        IReadOnlyDictionary<(ushort ObjectType, uint Instance, uint PropertyId, uint? ArrayIndex), TagDataType> expectedTypes)
    {
        var apdu = ExtractApdu(udpPacket, out byte pduType);
        ThrowIfApduError(pduType, apdu);
        if (pduType != PduComplexAck || apdu.Length < 4)
            throw new IOException($"Expected BACnet Complex-ACK (0x30), got 0x{pduType:X2}.");
        if (apdu[1] != expectedInvokeId)
            throw new IOException($"BACnet invokeId mismatch: expected {expectedInvokeId}, got {apdu[1]}.");

        var list = new List<RpmItemResult>();
        int pos = 3;
        while (pos < apdu.Length)
        {
            // Context Tag 0: ObjectIdentifier (0x0C + 4 bytes)
            if (!TryReadContextTag(apdu, ref pos, out byte tag0, out var objBytes) || tag0 != 0 || objBytes.Length != 4)
                break;

            uint packed = BinaryPrimitives.ReadUInt32BigEndian(objBytes);
            ushort objType = (ushort)((packed >> 22) & 0x3FF);
            uint instance = packed & 0x3FFFFF;

            if (pos >= apdu.Length || apdu[pos] != 0x1E) // Opening Tag 1
                throw new IOException("BACnet RPM response missing Opening Tag 1 (listOfResults).");
            pos++;

            while (pos < apdu.Length && apdu[pos] != 0x1F)
            {
                // Context Tag 2: propertyIdentifier
                if (!TryReadContextTag(apdu, ref pos, out byte tagProp, out var propBytes) || tagProp != 2)
                    throw new IOException("BACnet RPM result missing propertyIdentifier (tag 2).");
                uint propId = (uint)ReadUnsigned(propBytes);

                // Optional Context Tag 3: propertyArrayIndex
                uint? arrayIdx = null;
                if (pos < apdu.Length && (apdu[pos] & 0xF8) == 0x38 &&
                    TryReadContextTag(apdu, ref pos, out _, out var arrBytes))
                {
                    arrayIdx = (uint)ReadUnsigned(arrBytes);
                }

                if (pos < apdu.Length && apdu[pos] == 0x4E) // Opening Tag 4: propertyValue
                {
                    pos++;
                    if (!expectedTypes.TryGetValue((objType, instance, propId, arrayIdx), out var dt))
                        expectedTypes.TryGetValue((objType, instance, propId, null), out dt);
                    object? val = (pos < apdu.Length && apdu[pos] != 0x4F)
                        ? DecodeApplicationTag(apdu[pos..], dt)
                        : null;
                    // Advance past value tags to Closing Tag 4 (0x4F)
                    while (pos < apdu.Length && apdu[pos] != 0x4F)
                        pos = SkipTag(apdu, pos);
                    if (pos < apdu.Length && apdu[pos] == 0x4F) pos++;
                    list.Add(new RpmItemResult(objType, instance, propId, arrayIdx, false, val));
                }
                else if (pos < apdu.Length && apdu[pos] == 0x5E) // Opening Tag 5: propertyAccessError
                {
                    pos++;
                    while (pos < apdu.Length && apdu[pos] != 0x5F)
                        pos = SkipTag(apdu, pos);
                    if (pos < apdu.Length && apdu[pos] == 0x5F) pos++;
                    list.Add(new RpmItemResult(objType, instance, propId, arrayIdx, true, null));
                }
                else
                {
                    throw new IOException($"Unexpected tag 0x{apdu[pos]:X2} inside BACnet RPM result.");
                }
            }
            if (pos < apdu.Length && apdu[pos] == 0x1F) pos++;
        }
        return list;
    }

    public static void ValidateWritePropertyResponse(ReadOnlySpan<byte> udpPacket, byte expectedInvokeId)
    {
        var apdu = ExtractApdu(udpPacket, out byte pduType);
        ThrowIfApduError(pduType, apdu);
        if (pduType != PduSimpleAck || apdu.Length < 3)
            throw new IOException($"Expected BACnet Simple-ACK (0x20), got 0x{pduType:X2}.");
        if (apdu[1] != expectedInvokeId)
            throw new IOException($"BACnet Simple-ACK invokeId mismatch: expected {expectedInvokeId}, got {apdu[1]}.");
    }

    private static void ThrowIfApduError(byte pduType, ReadOnlySpan<byte> apdu)
    {
        if (pduType is PduReject or PduAbort)
        {
            byte reason = apdu.Length >= 3 ? apdu[2] : (byte)0;
            throw new BacnetServiceUnsupportedException($"BACnet device returned Reject/Abort (0x{pduType:X2}, reason={reason}).");
        }
        if (pduType == PduError)
            throw new BacnetException($"BACnet device returned APDU Error (0x{pduType:X2}).");
    }

    private static void WriteBvlcAndNpdu(Stream ms, bool expectingReply, byte bvlcFunc, BacnetNetworkRoute? route)
    {
        ms.WriteByte(BvlcType);
        ms.WriteByte(bvlcFunc);
        ms.WriteByte(0);
        ms.WriteByte(0); // Length placeholder

        ms.WriteByte(0x01); // NPDU version 1
        bool hasDnet = route is { Dnet: not null, Dadr.Length: > 0 };
        byte ctrl = (byte)((expectingReply ? 0x04 : 0x00) | (hasDnet ? 0x20 : 0x00));
        ms.WriteByte(ctrl);

        if (hasDnet)
        {
            Span<byte> dn = stackalloc byte[2];
            BinaryPrimitives.WriteUInt16BigEndian(dn, route!.Dnet!.Value);
            ms.Write(dn);
            ms.WriteByte((byte)route.Dadr!.Length);
            ms.Write(route.Dadr);
            ms.WriteByte(0xFF); // Hop count
        }
    }

    private static byte[] FinalizeBvlcLength(MemoryStream ms)
    {
        var buf = ms.ToArray();
        BinaryPrimitives.WriteUInt16BigEndian(buf.AsSpan(2, 2), (ushort)buf.Length);
        return buf;
    }

    private static ReadOnlySpan<byte> ExtractApdu(ReadOnlySpan<byte> pkt, out byte pduType)
    {
        if (pkt.Length < 7 || pkt[0] != BvlcType)
            throw new IOException("Not a valid BACnet/IP BVLC packet.");

        int offset = 4;
        byte npduCtrl = pkt[offset + 1];
        offset += 2;
        if ((npduCtrl & 0x20) != 0)
        {
            offset += 2;
            byte dlen = pkt[offset++];
            offset += dlen;
        }
        if ((npduCtrl & 0x08) != 0)
        {
            offset += 2;
            byte slen = pkt[offset++];
            offset += slen;
        }
        if ((npduCtrl & 0x20) != 0)
            offset += 1;

        if (offset >= pkt.Length)
            throw new IOException("BACnet packet contains no APDU.");

        var apdu = pkt[offset..];
        pduType = (byte)(apdu[0] & 0xF0);
        return apdu;
    }

    private static bool TryReadContextTag(ReadOnlySpan<byte> data, ref int pos, out byte tagNum, out ReadOnlySpan<byte> valueBytes)
    {
        tagNum = 0;
        valueBytes = default;
        if (pos >= data.Length) return false;
        byte hdr = data[pos];
        if ((hdr & 0x08) == 0) return false;
        tagNum = (byte)(hdr >> 4);
        int lvt = hdr & 0x07;
        if (lvt is 6 or 7) return false; // opening/closing tag
        pos++;
        int len = lvt;
        if (lvt == 5 && pos < data.Length)
        {
            len = data[pos++];
            if (len == 254 && pos + 2 <= data.Length)
            {
                len = BinaryPrimitives.ReadUInt16BigEndian(data.Slice(pos, 2));
                pos += 2;
            }
        }
        if (pos + len > data.Length) return false;
        valueBytes = data.Slice(pos, len);
        pos += len;
        return true;
    }

    private static int SkipTag(ReadOnlySpan<byte> data, int pos)
    {
        if (pos >= data.Length) return data.Length;
        byte tagByte = data[pos++];
        int len = tagByte & 0x07;
        if (len is 6 or 7) return pos;
        if (len == 5 && pos < data.Length)
            len = data[pos++];
        return Math.Min(data.Length, pos + len);
    }

    private static object? DecodeApplicationTag(ReadOnlySpan<byte> slice, TagDataType expectedType)
    {
        byte header = slice[0];
        bool isContext = (header & 0x08) != 0;
        byte tagNum = (byte)(header >> 4);
        int lvt = header & 0x07;
        int pos = 1;

        if (!isContext && tagNum == 1)
        {
            bool bVal = lvt != 0;
            return expectedType switch
            {
                TagDataType.Int => bVal ? 1 : 0,
                TagDataType.Long => bVal ? 1L : 0L,
                TagDataType.Float => bVal ? 1f : 0f,
                TagDataType.String => bVal ? "1" : "0",
                _ => bVal
            };
        }

        int len = lvt;
        if (lvt == 5 && pos < slice.Length)
        {
            len = slice[pos++];
            if (len == 254 && pos + 2 <= slice.Length) { len = BinaryPrimitives.ReadUInt16BigEndian(slice.Slice(pos, 2)); pos += 2; }
        }
        if (pos + len > slice.Length)
            throw new IOException("BACnet application value truncated.");

        var valBytes = slice.Slice(pos, len);
        return tagNum switch
        {
            0 => null,
            2 => CoerceUnsigned(ReadUnsigned(valBytes), expectedType),
            3 => CoerceSigned(ReadSigned(valBytes), expectedType),
            4 => len >= 4 ? BinaryPrimitives.ReadSingleBigEndian(valBytes) : 0f,
            5 => len >= 8 ? BinaryPrimitives.ReadDoubleBigEndian(valBytes) : 0d,
            7 => len >= 1 ? Encoding.UTF8.GetString(valBytes[1..]) : "",
            9 => CoerceUnsigned(ReadUnsigned(valBytes), expectedType),
            _ => valBytes.ToArray()
        };
    }

    private static object CoerceUnsigned(ulong v, TagDataType dt) => dt switch
    {
        TagDataType.Bool => v != 0,
        TagDataType.Long => (long)v,
        TagDataType.Float => (float)v,
        TagDataType.Double => (double)v,
        TagDataType.String => v.ToString(CultureInfo.InvariantCulture),
        _ => (int)v
    };

    private static object CoerceSigned(long v, TagDataType dt) => dt switch
    {
        TagDataType.Bool => v != 0,
        TagDataType.Long => v,
        TagDataType.Float => (float)v,
        TagDataType.Double => (double)v,
        TagDataType.String => v.ToString(CultureInfo.InvariantCulture),
        _ => (int)v
    };

    private static ulong ReadUnsigned(ReadOnlySpan<byte> b)
    {
        ulong v = 0;
        foreach (byte x in b) v = (v << 8) | x;
        return v;
    }

    private static long ReadSigned(ReadOnlySpan<byte> b)
    {
        if (b.Length == 0) return 0;
        long v = (b[0] & 0x80) != 0 ? -1 : 0;
        foreach (byte x in b) v = (v << 8) | x;
        return v;
    }

    private static void WriteContextObjectId(Stream s, byte tagNum, ushort objType, uint instance)
    {
        s.WriteByte((byte)((tagNum << 4) | 0x08 | 0x04));
        uint packed = ((uint)(objType & 0x3FF) << 22) | (instance & 0x3FFFFF);
        Span<byte> b = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(b, packed);
        s.Write(b);
    }

    private static void WriteContextUnsigned(Stream s, byte tagNum, uint value)
    {
        var bytes = EncodeMinimalUnsigned(value);
        s.WriteByte((byte)((tagNum << 4) | 0x08 | bytes.Length));
        s.Write(bytes);
    }

    private static void WriteApplicationValue(Stream s, object? value, BacnetAddress addr, TagDataType dt)
    {
        if (value is null || (value is string str && str.Equals("null", StringComparison.OrdinalIgnoreCase)))
        {
            s.WriteByte(0x00);
            return;
        }

        if (addr.ObjectType is 3 or 4 or 5)
        {
            bool active = value is bool b ? b : Convert.ToDouble(value, CultureInfo.InvariantCulture) != 0;
            s.WriteByte(0x91);
            s.WriteByte(active ? (byte)1 : (byte)0);
            return;
        }

        switch (dt)
        {
            case TagDataType.Bool:
                s.WriteByte((byte)(0x10 | (Convert.ToBoolean(value) ? 1 : 0)));
                break;
            case TagDataType.Int:
            case TagDataType.Long:
            {
                var uBytes = EncodeMinimalUnsigned((uint)Math.Max(0, Convert.ToInt64(value)));
                s.WriteByte((byte)(0x20 | uBytes.Length));
                s.Write(uBytes);
                break;
            }
            case TagDataType.Float:
            {
                s.WriteByte(0x44);
                Span<byte> f = stackalloc byte[4];
                BinaryPrimitives.WriteSingleBigEndian(f, Convert.ToSingle(value, CultureInfo.InvariantCulture));
                s.Write(f);
                break;
            }
            case TagDataType.Double:
            {
                s.WriteByte(0x55);
                s.WriteByte(8);
                Span<byte> d = stackalloc byte[8];
                BinaryPrimitives.WriteDoubleBigEndian(d, Convert.ToDouble(value, CultureInfo.InvariantCulture));
                s.Write(d);
                break;
            }
            case TagDataType.String:
            {
                var txt = Encoding.UTF8.GetBytes(value.ToString() ?? string.Empty);
                int len = 1 + txt.Length;
                if (len < 5)
                    s.WriteByte((byte)(0x70 | len));
                else
                {
                    s.WriteByte(0x75);
                    s.WriteByte((byte)Math.Min(253, len));
                }
                s.WriteByte(0x00);
                s.Write(txt);
                break;
            }
            default:
            {
                s.WriteByte(0x44);
                Span<byte> f = stackalloc byte[4];
                BinaryPrimitives.WriteSingleBigEndian(f, Convert.ToSingle(value, CultureInfo.InvariantCulture));
                s.Write(f);
                break;
            }
        }
    }

    private static byte[] EncodeMinimalUnsigned(uint v)
    {
        if (v <= 0xFF) return new[] { (byte)v };
        if (v <= 0xFFFF) return new[] { (byte)(v >> 8), (byte)v };
        if (v <= 0xFFFFFF) return new[] { (byte)(v >> 16), (byte)(v >> 8), (byte)v };
        return new[] { (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v };
    }
}

public sealed class BacnetException : IOException
{
    public BacnetException(string message) : base(message) { }
}

public sealed class BacnetServiceUnsupportedException : IOException
{
    public BacnetServiceUnsupportedException(string message) : base(message) { }
}
