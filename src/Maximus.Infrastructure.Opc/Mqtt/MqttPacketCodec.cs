using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Maximus.Core.Enums;
using Maximus.Infrastructure.Opc.Providers;

namespace Maximus.Infrastructure.Opc.Mqtt;

public sealed record MqttAddress(string Topic, string? JsonPath, byte Qos, bool Retain, bool JsonWrite)
{
    public static MqttAddress Parse(string nodeId)
    {
        if (string.IsNullOrWhiteSpace(nodeId))
            throw new FormatException("MQTT NodeId (topic) cannot be empty.");

        var raw = nodeId.Trim();
        byte qos = 0;
        bool retain = false;
        bool jsonWrite = false;

        var qi = raw.IndexOf('?');
        if (qi >= 0)
        {
            var q = raw[(qi + 1)..];
            raw = raw[..qi];
            foreach (var part in q.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = part.Split('=', 2);
                if (kv.Length != 2) continue;
                if (kv[0].Equals("qos", StringComparison.OrdinalIgnoreCase) && byte.TryParse(kv[1], out var b))
                    qos = (byte)Math.Clamp((int)b, 0, 1);
                else if (kv[0].Equals("retain", StringComparison.OrdinalIgnoreCase) && bool.TryParse(kv[1], out var r))
                    retain = r;
                else if (kv[0].Equals("jsonWrite", StringComparison.OrdinalIgnoreCase) && bool.TryParse(kv[1], out var jw))
                    jsonWrite = jw;
            }
        }

        string topic = raw;
        string? jsonPath = null;
        int jsonHash = raw.IndexOf("#$.", StringComparison.Ordinal);
        if (jsonHash >= 0)
        {
            topic = raw[..jsonHash];
            jsonPath = raw[(jsonHash + 3)..];
        }
        else
        {
            int hashIdx = raw.IndexOf('#');
            if (hashIdx > 0 && hashIdx < raw.Length - 1)
            {
                topic = raw[..hashIdx];
                jsonPath = raw[(hashIdx + 1)..].TrimStart('$', '.');
            }
        }

        if (string.IsNullOrWhiteSpace(topic))
            throw new FormatException($"Invalid MQTT topic in '{nodeId}'.");

        return new MqttAddress(topic.Trim(), jsonPath, qos, retain, jsonWrite);
    }

    public static bool TopicMatches(string filter, string topic)
    {
        if (filter == topic || filter == "#") return true;
        var fParts = filter.Split('/');
        var tParts = topic.Split('/');

        for (int i = 0; i < fParts.Length; i++)
        {
            if (fParts[i] == "#") return true;
            if (i >= tParts.Length) return false;
            if (fParts[i] == "+") continue;
            if (!string.Equals(fParts[i], tParts[i], StringComparison.Ordinal)) return false;
        }
        return fParts.Length == tParts.Length;
    }

    public object? ExtractValue(ReadOnlySpan<byte> payload, TagDataType dataType)
    {
        var text = Encoding.UTF8.GetString(payload).Trim();
        if (string.IsNullOrEmpty(JsonPath))
            return EndpointParser.CoerceStringValue(text, dataType);

        try
        {
            using var doc = JsonDocument.Parse(text);
            var cur = doc.RootElement;
            foreach (var seg in JsonPath.Split('.', StringSplitOptions.RemoveEmptyEntries))
            {
                int br = seg.IndexOf('[');
                string prop = br >= 0 ? seg[..br] : seg;
                if (!string.IsNullOrEmpty(prop))
                {
                    if (cur.ValueKind != JsonValueKind.Object || !TryGetPropertyIgnoreCase(cur, prop, out cur))
                        return null;
                }
                while (br >= 0)
                {
                    int end = seg.IndexOf(']', br + 1);
                    if (end < 0) return null;
                    if (!int.TryParse(seg[(br + 1)..end], NumberStyles.Integer, CultureInfo.InvariantCulture, out int arrIdx))
                        return null;
                    if (cur.ValueKind != JsonValueKind.Array || arrIdx < 0 || arrIdx >= cur.GetArrayLength())
                        return null;
                    cur = cur[arrIdx];
                    br = seg.IndexOf('[', end + 1);
                }
            }
            return ConvertJsonElement(cur, dataType);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public byte[] FormatWritePayload(object? value)
    {
        if (JsonWrite && !string.IsNullOrEmpty(JsonPath))
        {
            var segments = JsonPath.Split('.', StringSplitOptions.RemoveEmptyEntries);
            using var ms = new MemoryStream();
            using var w = new Utf8JsonWriter(ms);
            for (int i = 0; i < segments.Length - 1; i++)
            {
                w.WriteStartObject();
                w.WritePropertyName(segments[i]);
            }
            w.WriteStartObject();
            w.WritePropertyName(segments[^1]);
            WriteJsonValue(w, value);
            for (int i = 0; i < segments.Length; i++)
                w.WriteEndObject();
            w.Flush();
            return ms.ToArray();
        }

        string text = value switch
        {
            bool b => b ? "1" : "0",
            null => "",
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? ""
        };
        return Encoding.UTF8.GetBytes(text);
    }

    private static void WriteJsonValue(Utf8JsonWriter w, object? value)
    {
        switch (value)
        {
            case null: w.WriteNullValue(); break;
            case bool b: w.WriteBooleanValue(b); break;
            case int i: w.WriteNumberValue(i); break;
            case long l: w.WriteNumberValue(l); break;
            case float f: w.WriteNumberValue(f); break;
            case double d: w.WriteNumberValue(d); break;
            case decimal m: w.WriteNumberValue(m); break;
            default: w.WriteStringValue(value.ToString()); break;
        }
    }

    private static bool TryGetPropertyIgnoreCase(JsonElement obj, string name, out JsonElement val)
    {
        if (obj.TryGetProperty(name, out val)) return true;
        foreach (var p in obj.EnumerateObject())
        {
            if (p.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                val = p.Value;
                return true;
            }
        }
        val = default;
        return false;
    }

    private static object? ConvertJsonElement(JsonElement el, TagDataType dt)
    {
        if (el.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) return null;
        if (el.ValueKind == JsonValueKind.True) return dt == TagDataType.String ? "true" : true;
        if (el.ValueKind == JsonValueKind.False) return dt == TagDataType.String ? "false" : false;
        if (el.ValueKind == JsonValueKind.Number)
        {
            return dt switch
            {
                TagDataType.Bool => Math.Abs(el.GetDouble()) > 0.000001,
                TagDataType.Int => el.TryGetInt32(out var iv) ? iv : (int)Math.Round(el.GetDouble()),
                TagDataType.Long => el.TryGetInt64(out var lv) ? lv : (long)Math.Round(el.GetDouble()),
                TagDataType.Float => (float)el.GetDouble(),
                TagDataType.Double => el.GetDouble(),
                TagDataType.String => el.GetRawText(),
                _ => el.GetDouble()
            };
        }
        return EndpointParser.CoerceStringValue(el.GetString() ?? el.GetRawText(), dt);
    }
}

/// <summary>
/// Enterprise MQTT v3.1.1 packet codec supporting CleanSession, Last Will &amp; Testament (LWT),
/// QoS 0/1 PUBLISH/PUBACK, SUBSCRIBE/SUBACK, and KeepAlive PINGREQ/PINGRESP.
/// </summary>
public static class MqttPacketCodec
{
    public const byte TypeConnect = 1;
    public const byte TypeConnAck = 2;
    public const byte TypePublish = 3;
    public const byte TypePubAck = 4;
    public const byte TypeSubscribe = 8;
    public const byte TypeSubAck = 9;
    public const byte TypePingReq = 12;
    public const byte TypePingResp = 13;
    public const byte TypeDisconnect = 14;

    public static byte[] BuildConnect(
        string clientId,
        ushort keepAliveSec,
        string? username,
        string? password,
        bool cleanSession = true,
        string? lwtTopic = null,
        string? lwtPayload = null,
        byte lwtQos = 0,
        bool lwtRetain = false)
    {
        using var body = new MemoryStream();
        WriteUtf8(body, "MQTT");
        body.WriteByte(0x04); // v3.1.1

        bool hasLwt = !string.IsNullOrWhiteSpace(lwtTopic);
        byte flags = 0;
        if (cleanSession) flags |= 0x02;
        if (hasLwt)
        {
            flags |= 0x04;
            flags |= (byte)((lwtQos & 0x03) << 3);
            if (lwtRetain) flags |= 0x20;
        }
        if (!string.IsNullOrEmpty(username)) flags |= 0x80;
        if (!string.IsNullOrEmpty(password)) flags |= 0x40;
        body.WriteByte(flags);

        Span<byte> ka = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(ka, keepAliveSec);
        body.Write(ka);

        WriteUtf8(body, clientId);
        if (hasLwt)
        {
            WriteUtf8(body, lwtTopic!);
            WriteUtf8(body, lwtPayload ?? "");
        }
        if (!string.IsNullOrEmpty(username)) WriteUtf8(body, username);
        if (!string.IsNullOrEmpty(password)) WriteUtf8(body, password);

        return WrapPacket(TypeConnect << 4, body.ToArray());
    }

    public static byte[] BuildSubscribe(ushort packetId, IEnumerable<(string TopicFilter, byte Qos)> filters)
    {
        using var body = new MemoryStream();
        Span<byte> pid = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(pid, packetId);
        body.Write(pid);
        foreach (var (filter, qos) in filters)
        {
            WriteUtf8(body, filter);
            body.WriteByte((byte)Math.Clamp((int)qos, 0, 1));
        }
        return WrapPacket((TypeSubscribe << 4) | 0x02, body.ToArray());
    }

    public static byte[] BuildPublish(string topic, ReadOnlySpan<byte> payload, byte qos = 0, bool retain = false, ushort packetId = 1)
    {
        using var body = new MemoryStream();
        WriteUtf8(body, topic);
        if (qos > 0)
        {
            Span<byte> pid = stackalloc byte[2];
            BinaryPrimitives.WriteUInt16BigEndian(pid, packetId);
            body.Write(pid);
        }
        body.Write(payload);
        byte header = (byte)((TypePublish << 4) | ((qos & 0x03) << 1) | (retain ? 1 : 0));
        return WrapPacket(header, body.ToArray());
    }

    public static byte[] BuildPubAck(ushort packetId)
    {
        var buf = new byte[4];
        buf[0] = TypePubAck << 4;
        buf[1] = 2;
        BinaryPrimitives.WriteUInt16BigEndian(buf.AsSpan(2, 2), packetId);
        return buf;
    }

    public static byte[] BuildPingReq() => new byte[] { TypePingReq << 4, 0x00 };
    public static byte[] BuildDisconnect() => new byte[] { TypeDisconnect << 4, 0x00 };

    public static async Task<(byte PacketType, byte Flags, byte[] Body)> ReadPacketAsync(Stream stream, CancellationToken ct, int maxPacketBytes = 1_048_576)
    {
        var first = new byte[1];
        await stream.ReadExactlyAsync(first, ct).ConfigureAwait(false);
        byte packetType = (byte)(first[0] >> 4);
        byte flags = (byte)(first[0] & 0x0F);

        int remaining = 0;
        int multiplier = 1;
        var b = new byte[1];
        for (int i = 0; i < 4; i++)
        {
            await stream.ReadExactlyAsync(b, ct).ConfigureAwait(false);
            remaining += (b[0] & 0x7F) * multiplier;
            if ((b[0] & 0x80) == 0) break;
            multiplier *= 128;
        }

        if (remaining < 0 || remaining > maxPacketBytes)
            throw new IOException($"MQTT packet size {remaining} bytes exceeds security limit {maxPacketBytes} bytes.");

        var body = remaining > 0 ? new byte[remaining] : Array.Empty<byte>();
        if (remaining > 0)
            await stream.ReadExactlyAsync(body, ct).ConfigureAwait(false);

        return (packetType, flags, body);
    }

    public static (string Topic, ushort PacketId, byte[] Payload) ParsePublishBody(ReadOnlySpan<byte> body, byte flags)
    {
        if (body.Length < 2)
            throw new IOException("MQTT PUBLISH packet truncated.");
        ushort topicLen = BinaryPrimitives.ReadUInt16BigEndian(body.Slice(0, 2));
        int offset = 2 + topicLen;
        if (offset > body.Length)
            throw new IOException("MQTT PUBLISH topic exceeds packet length.");

        string topic = Encoding.UTF8.GetString(body.Slice(2, topicLen));
        byte qos = (byte)((flags >> 1) & 0x03);
        ushort packetId = 0;
        if (qos > 0)
        {
            if (offset + 2 > body.Length)
                throw new IOException("MQTT PUBLISH missing packet identifier.");
            packetId = BinaryPrimitives.ReadUInt16BigEndian(body.Slice(offset, 2));
            offset += 2;
        }
        return (topic, packetId, body[offset..].ToArray());
    }

    private static void WriteUtf8(Stream s, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        Span<byte> len = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(len, (ushort)bytes.Length);
        s.Write(len);
        s.Write(bytes);
    }

    private static byte[] WrapPacket(int firstByte, byte[] body)
    {
        var lenBytes = EncodeRemainingLength(body.Length);
        var pkt = new byte[1 + lenBytes.Length + body.Length];
        pkt[0] = (byte)firstByte;
        lenBytes.CopyTo(pkt, 1);
        body.CopyTo(pkt, 1 + lenBytes.Length);
        return pkt;
    }

    private static byte[] EncodeRemainingLength(int length)
    {
        Span<byte> tmp = stackalloc byte[4];
        int i = 0;
        do
        {
            byte encoded = (byte)(length % 128);
            length /= 128;
            if (length > 0) encoded |= 0x80;
            tmp[i++] = encoded;
        } while (length > 0 && i < 4);
        return tmp[..i].ToArray();
    }
}
