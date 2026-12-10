using System.Buffers.Binary;
using System.Text;
using Maximus.Core.Enums;

namespace Maximus.Infrastructure.Opc.Modbus;

/// <summary>
/// Pure-managed Modbus PDU/ADU framing, CRC-16, echo validation, linear scaling,
/// and contiguous block slice decoding.
/// </summary>
public static class ModbusCodec
{
    public const byte FcReadCoils = 0x01;
    public const byte FcReadDiscreteInputs = 0x02;
    public const byte FcReadHoldingRegisters = 0x03;
    public const byte FcReadInputRegisters = 0x04;
    public const byte FcWriteSingleCoil = 0x05;
    public const byte FcWriteSingleRegister = 0x06;
    public const byte FcWriteMultipleCoils = 0x0F;
    public const byte FcWriteMultipleRegisters = 0x10;

    public static byte ReadFunctionForArea(ModbusArea area) => area switch
    {
        ModbusArea.Coil => FcReadCoils,
        ModbusArea.DiscreteInput => FcReadDiscreteInputs,
        ModbusArea.HoldingRegister => FcReadHoldingRegisters,
        ModbusArea.InputRegister => FcReadInputRegisters,
        _ => throw new NotSupportedException($"Unsupported Modbus area {area}")
    };

    public static byte[] BuildReadPdu(ModbusArea area, ushort startAddress, ushort count)
    {
        var pdu = new byte[5];
        pdu[0] = ReadFunctionForArea(area);
        BinaryPrimitives.WriteUInt16BigEndian(pdu.AsSpan(1, 2), startAddress);
        BinaryPrimitives.WriteUInt16BigEndian(pdu.AsSpan(3, 2), count);
        return pdu;
    }

    public static byte[] BuildReadPdu(ModbusAddress addr) =>
        BuildReadPdu(addr.Area, addr.Address, addr.RegisterCount);

    public static byte[] BuildWriteSingleCoilPdu(ushort address, bool value)
    {
        var pdu = new byte[5];
        pdu[0] = FcWriteSingleCoil;
        BinaryPrimitives.WriteUInt16BigEndian(pdu.AsSpan(1, 2), address);
        BinaryPrimitives.WriteUInt16BigEndian(pdu.AsSpan(3, 2), value ? (ushort)0xFF00 : (ushort)0x0000);
        return pdu;
    }

    public static byte[] BuildWriteMultipleCoilsPdu(ushort address, ReadOnlySpan<bool> values)
    {
        int byteCount = (values.Length + 7) / 8;
        var pdu = new byte[6 + byteCount];
        pdu[0] = FcWriteMultipleCoils;
        BinaryPrimitives.WriteUInt16BigEndian(pdu.AsSpan(1, 2), address);
        BinaryPrimitives.WriteUInt16BigEndian(pdu.AsSpan(3, 2), (ushort)values.Length);
        pdu[5] = (byte)byteCount;
        for (int i = 0; i < values.Length; i++)
        {
            if (values[i])
                pdu[6 + (i / 8)] |= (byte)(1 << (i % 8));
        }
        return pdu;
    }

    public static byte[] BuildWriteSingleRegisterPdu(ushort address, ushort rawValue)
    {
        var pdu = new byte[5];
        pdu[0] = FcWriteSingleRegister;
        BinaryPrimitives.WriteUInt16BigEndian(pdu.AsSpan(1, 2), address);
        BinaryPrimitives.WriteUInt16BigEndian(pdu.AsSpan(3, 2), rawValue);
        return pdu;
    }

    public static byte[] BuildWriteMultipleRegistersPdu(ushort address, ReadOnlySpan<ushort> registers)
    {
        int byteCount = registers.Length * 2;
        var pdu = new byte[6 + byteCount];
        pdu[0] = FcWriteMultipleRegisters;
        BinaryPrimitives.WriteUInt16BigEndian(pdu.AsSpan(1, 2), address);
        BinaryPrimitives.WriteUInt16BigEndian(pdu.AsSpan(3, 2), (ushort)registers.Length);
        pdu[5] = (byte)byteCount;
        for (int i = 0; i < registers.Length; i++)
            BinaryPrimitives.WriteUInt16BigEndian(pdu.AsSpan(6 + i * 2, 2), registers[i]);
        return pdu;
    }

    public static byte ThrowIfExceptionResponse(byte expectedFc, ReadOnlySpan<byte> responsePdu)
    {
        if (responsePdu.Length < 2)
            throw new IOException($"Modbus response PDU truncated ({responsePdu.Length} bytes).");

        byte fc = responsePdu[0];
        if ((fc & 0x80) != 0)
        {
            byte code = responsePdu[1];
            throw new ModbusException(expectedFc, code);
        }
        if (fc != expectedFc)
            throw new IOException($"Modbus function mismatch: expected 0x{expectedFc:X2}, got 0x{fc:X2}.");
        return fc;
    }

    public static void ValidateWriteEcho(byte expectedFc, ushort expectedAddress, ushort expectedCountOrValue, ReadOnlySpan<byte> responsePdu)
    {
        ThrowIfExceptionResponse(expectedFc, responsePdu);
        if (responsePdu.Length < 5)
            throw new IOException($"Modbus write echo truncated ({responsePdu.Length} bytes).");
        ushort respAddr = BinaryPrimitives.ReadUInt16BigEndian(responsePdu.Slice(1, 2));
        if (respAddr != expectedAddress)
            throw new IOException($"Modbus write echo address mismatch: expected {expectedAddress}, got {respAddr}.");
        ushort respVal = BinaryPrimitives.ReadUInt16BigEndian(responsePdu.Slice(3, 2));
        if (respVal != expectedCountOrValue)
            throw new IOException($"Modbus write echo value/count mismatch: expected {expectedCountOrValue}, got {respVal}.");
    }

    public static ReadOnlySpan<byte> ExtractReadPayload(ModbusArea area, ReadOnlySpan<byte> responsePdu)
    {
        byte expectedFc = ReadFunctionForArea(area);
        ThrowIfExceptionResponse(expectedFc, responsePdu);
        int byteCount = responsePdu[1];
        if (responsePdu.Length < 2 + byteCount)
            throw new IOException($"Modbus payload truncated: declared {byteCount} bytes, got {responsePdu.Length - 2}.");
        return responsePdu.Slice(2, byteCount);
    }

    public static object? DecodeReadResponse(ModbusAddress addr, ReadOnlySpan<byte> responsePdu) =>
        DecodeFromBlockPayload(addr, addr.Address, ExtractReadPayload(addr.Area, responsePdu));

    /// <summary>
    /// Decodes a single tag from a contiguous block read payload starting at <paramref name="blockStartAddress"/>.
    /// </summary>
    public static object? DecodeFromBlockPayload(ModbusAddress addr, ushort blockStartAddress, ReadOnlySpan<byte> payload)
    {
        int offset = addr.Address - blockStartAddress;
        if (offset < 0)
            throw new ArgumentOutOfRangeException(nameof(blockStartAddress));

        if (addr.Area is ModbusArea.Coil or ModbusArea.DiscreteInput)
        {
            int byteIdx = offset / 8;
            int bitIdx = offset % 8;
            if (byteIdx >= payload.Length)
                throw new IOException($"Coil/DI bit offset {offset} exceeds block length.");
            bool bit = (payload[byteIdx] & (1 << bitIdx)) != 0;
            return addr.DataType switch
            {
                TagDataType.Bool => bit,
                TagDataType.Int => bit ? 1 : 0,
                TagDataType.Long => bit ? 1L : 0L,
                TagDataType.Float => bit ? 1f : 0f,
                TagDataType.Double => bit ? 1d : 0d,
                TagDataType.String => bit ? "1" : "0",
                _ => bit
            };
        }

        int regStartByte = offset * 2;
        int regByteLen = addr.RegisterCount * 2;
        if (regStartByte + regByteLen > payload.Length)
            throw new IOException($"Register range {addr.Address}+{addr.RegisterCount} exceeds block payload length.");

        var slice = payload.Slice(regStartByte, regByteLen);
        var regs = new ushort[addr.RegisterCount];
        for (int i = 0; i < regs.Length; i++)
            regs[i] = BinaryPrimitives.ReadUInt16BigEndian(slice.Slice(i * 2, 2));

        if (addr.BitIndex.HasValue)
            return ((regs[0] >> addr.BitIndex.Value) & 1) != 0;

        var raw = DecodeRegisters(regs, addr.DataType, addr.WordOrderOverride ?? ModbusWordOrder.AbCd, addr.Unsigned);
        return ApplyScaling(raw, addr.Scale, addr.Offset, addr.DataType);
    }

    public static object? DecodeRegisters(ReadOnlySpan<ushort> regs, TagDataType dt, ModbusWordOrder order, bool unsigned = false)
    {
        if (regs.Length == 0) return null;

        switch (dt)
        {
            case TagDataType.Bool:
                return regs[0] != 0;
            case TagDataType.Int:
                if (regs.Length >= 2)
                {
                    uint u32 = AssembleUInt32(regs[0], regs[1], order);
                    return unsigned && u32 <= int.MaxValue ? (int)u32 : unchecked((int)u32);
                }
                return unsigned ? (int)regs[0] : (int)(short)regs[0];
            case TagDataType.Long:
                if (regs.Length >= 4) return (long)AssembleUInt64(regs, order);
                if (regs.Length >= 2)
                {
                    uint u32 = AssembleUInt32(regs[0], regs[1], order);
                    return unsigned ? (long)u32 : (long)unchecked((int)u32);
                }
                return unsigned ? (long)regs[0] : (long)(short)regs[0];
            case TagDataType.Float:
                if (regs.Length >= 2)
                    return BitConverter.Int32BitsToSingle((int)AssembleUInt32(regs[0], regs[1], order));
                return unsigned ? (float)regs[0] : (float)(short)regs[0];
            case TagDataType.Double:
                if (regs.Length >= 4)
                    return BitConverter.Int64BitsToDouble((long)AssembleUInt64(regs, order));
                if (regs.Length >= 2)
                    return (double)BitConverter.Int32BitsToSingle((int)AssembleUInt32(regs[0], regs[1], order));
                return unsigned ? (double)regs[0] : (double)(short)regs[0];
            case TagDataType.String:
                var bytes = new byte[regs.Length * 2];
                for (int i = 0; i < regs.Length; i++)
                {
                    bytes[i * 2] = (byte)(regs[i] >> 8);
                    bytes[i * 2 + 1] = (byte)(regs[i] & 0xFF);
                }
                int nul = Array.IndexOf(bytes, (byte)0);
                int len = nul >= 0 ? nul : bytes.Length;
                return Encoding.ASCII.GetString(bytes, 0, len).TrimEnd('\0', ' ');
            case TagDataType.DateTime:
                if (regs.Length >= 4)
                    return DateTimeOffset.FromUnixTimeMilliseconds((long)AssembleUInt64(regs, order));
                return DateTimeOffset.FromUnixTimeSeconds(regs.Length >= 2 ? AssembleUInt32(regs[0], regs[1], order) : regs[0]);
            default:
                return (int)(short)regs[0];
        }
    }

    public static ushort[] EncodeRegisters(object? value, TagDataType dt, int registerCount, ModbusWordOrder order, double scale = 1.0, double offset = 0.0)
    {
        if (dt is TagDataType.Int or TagDataType.Long or TagDataType.Float or TagDataType.Double &&
            (Math.Abs(scale - 1.0) > 1e-12 || Math.Abs(offset) > 1e-12) &&
            Math.Abs(scale) > 1e-12)
        {
            value = (Convert.ToDouble(value ?? 0) - offset) / scale;
        }

        switch (dt)
        {
            case TagDataType.Bool:
                return new[] { Convert.ToBoolean(value) ? (ushort)1 : (ushort)0 };
            case TagDataType.Int:
                if (registerCount >= 2)
                    return SplitUInt32(unchecked((uint)Convert.ToInt32(value)), order);
                return new[] { unchecked((ushort)Convert.ToInt16(value)) };
            case TagDataType.Long:
                if (registerCount >= 4)
                    return SplitUInt64(unchecked((ulong)Convert.ToInt64(value)), order);
                return SplitUInt32(unchecked((uint)Convert.ToInt32(value)), order);
            case TagDataType.Float:
            {
                float f = Convert.ToSingle(value);
                return SplitUInt32(unchecked((uint)BitConverter.SingleToInt32Bits(f)), order);
            }
            case TagDataType.Double:
            {
                double d = Convert.ToDouble(value);
                if (registerCount >= 4)
                    return SplitUInt64(unchecked((ulong)BitConverter.DoubleToInt64Bits(d)), order);
                return SplitUInt32(unchecked((uint)BitConverter.SingleToInt32Bits((float)d)), order);
            }
            case TagDataType.String:
            {
                var str = value?.ToString() ?? string.Empty;
                var regs = new ushort[Math.Max(1, registerCount)];
                var buf = new byte[regs.Length * 2];
                var ascii = Encoding.ASCII.GetBytes(str);
                Array.Copy(ascii, buf, Math.Min(ascii.Length, buf.Length));
                for (int i = 0; i < regs.Length; i++)
                    regs[i] = (ushort)((buf[i * 2] << 8) | buf[i * 2 + 1]);
                return regs;
            }
            default:
                return new[] { unchecked((ushort)Convert.ToInt16(value ?? 0)) };
        }
    }

    private static object? ApplyScaling(object? val, double scale, double offset, TagDataType dt)
    {
        if (val is null || (Math.Abs(scale - 1.0) <= 1e-12 && Math.Abs(offset) <= 1e-12))
            return val;

        if (dt is not (TagDataType.Int or TagDataType.Long or TagDataType.Float or TagDataType.Double))
            return val;

        double scaled = Convert.ToDouble(val) * scale + offset;
        return dt switch
        {
            TagDataType.Int => (int)Math.Round(scaled),
            TagDataType.Long => (long)Math.Round(scaled),
            TagDataType.Float => (float)scaled,
            TagDataType.Double => scaled,
            _ => val
        };
    }

    private static uint AssembleUInt32(ushort r0, ushort r1, ModbusWordOrder order)
    {
        byte a = (byte)(r0 >> 8), b = (byte)(r0 & 0xFF);
        byte c = (byte)(r1 >> 8), d = (byte)(r1 & 0xFF);
        return order switch
        {
            ModbusWordOrder.AbCd => ((uint)a << 24) | ((uint)b << 16) | ((uint)c << 8) | d,
            ModbusWordOrder.CdAb => ((uint)c << 24) | ((uint)d << 16) | ((uint)a << 8) | b,
            ModbusWordOrder.BaDc => ((uint)b << 24) | ((uint)a << 16) | ((uint)d << 8) | c,
            ModbusWordOrder.DcBa => ((uint)d << 24) | ((uint)c << 16) | ((uint)b << 8) | a,
            _ => ((uint)a << 24) | ((uint)b << 16) | ((uint)c << 8) | d
        };
    }

    private static ushort[] SplitUInt32(uint v, ModbusWordOrder order)
    {
        byte a = (byte)((v >> 24) & 0xFF);
        byte b = (byte)((v >> 16) & 0xFF);
        byte c = (byte)((v >> 8) & 0xFF);
        byte d = (byte)(v & 0xFF);
        return order switch
        {
            ModbusWordOrder.AbCd => new[] { (ushort)((a << 8) | b), (ushort)((c << 8) | d) },
            ModbusWordOrder.CdAb => new[] { (ushort)((c << 8) | d), (ushort)((a << 8) | b) },
            ModbusWordOrder.BaDc => new[] { (ushort)((b << 8) | a), (ushort)((d << 8) | c) },
            ModbusWordOrder.DcBa => new[] { (ushort)((d << 8) | c), (ushort)((b << 8) | a) },
            _ => new[] { (ushort)((a << 8) | b), (ushort)((c << 8) | d) }
        };
    }

    private static ulong AssembleUInt64(ReadOnlySpan<ushort> regs, ModbusWordOrder order)
    {
        Span<byte> bytes = stackalloc byte[8];
        for (int i = 0; i < 4; i++)
        {
            bytes[i * 2] = (byte)(regs[i] >> 8);
            bytes[i * 2 + 1] = (byte)(regs[i] & 0xFF);
        }
        return order switch
        {
            ModbusWordOrder.AbCd => BinaryPrimitives.ReadUInt64BigEndian(bytes),
            ModbusWordOrder.DcBa => BinaryPrimitives.ReadUInt64LittleEndian(bytes),
            ModbusWordOrder.CdAb => ((ulong)regs[3] << 48) | ((ulong)regs[2] << 32) | ((ulong)regs[1] << 16) | regs[0],
            ModbusWordOrder.BaDc => ((ulong)SwapBytes(regs[0]) << 48) | ((ulong)SwapBytes(regs[1]) << 32) | ((ulong)SwapBytes(regs[2]) << 16) | SwapBytes(regs[3]),
            _ => BinaryPrimitives.ReadUInt64BigEndian(bytes)
        };
    }

    private static ushort[] SplitUInt64(ulong v, ModbusWordOrder order)
    {
        Span<byte> bytes = stackalloc byte[8];
        BinaryPrimitives.WriteUInt64BigEndian(bytes, v);
        ushort r0 = BinaryPrimitives.ReadUInt16BigEndian(bytes[0..2]);
        ushort r1 = BinaryPrimitives.ReadUInt16BigEndian(bytes[2..4]);
        ushort r2 = BinaryPrimitives.ReadUInt16BigEndian(bytes[4..6]);
        ushort r3 = BinaryPrimitives.ReadUInt16BigEndian(bytes[6..8]);
        return order switch
        {
            ModbusWordOrder.AbCd => new[] { r0, r1, r2, r3 },
            ModbusWordOrder.CdAb => new[] { r3, r2, r1, r0 },
            ModbusWordOrder.BaDc => new[] { SwapBytes(r0), SwapBytes(r1), SwapBytes(r2), SwapBytes(r3) },
            ModbusWordOrder.DcBa => new[] { SwapBytes(r3), SwapBytes(r2), SwapBytes(r1), SwapBytes(r0) },
            _ => new[] { r0, r1, r2, r3 }
        };
    }

    private static ushort SwapBytes(ushort x) => (ushort)((x >> 8) | (x << 8));

    public static ushort ComputeCrc16(ReadOnlySpan<byte> data)
    {
        ushort crc = 0xFFFF;
        foreach (byte b in data)
        {
            crc ^= b;
            for (int i = 0; i < 8; i++)
            {
                bool lsb = (crc & 0x0001) != 0;
                crc >>= 1;
                if (lsb) crc ^= 0xA001;
            }
        }
        return crc;
    }

    public static string DescribeException(byte code) => code switch
    {
        0x01 => "Illegal Function",
        0x02 => "Illegal Data Address",
        0x03 => "Illegal Data Value",
        0x04 => "Slave Device Failure",
        0x05 => "Acknowledge",
        0x06 => "Slave Device Busy",
        0x08 => "Memory Parity Error",
        0x0A => "Gateway Path Unavailable",
        0x0B => "Gateway Target Device Failed to Respond",
        _ => "Unknown Exception"
    };
}

public sealed class ModbusException : IOException
{
    public byte FunctionCode { get; }
    public byte ExceptionCode { get; }

    public ModbusException(byte functionCode, byte exceptionCode)
        : base($"Modbus exception for FC {functionCode:X2}: code 0x{exceptionCode:X2} ({ModbusCodec.DescribeException(exceptionCode)}).")
    {
        FunctionCode = functionCode;
        ExceptionCode = exceptionCode;
    }
}
