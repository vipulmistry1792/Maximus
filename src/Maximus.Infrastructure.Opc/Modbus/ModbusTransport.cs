using System.Buffers.Binary;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Maximus.Infrastructure.Opc.Providers;
using Microsoft.Win32.SafeHandles;

namespace Maximus.Infrastructure.Opc.Modbus;

public interface IModbusTransport : IAsyncDisposable
{
    bool IsConnected { get; }
    string ActiveEndpoint { get; }
    Task ConnectAsync(CancellationToken ct);
    Task DisconnectAsync(CancellationToken ct);
    Task<byte[]> ExchangePduAsync(byte unitId, ReadOnlyMemory<byte> requestPdu, CancellationToken ct);
}

/// <summary>
/// Enterprise Modbus TCP (MBAP ADU) transport with primary/backup failover endpoints,
/// TCP KeepAlive, and configurable transient retry.
/// </summary>
public sealed class ModbusTcpTransport : IModbusTransport
{
    private readonly IReadOnlyList<EndpointParser.HostPort> _targets;
    private readonly int _timeoutMs;
    private readonly int _retries;
    private readonly SemaphoreSlim _ioGate = new(1, 1);
    private TcpClient? _tcp;
    private NetworkStream? _stream;
    private int _activeIdx;
    private int _txId;

    internal ModbusTcpTransport(IReadOnlyList<EndpointParser.HostPort> targets, int timeoutMs = 3000, int retries = 1)
    {
        if (targets.Count == 0)
            throw new ArgumentException("At least one Modbus TCP target is required.", nameof(targets));
        _targets = targets;
        _timeoutMs = Math.Max(300, timeoutMs);
        _retries = Math.Clamp(retries, 0, 5);
    }

    public ModbusTcpTransport(string host, int port = 502, int timeoutMs = 3000)
        : this(new[] { new EndpointParser.HostPort(host, port) }, timeoutMs, 1) { }

    public bool IsConnected => _tcp?.Connected == true && _stream != null;
    public string ActiveEndpoint => $"{_targets[_activeIdx].Host}:{_targets[_activeIdx].Port}";

    public async Task ConnectAsync(CancellationToken ct)
    {
        await _ioGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await CloseLockedAsync().ConfigureAwait(false);
            Exception? lastEx = null;
            for (int attempt = 0; attempt < _targets.Count; attempt++)
            {
                int idx = (_activeIdx + attempt) % _targets.Count;
                var target = _targets[idx];
                try
                {
                    var tcp = new TcpClient { NoDelay = true };
                    tcp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
                    using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    cts.CancelAfter(_timeoutMs);
                    await tcp.ConnectAsync(target.Host, target.Port, cts.Token).ConfigureAwait(false);
                    _tcp = tcp;
                    _stream = tcp.GetStream();
                    _activeIdx = idx;
                    return;
                }
                catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
                {
                    lastEx = ex;
                }
            }
            throw new IOException($"Modbus TCP connect failed across {_targets.Count} endpoint(s): {lastEx?.Message}", lastEx);
        }
        finally { _ioGate.Release(); }
    }

    public async Task DisconnectAsync(CancellationToken ct)
    {
        await _ioGate.WaitAsync(CancellationToken.None).ConfigureAwait(false);
        try { await CloseLockedAsync().ConfigureAwait(false); }
        finally { _ioGate.Release(); }
    }

    public async Task<byte[]> ExchangePduAsync(byte unitId, ReadOnlyMemory<byte> requestPdu, CancellationToken ct)
    {
        await _ioGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            Exception? lastEx = null;
            for (int attempt = 0; attempt <= _retries; attempt++)
            {
                try
                {
                    if (_stream == null || _tcp?.Connected != true)
                        throw new IOException("Modbus TCP client is not connected.");

                    ushort tx = unchecked((ushort)Interlocked.Increment(ref _txId));
                    var adu = BuildTcpAdu(tx, unitId, requestPdu.Span);

                    using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    cts.CancelAfter(_timeoutMs);

                    await _stream.WriteAsync(adu, cts.Token).ConfigureAwait(false);
                    await _stream.FlushAsync(cts.Token).ConfigureAwait(false);

                    var mbap = new byte[7];
                    await _stream.ReadExactlyAsync(mbap, cts.Token).ConfigureAwait(false);

                    ushort respTx = BinaryPrimitives.ReadUInt16BigEndian(mbap.AsSpan(0, 2));
                    ushort proto = BinaryPrimitives.ReadUInt16BigEndian(mbap.AsSpan(2, 2));
                    ushort len = BinaryPrimitives.ReadUInt16BigEndian(mbap.AsSpan(4, 2));
                    if (proto != 0 || len < 2 || len > 260)
                        throw new IOException($"Malformed MBAP header (tx={respTx}, proto={proto}, len={len}).");
                    if (respTx != tx)
                        throw new IOException($"MBAP transaction mismatch: expected {tx}, got {respTx}.");

                    var pdu = new byte[len - 1];
                    await _stream.ReadExactlyAsync(pdu, cts.Token).ConfigureAwait(false);
                    return pdu;
                }
                catch (Exception ex) when (attempt < _retries && !(ex is OperationCanceledException && ct.IsCancellationRequested))
                {
                    lastEx = ex;
                    await CloseLockedAsync().ConfigureAwait(false);
                    // Rotate to next endpoint on failover if available
                    if (_targets.Count > 1)
                        _activeIdx = (_activeIdx + 1) % _targets.Count;
                    try
                    {
                        var target = _targets[_activeIdx];
                        var tcp = new TcpClient { NoDelay = true };
                        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                        cts.CancelAfter(_timeoutMs);
                        await tcp.ConnectAsync(target.Host, target.Port, cts.Token).ConfigureAwait(false);
                        _tcp = tcp;
                        _stream = tcp.GetStream();
                    }
                    catch { /* will throw on next/final attempt */ }
                }
            }
            await CloseLockedAsync().ConfigureAwait(false);
            throw lastEx ?? new IOException("Modbus TCP exchange failed.");
        }
        finally { _ioGate.Release(); }
    }

    private static byte[] BuildTcpAdu(ushort tx, byte unitId, ReadOnlySpan<byte> pduSpan)
    {
        var adu = new byte[7 + pduSpan.Length];
        BinaryPrimitives.WriteUInt16BigEndian(adu.AsSpan(0, 2), tx);
        BinaryPrimitives.WriteUInt16BigEndian(adu.AsSpan(2, 2), 0);
        BinaryPrimitives.WriteUInt16BigEndian(adu.AsSpan(4, 2), (ushort)(1 + pduSpan.Length));
        adu[6] = unitId;
        pduSpan.CopyTo(adu.AsSpan(7));
        return adu;
    }

    private Task CloseLockedAsync()
    {
        try { _stream?.Dispose(); } catch { }
        try { _tcp?.Dispose(); } catch { }
        _stream = null;
        _tcp = null;
        return Task.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync(CancellationToken.None).ConfigureAwait(false);
        _ioGate.Dispose();
    }
}

/// <summary>
/// Enterprise Modbus RTU transport supporting Windows COM ports (with RS-485 t3.5 inter-frame guard
/// and CRC retries) and redundant RTU-over-TCP gateways.
/// </summary>
public sealed class ModbusRtuTransport : IModbusTransport
{
    private readonly string? _serialPort;
    private readonly int _baudRate;
    private readonly string _parity;
    private readonly int _dataBits;
    private readonly string _stopBits;
    private readonly int _interFrameDelayMs;
    private readonly IReadOnlyList<EndpointParser.HostPort> _tcpTargets;
    private readonly int _timeoutMs;
    private readonly int _retries;
    private readonly SemaphoreSlim _ioGate = new(1, 1);

    private Win32SerialConnection? _serial;
    private TcpClient? _tcp;
    private NetworkStream? _tcpStream;
    private int _activeIdx;
    private long _lastFrameTicks;

    internal ModbusRtuTransport(
        string portOrTcpHost,
        int baudRate = 9600,
        string parity = "None",
        int dataBits = 8,
        string stopBits = "1",
        int tcpPort = 0,
        int timeoutMs = 2000,
        int retries = 2,
        IReadOnlyList<EndpointParser.HostPort>? tcpTargets = null)
    {
        if (tcpTargets is { Count: > 0 })
        {
            _tcpTargets = tcpTargets;
        }
        else if (tcpPort > 0)
        {
            _tcpTargets = new[] { new EndpointParser.HostPort(portOrTcpHost, tcpPort) };
        }
        else
        {
            _serialPort = portOrTcpHost;
            _tcpTargets = Array.Empty<EndpointParser.HostPort>();
        }

        _baudRate = Math.Max(300, baudRate);
        _parity = parity;
        _dataBits = dataBits;
        _stopBits = stopBits;
        _timeoutMs = Math.Max(300, timeoutMs);
        _retries = Math.Clamp(retries, 0, 5);
        // Modbus RTU t3.5 spec: min 1.75ms above 19200 baud, or 38.5 bits / baud_rate
        _interFrameDelayMs = _baudRate >= 19200 ? 2 : Math.Max(2, (int)Math.Ceiling(38500.0 / _baudRate));
    }

    public bool IsConnected => _tcpTargets.Count > 0
        ? (_tcp?.Connected == true && _tcpStream != null)
        : (_serial?.IsOpen == true);

    public string ActiveEndpoint => _tcpTargets.Count > 0
        ? $"{_tcpTargets[_activeIdx].Host}:{_tcpTargets[_activeIdx].Port}"
        : (_serialPort ?? "COM");

    public async Task ConnectAsync(CancellationToken ct)
    {
        await _ioGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            CloseLocked();
            if (_tcpTargets.Count > 0)
            {
                Exception? lastEx = null;
                for (int attempt = 0; attempt < _tcpTargets.Count; attempt++)
                {
                    int idx = (_activeIdx + attempt) % _tcpTargets.Count;
                    var tgt = _tcpTargets[idx];
                    try
                    {
                        var tcp = new TcpClient { NoDelay = true };
                        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                        cts.CancelAfter(_timeoutMs);
                        await tcp.ConnectAsync(tgt.Host, tgt.Port, cts.Token).ConfigureAwait(false);
                        _tcp = tcp;
                        _tcpStream = tcp.GetStream();
                        _activeIdx = idx;
                        return;
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
                    {
                        lastEx = ex;
                    }
                }
                throw new IOException($"Modbus RTU-over-TCP connect failed: {lastEx?.Message}", lastEx);
            }
            else if (_serialPort != null)
            {
                if (!OperatingSystem.IsWindows())
                    throw new PlatformNotSupportedException("Native Modbus RTU serial COM ports are supported on Windows; use modbusrtu://tcp://host:port on non-Windows hosts.");
                _serial = Win32SerialConnection.Open(_serialPort, _baudRate, _parity, _dataBits, _stopBits, _timeoutMs);
            }
        }
        finally { _ioGate.Release(); }
    }

    public async Task DisconnectAsync(CancellationToken ct)
    {
        await _ioGate.WaitAsync(CancellationToken.None).ConfigureAwait(false);
        try { CloseLocked(); }
        finally { _ioGate.Release(); }
    }

    public async Task<byte[]> ExchangePduAsync(byte unitId, ReadOnlyMemory<byte> requestPdu, CancellationToken ct)
    {
        await _ioGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            Exception? lastEx = null;
            for (int attempt = 0; attempt <= _retries; attempt++)
            {
                try
                {
                    if (!IsConnected)
                        throw new IOException("Modbus RTU transport is not connected.");

                    var frame = BuildRtuAdu(unitId, requestPdu.Span);
                    using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    cts.CancelAfter(_timeoutMs);

                    if (_tcpStream != null)
                    {
                        await _tcpStream.WriteAsync(frame, cts.Token).ConfigureAwait(false);
                        await _tcpStream.FlushAsync(cts.Token).ConfigureAwait(false);
                        return await ReadRtuResponseFromStreamAsync(unitId,
                            (len, token) => ReadExactStreamAsync(_tcpStream, len, token), cts.Token).ConfigureAwait(false);
                    }

                    if (_serial != null && OperatingSystem.IsWindows())
                    {
                        long elapsedMs = (Environment.TickCount64 - _lastFrameTicks);
                        if (elapsedMs < _interFrameDelayMs)
                            await Task.Delay((int)(_interFrameDelayMs - elapsedMs), cts.Token).ConfigureAwait(false);

                        _serial.Purge();
                        _serial.Write(frame);
                        var res = await ReadRtuResponseFromStreamAsync(unitId,
                            (len, _) => Task.FromResult(_serial.ReadExact(len)), cts.Token).ConfigureAwait(false);
                        _lastFrameTicks = Environment.TickCount64;
                        return res;
                    }

                    throw new IOException("Modbus RTU transport closed.");
                }
                catch (ModbusException)
                {
                    throw; // Protocol-level exception from PLC should not be retried blindly
                }
                catch (Exception ex) when (attempt < _retries && !(ex is OperationCanceledException && ct.IsCancellationRequested))
                {
                    lastEx = ex;
                    bool isProtocolFramingNoise = ex.Message.Contains("CRC", StringComparison.Ordinal) ||
                                                  ex.Message.Contains("mismatch", StringComparison.Ordinal);
                    await Task.Delay(_interFrameDelayMs * 2, ct).ConfigureAwait(false);
                    if (_tcpTargets.Count > 0 && isProtocolFramingNoise)
                    {
                        DrainTcpRxBuffer();
                    }
                    else if (_tcpTargets.Count > 0)
                    {
                        CloseLocked();
                        if (_tcpTargets.Count > 1) _activeIdx = (_activeIdx + 1) % _tcpTargets.Count;
                        try
                        {
                            var tgt = _tcpTargets[_activeIdx];
                            var tcp = new TcpClient { NoDelay = true };
                            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                            cts.CancelAfter(_timeoutMs);
                            await tcp.ConnectAsync(tgt.Host, tgt.Port, cts.Token).ConfigureAwait(false);
                            _tcp = tcp;
                            _tcpStream = tcp.GetStream();
                        }
                        catch { }
                    }
                }
            }
            CloseLocked();
            throw lastEx ?? new IOException("Modbus RTU exchange failed.");
        }
        finally { _ioGate.Release(); }
    }

    private void DrainTcpRxBuffer()
    {
        try
        {
            while (_tcp is { Connected: true } && _tcpStream is not null && _tcp.Available > 0)
            {
                if (_tcpStream.ReadByte() < 0) break;
            }
        }
        catch { }
    }

    private static byte[] BuildRtuAdu(byte unitId, ReadOnlySpan<byte> pduSpan)
    {
        var frame = new byte[1 + pduSpan.Length + 2];
        frame[0] = unitId;
        pduSpan.CopyTo(frame.AsSpan(1));
        ushort crc = ModbusCodec.ComputeCrc16(frame.AsSpan(0, 1 + pduSpan.Length));
        BinaryPrimitives.WriteUInt16LittleEndian(frame.AsSpan(1 + pduSpan.Length, 2), crc);
        return frame;
    }

    private static async Task<byte[]> ReadExactStreamAsync(NetworkStream stream, int count, CancellationToken ct)
    {
        var buf = new byte[count];
        await stream.ReadExactlyAsync(buf, ct).ConfigureAwait(false);
        return buf;
    }

    private static async Task<byte[]> ReadRtuResponseFromStreamAsync(
        byte expectedUnitId,
        Func<byte, CancellationToken, Task<byte[]>> readFn,
        CancellationToken ct)
    {
        var hdr = await readFn(2, ct).ConfigureAwait(false);
        if (hdr[0] != expectedUnitId)
            throw new IOException($"Modbus RTU unit mismatch: expected {expectedUnitId}, got {hdr[0]}.");

        byte fc = hdr[1];
        byte[] rest;
        if ((fc & 0x80) != 0)
        {
            rest = await readFn(3, ct).ConfigureAwait(false);
        }
        else if (fc is ModbusCodec.FcReadCoils or ModbusCodec.FcReadDiscreteInputs
              or ModbusCodec.FcReadHoldingRegisters or ModbusCodec.FcReadInputRegisters)
        {
            var bcArr = await readFn(1, ct).ConfigureAwait(false);
            byte byteCount = bcArr[0];
            var body = await readFn((byte)(byteCount + 2), ct).ConfigureAwait(false);
            rest = new byte[1 + body.Length];
            rest[0] = byteCount;
            body.CopyTo(rest, 1);
        }
        else
        {
            rest = await readFn(6, ct).ConfigureAwait(false);
        }

        var full = new byte[2 + rest.Length];
        full[0] = hdr[0];
        full[1] = hdr[1];
        rest.CopyTo(full, 2);

        ushort calcCrc = ModbusCodec.ComputeCrc16(full.AsSpan(0, full.Length - 2));
        ushort wireCrc = BinaryPrimitives.ReadUInt16LittleEndian(full.AsSpan(full.Length - 2, 2));
        if (calcCrc != wireCrc)
            throw new IOException($"Modbus RTU CRC mismatch: expected 0x{calcCrc:X4}, got 0x{wireCrc:X4}.");

        return full.AsSpan(1, full.Length - 3).ToArray();
    }

    private void CloseLocked()
    {
        try { _tcpStream?.Dispose(); } catch { }
        try { _tcp?.Dispose(); } catch { }
        try { _serial?.Dispose(); } catch { }
        _tcpStream = null;
        _tcp = null;
        _serial = null;
    }

    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync(CancellationToken.None).ConfigureAwait(false);
        _ioGate.Dispose();
    }

    [SupportedOSPlatform("windows")]
    private sealed class Win32SerialConnection : IDisposable
    {
        private readonly SafeFileHandle _handle;

        private Win32SerialConnection(SafeFileHandle handle) => _handle = handle;
        public bool IsOpen => !_handle.IsClosed && !_handle.IsInvalid;

        public static Win32SerialConnection Open(string portName, int baud, string parity, int dataBits, string stopBits, int timeoutMs)
        {
            var winPath = portName.StartsWith(@"\\.\", StringComparison.Ordinal) ? portName : $@"\\.\{portName}";
            var handle = CreateFile(winPath, 0xC0000000, 0, IntPtr.Zero, 3, 0, IntPtr.Zero);
            if (handle.IsInvalid)
                throw new IOException($"Failed to open serial port '{portName}' (Win32 error {Marshal.GetLastWin32Error()}).");

            try
            {
                var dcb = new DCB { DCBlength = (uint)Marshal.SizeOf<DCB>() };
                if (!GetCommState(handle, ref dcb))
                    throw new IOException($"GetCommState failed for '{portName}' (error {Marshal.GetLastWin32Error()}).");

                dcb.BaudRate = (uint)baud;
                dcb.ByteSize = (byte)Math.Clamp(dataBits, 5, 8);
                dcb.Parity = parity.Trim().ToLowerInvariant() switch
                {
                    "odd" => 1,
                    "even" => 2,
                    "mark" => 3,
                    "space" => 4,
                    _ => 0
                };
                dcb.StopBits = stopBits.Trim() switch
                {
                    "1.5" => 1,
                    "2" => 2,
                    _ => 0
                };
                dcb.Flags = 0x00000001;

                if (!SetCommState(handle, ref dcb))
                    throw new IOException($"SetCommState failed for '{portName}' (error {Marshal.GetLastWin32Error()}).");

                var timeouts = new COMMTIMEOUTS
                {
                    ReadIntervalTimeout = 50,
                    ReadTotalTimeoutMultiplier = 10,
                    ReadTotalTimeoutConstant = (uint)timeoutMs,
                    WriteTotalTimeoutMultiplier = 10,
                    WriteTotalTimeoutConstant = (uint)timeoutMs
                };
                if (!SetCommTimeouts(handle, ref timeouts))
                    throw new IOException($"SetCommTimeouts failed for '{portName}' (error {Marshal.GetLastWin32Error()}).");

                return new Win32SerialConnection(handle);
            }
            catch
            {
                handle.Dispose();
                throw;
            }
        }

        public void Purge() => PurgeComm(_handle, 0x000F);

        public void Write(byte[] data)
        {
            if (!WriteFile(_handle, data, (uint)data.Length, out uint written, IntPtr.Zero) || written != data.Length)
                throw new IOException($"Serial write failed (Win32 error {Marshal.GetLastWin32Error()}).");
        }

        public byte[] ReadExact(int count)
        {
            var buf = new byte[count];
            int offset = 0;
            while (offset < count)
            {
                var chunk = new byte[count - offset];
                if (!ReadFile(_handle, chunk, (uint)chunk.Length, out uint read, IntPtr.Zero))
                    throw new IOException($"Serial read failed (Win32 error {Marshal.GetLastWin32Error()}).");
                if (read == 0)
                    throw new TimeoutException($"Serial read timed out after receiving {offset}/{count} bytes.");
                Buffer.BlockCopy(chunk, 0, buf, offset, (int)read);
                offset += (int)read;
            }
            return buf;
        }

        public void Dispose() => _handle.Dispose();

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern SafeFileHandle CreateFile(string lpFileName, uint dwDesiredAccess, uint dwShareMode,
            IntPtr lpSecurityAttributes, uint dwCreationDisposition, uint dwFlagsAndAttributes, IntPtr hTemplateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetCommState(SafeFileHandle hFile, ref DCB lpDCB);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetCommState(SafeFileHandle hFile, ref DCB lpDCB);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetCommTimeouts(SafeFileHandle hFile, ref COMMTIMEOUTS lpCommTimeouts);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool PurgeComm(SafeFileHandle hFile, uint dwFlags);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool ReadFile(SafeFileHandle hFile, [Out] byte[] lpBuffer, uint nNumberOfBytesToRead,
            out uint lpNumberOfBytesRead, IntPtr lpOverlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool WriteFile(SafeFileHandle hFile, byte[] lpBuffer, uint nNumberOfBytesToWrite,
            out uint lpNumberOfBytesWritten, IntPtr lpOverlapped);

        [StructLayout(LayoutKind.Sequential)]
        private struct DCB
        {
            public uint DCBlength;
            public uint BaudRate;
            public uint Flags;
            public ushort wReserved;
            public ushort XonLim;
            public ushort XoffLim;
            public byte ByteSize;
            public byte Parity;
            public byte StopBits;
            public sbyte XonChar;
            public sbyte XoffChar;
            public sbyte ErrorChar;
            public sbyte EofChar;
            public sbyte EvtChar;
            public ushort wReserved1;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct COMMTIMEOUTS
        {
            public uint ReadIntervalTimeout;
            public uint ReadTotalTimeoutMultiplier;
            public uint ReadTotalTimeoutConstant;
            public uint WriteTotalTimeoutMultiplier;
            public uint WriteTotalTimeoutConstant;
        }
    }
}
