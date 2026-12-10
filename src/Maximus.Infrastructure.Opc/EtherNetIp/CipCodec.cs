using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Maximus.Core.Enums;

namespace Maximus.Infrastructure.Opc.EtherNetIp;

/// <summary>
/// Enterprise CIP / EtherNet/IP codec supporting ControlLogix, CompactLogix, and Micro800/CIP:
/// - RegisterSession / SendRRData / UnconnectedSend + multi-hop bridge routing
/// - MultipleServicePacket (0x0A) batch reads &amp; per-item fault isolation
/// - ReadTag / WriteTag / ReadModifyWrite (0x4E) for bit-of-integer tags (e.g. StatusWord.3)
/// - Explicit GetAttributeSingle (0x0E) / SetAttributeSingle (0x10)
/// </summary>
public static class CipCodec
{
    public const ushort CmdNop = 0x0000;
    public const ushort CmdListIdentity = 0x0063;
    public const ushort CmdRegisterSession = 0x0065;
    public const ushort CmdUnregisterSession = 0x0066;
    public const ushort CmdSendRrData = 0x006F;

    public const byte SvcMultipleServicePacket = 0x0A;
    public const byte SvcGetAttributeSingle = 0x0E;
    public const byte SvcSetAttributeSingle = 0x10;
    public const byte SvcReadTag = 0x4C;
    public const byte SvcWriteTag = 0x4D;
    public const byte SvcReadModifyWriteTag = 0x4E;
    public const byte SvcUnconnectedSend = 0x52;

    public const ushort TypeBool = 0x00C1;
    public const ushort TypeSint = 0x00C2;
    public const ushort TypeInt = 0x00C3;
    public const ushort TypeDint = 0x00C4;
    public const ushort TypeLint = 0x00C5;
    public const ushort TypeUsint = 0x00C6;
    public const ushort TypeUint = 0x00C7;
    public const ushort TypeUdint = 0x00C8;
    public const ushort TypeReal = 0x00CA;
    public const ushort TypeLreal = 0x00CB;
    public const ushort TypeString = 0x00DA;
    public const ushort TypeDword = 0x00D3;
    public const ushort TypeStruct = 0x02A0;
    public const ushort LogixStringStructHandle = 0x0FCE;

    private static readonly Regex CipExplicitRe = new(
        @"^CIP:(?:0x)?([0-9A-Fa-f]+)[/:](?:0x)?([0-9A-Fa-f]+)[/:](?:0x)?([0-9A-Fa-f]+)$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex SafeSymbolRe = new(
        @"^[A-Za-z0-9_:\.\[\],]{1,255}$",
        RegexOptions.Compiled);

    private static readonly Regex BitSuffixRe = new(
        @"^(.+?)\.(\d+)$",
        RegexOptions.Compiled);

    public sealed record EipTagTarget(
        bool IsExplicitCip,
        ushort ClassId,
        ushort InstanceId,
        ushort AttributeId,
        byte[] EncodedPath,
        int? BitIndex = null);

    public static byte[] BuildRoutePath(string pathSpec)
    {
        using var ms = new MemoryStream();
        var tokens = pathSpec.Split(',', StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i + 1 < tokens.Length; i += 2)
        {
            byte port = byte.Parse(tokens[i].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture);
            string link = tokens[i + 1].Trim();
            if (byte.TryParse(link, NumberStyles.Integer, CultureInfo.InvariantCulture, out byte linkByte))
            {
                ms.WriteByte(port);
                ms.WriteByte(linkByte);
            }
            else
            {
                var linkBytes = Encoding.ASCII.GetBytes(link);
                ms.WriteByte((byte)(port | 0x10)); // Extended link address flag
                ms.WriteByte((byte)linkBytes.Length);
                ms.Write(linkBytes);
                if ((linkBytes.Length & 1) != 0)
                    ms.WriteByte(0x00);
            }
        }
        return ms.ToArray();
    }

    public static byte[] BuildEncapPacket(ushort command, uint sessionHandle, ReadOnlySpan<byte> data, ulong senderContext = 0x4343535F45495031)
    {
        var buf = new byte[24 + data.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(0, 2), command);
        BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(2, 2), (ushort)data.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(4, 4), sessionHandle);
        BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(8, 4), 0);
        BinaryPrimitives.WriteUInt64LittleEndian(buf.AsSpan(12, 8), senderContext);
        BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(20, 4), 0);
        data.CopyTo(buf.AsSpan(24));
        return buf;
    }

    public static byte[] BuildRegisterSessionPacket()
    {
        Span<byte> body = stackalloc byte[4];
        BinaryPrimitives.WriteUInt16LittleEndian(body[0..2], 1);
        BinaryPrimitives.WriteUInt16LittleEndian(body[2..4], 0);
        return BuildEncapPacket(CmdRegisterSession, 0, body);
    }

    public static byte[] BuildSendRrDataPacket(uint sessionHandle, ReadOnlySpan<byte> cipRequest, byte[]? routePath)
    {
        byte[] message = (routePath is { Length: > 0 })
            ? WrapUnconnectedSend(cipRequest, routePath)
            : cipRequest.ToArray();

        var rr = new byte[16 + message.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(rr.AsSpan(0, 4), 0);
        BinaryPrimitives.WriteUInt16LittleEndian(rr.AsSpan(4, 2), 5);
        BinaryPrimitives.WriteUInt16LittleEndian(rr.AsSpan(6, 2), 2);
        BinaryPrimitives.WriteUInt16LittleEndian(rr.AsSpan(8, 2), 0x0000);
        BinaryPrimitives.WriteUInt16LittleEndian(rr.AsSpan(10, 2), 0);
        BinaryPrimitives.WriteUInt16LittleEndian(rr.AsSpan(12, 2), 0x00B2);
        BinaryPrimitives.WriteUInt16LittleEndian(rr.AsSpan(14, 2), (ushort)message.Length);
        message.CopyTo(rr.AsSpan(16));

        return BuildEncapPacket(CmdSendRrData, sessionHandle, rr);
    }

    public static byte[] ExtractSendRrDataCipPayload(ReadOnlySpan<byte> encapData)
    {
        if (encapData.Length < 8)
            throw new IOException("SendRRData response truncated.");
        ushort itemCount = BinaryPrimitives.ReadUInt16LittleEndian(encapData.Slice(6, 2));
        int offset = 8;
        for (int i = 0; i < itemCount; i++)
        {
            if (offset + 4 > encapData.Length) break;
            ushort itemType = BinaryPrimitives.ReadUInt16LittleEndian(encapData.Slice(offset, 2));
            ushort itemLen = BinaryPrimitives.ReadUInt16LittleEndian(encapData.Slice(offset + 2, 2));
            offset += 4;
            if (offset + itemLen > encapData.Length)
                throw new IOException("SendRRData CPF item length exceeds buffer.");
            if (itemType == 0x00B2)
                return encapData.Slice(offset, itemLen).ToArray();
            offset += itemLen;
        }
        throw new IOException("SendRRData response missing Unconnected Data Item (0x00B2).");
    }

    private static byte[] WrapUnconnectedSend(ReadOnlySpan<byte> embeddedRequest, byte[] routePath)
    {
        bool padOdd = (embeddedRequest.Length & 1) != 0;
        int paddedRouteLen = routePath.Length + ((routePath.Length & 1) != 0 ? 1 : 0);
        byte routeWords = (byte)(paddedRouteLen / 2);

        int total = 10 + embeddedRequest.Length + (padOdd ? 1 : 0) + 2 + paddedRouteLen;
        var buf = new byte[total];
        buf[0] = SvcUnconnectedSend;
        buf[1] = 2;
        buf[2] = 0x20; buf[3] = 0x06;
        buf[4] = 0x24; buf[5] = 0x01;
        buf[6] = 0x07;
        buf[7] = 0x28;
        BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(8, 2), (ushort)embeddedRequest.Length);
        embeddedRequest.CopyTo(buf.AsSpan(10));
        int idx = 10 + embeddedRequest.Length + (padOdd ? 1 : 0);
        buf[idx++] = routeWords;
        buf[idx++] = 0x00;
        routePath.CopyTo(buf.AsSpan(idx));
        return buf;
    }

    /// <summary>
    /// Wraps multiple CIP requests into Message Router MultipleServicePacket (0x0A).
    /// </summary>
    public static byte[] BuildMultipleServicePacket(IReadOnlyList<byte[]> requests)
    {
        // Header: Svc(0x0A), PathWords(2), Path(20 02 24 01), ServiceCount(2), Offsets[Count * 2]
        int headerSize = 6;
        int offsetTableSize = 2 + requests.Count * 2;
        int payloadStart = offsetTableSize;
        int totalBody = requests.Sum(r => r.Length);
        var buf = new byte[headerSize + offsetTableSize + totalBody];

        buf[0] = SvcMultipleServicePacket;
        buf[1] = 2;
        buf[2] = 0x20; buf[3] = 0x02; // Class 0x02 Message Router
        buf[4] = 0x24; buf[5] = 0x01; // Instance 1

        BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(6, 2), (ushort)requests.Count);
        int relOffset = payloadStart;
        for (int i = 0; i < requests.Count; i++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(8 + i * 2, 2), (ushort)relOffset);
            requests[i].CopyTo(buf.AsSpan(headerSize + relOffset));
            relOffset += requests[i].Length;
        }
        return buf;
    }

    public static List<byte[]> SplitMultipleServiceResponse(ReadOnlySpan<byte> cipResponse)
    {
        if (cipResponse.Length < 4)
            throw new IOException("MultipleServicePacket response truncated.");
        byte status = cipResponse[2];
        byte extWords = cipResponse[3];
        int dataOffset = 4 + extWords * 2;
        if (status != 0x00 && status != 0x1E) // 0x1E = Embedded service error (per-item errors are inside)
            throw new CipException(status, DescribeCipStatus(status));

        var body = cipResponse[dataOffset..];
        if (body.Length < 2)
            throw new IOException("MultipleServicePacket reply missing count.");
        ushort count = BinaryPrimitives.ReadUInt16LittleEndian(body.Slice(0, 2));
        if (body.Length < 2 + count * 2)
            throw new IOException("MultipleServicePacket offset table truncated.");

        var offsets = new ushort[count];
        for (int i = 0; i < count; i++)
            offsets[i] = BinaryPrimitives.ReadUInt16LittleEndian(body.Slice(2 + i * 2, 2));

        var items = new List<byte[]>(count);
        for (int i = 0; i < count; i++)
        {
            int start = offsets[i];
            int end = (i + 1 < count) ? offsets[i + 1] : body.Length;
            if (start < 0 || end < start || end > body.Length)
                throw new IOException("MultipleServicePacket reply offset out of range.");
            items.Add(body.Slice(start, end - start).ToArray());
        }
        return items;
    }

    public static EipTagTarget ParseTarget(string nodeId, TagDataType dt = TagDataType.Int)
    {
        if (string.IsNullOrWhiteSpace(nodeId))
            throw new FormatException("EtherNet/IP NodeId cannot be empty.");

        var trimmed = nodeId.Trim();
        var m = CipExplicitRe.Match(trimmed);
        if (m.Success)
        {
            ushort cls = ushort.Parse(m.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            ushort inst = ushort.Parse(m.Groups[2].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            ushort attr = ushort.Parse(m.Groups[3].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return new EipTagTarget(true, cls, inst, attr, EncodeLogicalPath(cls, inst, attr));
        }

        // Support bit-of-word notation e.g. "StatusWord.3" or "Motors[0].15"
        int? bitIndex = null;
        var bm = BitSuffixRe.Match(trimmed);
        if (bm.Success && int.TryParse(bm.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int bit) && bit is >= 0 and <= 63)
        {
            bitIndex = bit;
            trimmed = bm.Groups[1].Value;
        }

        return new EipTagTarget(false, 0, 0, 0, EncodeSymbolicPath(trimmed), bitIndex);
    }

    public static void ValidateSymbolName(string symbol)
    {
        if (!SafeSymbolRe.IsMatch(symbol))
            throw new FormatException($"Invalid EtherNet/IP symbol name '{symbol}'.");
    }

    public static byte[] EncodeLogicalPath(ushort classId, ushort instanceId, ushort attributeId)
    {
        using var ms = new MemoryStream();
        WriteLogicalSegment(ms, 0x20, classId);
        WriteLogicalSegment(ms, 0x24, instanceId);
        WriteLogicalSegment(ms, 0x30, attributeId);
        return ms.ToArray();
    }

    private static void WriteLogicalSegment(MemoryStream ms, byte baseType, ushort id)
    {
        if (id <= 0xFF)
        {
            ms.WriteByte(baseType);
            ms.WriteByte((byte)id);
        }
        else
        {
            ms.WriteByte((byte)(baseType | 0x01));
            ms.WriteByte(0x00);
            ms.WriteByte((byte)(id & 0xFF));
            ms.WriteByte((byte)((id >> 8) & 0xFF));
        }
    }

    public static byte[] EncodeSymbolicPath(string tagName)
    {
        if (!SafeSymbolRe.IsMatch(tagName))
            throw new FormatException($"Invalid EtherNet/IP symbolic tag '{tagName}'.");
        using var ms = new MemoryStream();
        foreach (var rawPart in tagName.Split('.', StringSplitOptions.RemoveEmptyEntries))
        {
            var part = rawPart.Trim();
            int brIdx = part.IndexOf('[');
            string sym = brIdx >= 0 ? part[..brIdx] : part;
            if (!string.IsNullOrEmpty(sym))
            {
                var nameBytes = Encoding.ASCII.GetBytes(sym);
                ms.WriteByte(0x91);
                ms.WriteByte((byte)nameBytes.Length);
                ms.Write(nameBytes);
                if ((nameBytes.Length & 1) != 0)
                    ms.WriteByte(0x00);
            }

            while (brIdx >= 0)
            {
                int endIdx = part.IndexOf(']', brIdx + 1);
                if (endIdx < 0)
                    throw new FormatException($"Malformed array subscript in tag '{tagName}'.");
                var inner = part[(brIdx + 1)..endIdx];
                foreach (var idxToken in inner.Split(',', StringSplitOptions.RemoveEmptyEntries))
                {
                    if (!uint.TryParse(idxToken.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out uint idx))
                        throw new FormatException($"Invalid array index '{idxToken}' in tag '{tagName}'.");
                    if (idx <= 0xFF)
                    {
                        ms.WriteByte(0x28);
                        ms.WriteByte((byte)idx);
                    }
                    else if (idx <= 0xFFFF)
                    {
                        ms.WriteByte(0x29);
                        ms.WriteByte(0x00);
                        ms.WriteByte((byte)(idx & 0xFF));
                        ms.WriteByte((byte)((idx >> 8) & 0xFF));
                    }
                    else
                    {
                        ms.WriteByte(0x2A);
                        ms.WriteByte(0x00);
                        ms.WriteByte((byte)(idx & 0xFF));
                        ms.WriteByte((byte)((idx >> 8) & 0xFF));
                        ms.WriteByte((byte)((idx >> 16) & 0xFF));
                        ms.WriteByte((byte)((idx >> 24) & 0xFF));
                    }
                }
                brIdx = part.IndexOf('[', endIdx + 1);
            }
        }
        return ms.ToArray();
    }

    public static byte[] BuildReadRequest(EipTagTarget target)
    {
        byte pathWords = (byte)(target.EncodedPath.Length / 2);
        if (target.IsExplicitCip)
        {
            var req = new byte[2 + target.EncodedPath.Length];
            req[0] = SvcGetAttributeSingle;
            req[1] = pathWords;
            target.EncodedPath.CopyTo(req.AsSpan(2));
            return req;
        }

        var readReq = new byte[2 + target.EncodedPath.Length + 2];
        readReq[0] = SvcReadTag;
        readReq[1] = pathWords;
        target.EncodedPath.CopyTo(readReq.AsSpan(2));
        BinaryPrimitives.WriteUInt16LittleEndian(readReq.AsSpan(2 + target.EncodedPath.Length, 2), 1);
        return readReq;
    }

    public static byte[] BuildWriteRequest(EipTagTarget target, object? value, TagDataType dt)
    {
        byte pathWords = (byte)(target.EncodedPath.Length / 2);

        if (target.BitIndex.HasValue && !target.IsExplicitCip)
        {
            // CIP Read-Modify-Write (0x4E): Service(1)+PathWords(1)+Path+MaskSize(2)+ORMask(4)+ANDMask(4)
            bool setBit = value is bool bb ? bb : Convert.ToDouble(value ?? 0) != 0;
            uint bitMask = 1u << (target.BitIndex.Value % 32);
            uint orMask = setBit ? bitMask : 0u;
            uint andMask = setBit ? 0xFFFF_FFFFu : ~bitMask;

            int headLen = 2 + target.EncodedPath.Length;
            var rmw = new byte[headLen + 2 + 8];
            rmw[0] = SvcReadModifyWriteTag;
            rmw[1] = pathWords;
            target.EncodedPath.CopyTo(rmw.AsSpan(2));
            BinaryPrimitives.WriteUInt16LittleEndian(rmw.AsSpan(headLen, 2), 4); // 4-byte DINT masks
            BinaryPrimitives.WriteUInt32LittleEndian(rmw.AsSpan(headLen + 2, 4), orMask);
            BinaryPrimitives.WriteUInt32LittleEndian(rmw.AsSpan(headLen + 6, 4), andMask);
            return rmw;
        }

        var (cipType, payload) = EncodeValue(value, dt);

        if (target.IsExplicitCip)
        {
            var req = new byte[2 + target.EncodedPath.Length + payload.Length];
            req[0] = SvcSetAttributeSingle;
            req[1] = pathWords;
            target.EncodedPath.CopyTo(req.AsSpan(2));
            payload.CopyTo(req.AsSpan(2 + target.EncodedPath.Length));
            return req;
        }

        int hLen = 2 + target.EncodedPath.Length;
        var buf = new byte[hLen + 4 + payload.Length];
        buf[0] = SvcWriteTag;
        buf[1] = pathWords;
        target.EncodedPath.CopyTo(buf.AsSpan(2));
        BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(hLen, 2), cipType);
        BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(hLen + 2, 2), 1);
        payload.CopyTo(buf.AsSpan(hLen + 4));
        return buf;
    }

    public static object? DecodeReadResponse(ReadOnlySpan<byte> cipResponse, EipTagTarget target, TagDataType expectedType)
    {
        if (cipResponse.Length < 4)
            throw new IOException($"CIP response too short ({cipResponse.Length} bytes).");

        byte status = cipResponse[2];
        byte extWords = cipResponse[3];
        if (status != 0x00)
            throw new CipException(status, DescribeCipStatus(status));

        int dataOffset = 4 + extWords * 2;
        if (dataOffset > cipResponse.Length)
            throw new IOException("CIP extended status exceeds packet length.");

        var data = cipResponse[dataOffset..];
        if (target.IsExplicitCip)
            return DecodeRawBytes(data, expectedType);

        if (data.Length < 2)
            throw new IOException("CIP ReadTag response missing data type.");

        ushort cipType = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(0, 2));
        var valBytes = data[2..];

        if (cipType == TypeStruct && valBytes.Length >= 6)
        {
            ushort structHandle = BinaryPrimitives.ReadUInt16LittleEndian(valBytes.Slice(0, 2));
            if (structHandle == LogixStringStructHandle)
            {
                int strLen = Math.Clamp(BinaryPrimitives.ReadInt32LittleEndian(valBytes.Slice(2, 4)), 0, Math.Max(0, valBytes.Length - 6));
                return Encoding.ASCII.GetString(valBytes.Slice(6, strLen));
            }
            valBytes = valBytes[2..];
        }

        var decoded = DecodeCipTypedValue(cipType, valBytes, expectedType);
        if (target.BitIndex.HasValue && decoded is not null)
        {
            long word = Convert.ToInt64(decoded);
            return ((word >> target.BitIndex.Value) & 1L) != 0;
        }
        return decoded;
    }

    public static void ValidateWriteResponse(ReadOnlySpan<byte> cipResponse)
    {
        if (cipResponse.Length < 4)
            throw new IOException("CIP write response truncated.");
        if (cipResponse[2] != 0x00)
            throw new CipException(cipResponse[2], DescribeCipStatus(cipResponse[2]));
    }

    public static string DescribeCipStatus(byte status) => status switch
    {
        0x00 => "Success",
        0x01 => "Connection Failure",
        0x02 => "Resource Unavailable",
        0x03 => "Invalid Parameter Value",
        0x04 => "Path Segment Error (tag not found)",
        0x05 => "Path Destination Unknown",
        0x06 => "Partial Transfer",
        0x08 => "Service Not Supported",
        0x09 => "Invalid Attribute Value",
        0x0E => "Attribute Not Settable",
        0x0F => "Privilege Violation",
        0x10 => "Device State Conflict",
        0x11 => "Reply Data Too Large",
        0x13 => "Not Enough Data",
        0x14 => "Attribute Not Supported",
        0x15 => "Too Much Data",
        0x16 => "Object Does Not Exist",
        0x1E => "Embedded Service Error",
        0x26 => "Path Size Invalid",
        _ => "CIP Error"
    };

    private static object? DecodeCipTypedValue(ushort cipType, ReadOnlySpan<byte> b, TagDataType fallback) => cipType switch
    {
        TypeBool => b.Length > 0 && b[0] != 0,
        TypeSint => b.Length >= 1 ? (int)(sbyte)b[0] : 0,
        TypeUsint => b.Length >= 1 ? (int)b[0] : 0,
        TypeInt => b.Length >= 2 ? (int)BinaryPrimitives.ReadInt16LittleEndian(b) : 0,
        TypeUint => b.Length >= 2 ? (int)BinaryPrimitives.ReadUInt16LittleEndian(b) : 0,
        TypeDint => b.Length >= 4 ? BinaryPrimitives.ReadInt32LittleEndian(b) : 0,
        TypeUdint or TypeDword => b.Length >= 4 ? (long)BinaryPrimitives.ReadUInt32LittleEndian(b) : 0L,
        TypeLint => b.Length >= 8 ? BinaryPrimitives.ReadInt64LittleEndian(b) : 0L,
        TypeReal => b.Length >= 4 ? BinaryPrimitives.ReadSingleLittleEndian(b) : 0f,
        TypeLreal => b.Length >= 8 ? BinaryPrimitives.ReadDoubleLittleEndian(b) : 0d,
        TypeString => Encoding.ASCII.GetString(b).TrimEnd('\0', ' '),
        _ => DecodeRawBytes(b, fallback)
    };

    private static object? DecodeRawBytes(ReadOnlySpan<byte> b, TagDataType dt) => dt switch
    {
        TagDataType.Bool => b.Length > 0 && b[0] != 0,
        TagDataType.Int => b.Length >= 4 ? BinaryPrimitives.ReadInt32LittleEndian(b) : (b.Length >= 2 ? BinaryPrimitives.ReadInt16LittleEndian(b) : (b.Length >= 1 ? b[0] : 0)),
        TagDataType.Long => b.Length >= 8 ? BinaryPrimitives.ReadInt64LittleEndian(b) : (b.Length >= 4 ? BinaryPrimitives.ReadInt32LittleEndian(b) : 0L),
        TagDataType.Float => b.Length >= 4 ? BinaryPrimitives.ReadSingleLittleEndian(b) : 0f,
        TagDataType.Double => b.Length >= 8 ? BinaryPrimitives.ReadDoubleLittleEndian(b) : 0d,
        TagDataType.String => Encoding.ASCII.GetString(b).TrimEnd('\0', ' '),
        _ => b.ToArray()
    };

    private static (ushort CipType, byte[] Payload) EncodeValue(object? value, TagDataType dt)
    {
        switch (dt)
        {
            case TagDataType.Bool:
                return (TypeBool, new[] { Convert.ToBoolean(value ?? false) ? (byte)1 : (byte)0 });
            case TagDataType.Int:
            {
                var buf = new byte[4];
                BinaryPrimitives.WriteInt32LittleEndian(buf, Convert.ToInt32(value ?? 0));
                return (TypeDint, buf);
            }
            case TagDataType.Long:
            {
                var buf = new byte[8];
                BinaryPrimitives.WriteInt64LittleEndian(buf, Convert.ToInt64(value ?? 0L));
                return (TypeLint, buf);
            }
            case TagDataType.Float:
            {
                var buf = new byte[4];
                BinaryPrimitives.WriteSingleLittleEndian(buf, Convert.ToSingle(value ?? 0f));
                return (TypeReal, buf);
            }
            case TagDataType.Double:
            {
                var buf = new byte[8];
                BinaryPrimitives.WriteDoubleLittleEndian(buf, Convert.ToDouble(value ?? 0d));
                return (TypeLreal, buf);
            }
            case TagDataType.String:
            {
                var ascii = Encoding.ASCII.GetBytes(value?.ToString() ?? string.Empty);
                int len = Math.Min(ascii.Length, 82);
                var buf = new byte[4 + 82];
                BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(0, 4), len);
                Array.Copy(ascii, 0, buf, 4, len);
                return (TypeString, buf);
            }
            default:
                var def = new byte[4];
                BinaryPrimitives.WriteInt32LittleEndian(def, Convert.ToInt32(value ?? 0));
                return (TypeDint, def);
        }
    }
}

public sealed class CipException : IOException
{
    public byte GeneralStatus { get; }
    public CipException(byte status, string description)
        : base($"CIP error status 0x{status:X2} ({description}).")
    {
        GeneralStatus = status;
    }
}
