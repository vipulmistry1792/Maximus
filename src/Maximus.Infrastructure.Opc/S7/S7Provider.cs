using System.Collections.Concurrent;
using Maximus.Application.Diagnostics;
using Maximus.Configuration;
using Maximus.Core.Abstractions;
using Maximus.Core.Domain;
using Maximus.Core.Enums;
using Maximus.Infrastructure.Opc.Providers;
using Microsoft.Extensions.Logging;
using Sharp7;

namespace Maximus.Infrastructure.Opc.S7;

public sealed class S7Provider : OpcProviderBase
{
    public override OpcProtocol Protocol => OpcProtocol.S7;

    public record S7EndpointConfig(string Host, int Rack, int Slot, string? BackupHost = null, int BackupRack = 0, int BackupSlot = 1);

    private readonly string _host;
    private readonly int _rack;
    private readonly int _slot;
    private readonly string? _backupHost;
    private readonly int _backupRack;
    private readonly int _backupSlot;
    private string _activeHost;
    private int _activeRack;
    private int _activeSlot;
    private readonly ILogger _log;
    private readonly Func<bool>? _plcDiagnosticsEnabled;

    private readonly S7Client _client = new();

    private readonly List<Timer> _timers = new();
    private readonly ConcurrentDictionary<string, S7Address> _addr =
        new(StringComparer.OrdinalIgnoreCase);

    // Sharp7 S7Client is not thread safe.
    private readonly object _ioLock = new();

    private int _consecutiveFailures;

    // Prevents multiple timer callbacks from reading the S7Client simultaneously.
    private int _readCycleRunning;

    // Prevents Dispose / reconnect from racing with an active read.
    private int _disposed;

    private const int FailureThreshold = 3;

    public S7Provider(
        string serverId,
        string endpointUrl,
        ILogger log)
        : this(serverId, endpointUrl, log, null)
    {
    }

    public S7Provider(
        string serverId,
        string endpointUrl,
        ILogger log,
        Func<bool>? plcDiagnosticsEnabled)
        : base(serverId)
    {
        _log = log;
        _plcDiagnosticsEnabled = plcDiagnosticsEnabled;

        var cfg = ParseDetailedEndpoint(endpointUrl);

        _host = cfg.Host;
        _rack = cfg.Rack;
        _slot = cfg.Slot;
        _backupHost = cfg.BackupHost;
        _backupRack = cfg.BackupRack;
        _backupSlot = cfg.BackupSlot;

        _activeHost = _host;
        _activeRack = _rack;
        _activeSlot = _slot;
    }

    public static (string host, int rack, int slot) ParseEndpoint(
        string endpointUrl)
    {
        var cfg = ParseDetailedEndpoint(endpointUrl);
        return (cfg.Host, cfg.Rack, cfg.Slot);
    }

    public static S7EndpointConfig ParseDetailedEndpoint(
        string endpointUrl)
    {
        if (string.IsNullOrWhiteSpace(endpointUrl))
            throw new ArgumentException(
                "S7 endpoint cannot be empty.",
                nameof(endpointUrl));

        var s = endpointUrl.Trim();

        s = s.Replace(
            "s7://",
            "",
            StringComparison.OrdinalIgnoreCase);

        var host = s;
        var rack = 0;
        var slot = 1;
        string? backupHost = null;
        var backupRack = 0;
        var backupSlot = 1;

        var qi = s.IndexOf('?');

        if (qi >= 0)
        {
            host = s[..qi];

            var query = s[(qi + 1)..];

            foreach (var kv in query.Split(
                         '&',
                         StringSplitOptions.RemoveEmptyEntries))
            {
                var p = kv.Split('=', 2);

                if (p.Length != 2)
                    continue;

                var key = p[0].Trim();
                var val = p[1].Trim();

                if (key.Equals(
                        "rack",
                        StringComparison.OrdinalIgnoreCase) && int.TryParse(val, out var r))
                {
                    rack = r;
                }
                else if (key.Equals(
                             "slot",
                             StringComparison.OrdinalIgnoreCase) && int.TryParse(val, out var sl))
                {
                    slot = sl;
                }
                else if (key.Equals(
                             "backupHost",
                             StringComparison.OrdinalIgnoreCase) ||
                         key.Equals(
                             "backup",
                             StringComparison.OrdinalIgnoreCase) ||
                         key.Equals(
                             "standbyHost",
                             StringComparison.OrdinalIgnoreCase) ||
                         key.Equals(
                             "redundantHost",
                             StringComparison.OrdinalIgnoreCase))
                {
                    backupHost = val;
                }
                else if (key.Equals(
                             "backupRack",
                             StringComparison.OrdinalIgnoreCase) && int.TryParse(val, out var br))
                {
                    backupRack = br;
                }
                else if (key.Equals(
                             "backupSlot",
                             StringComparison.OrdinalIgnoreCase) && int.TryParse(val, out var bsl))
                {
                    backupSlot = bsl;
                }
            }
        }
        else if (s.Count(c => c == ':') == 2)
        {
            var p = s.Split(':');

            host = p[0];

            int.TryParse(p[1], out rack);
            int.TryParse(p[2], out slot);
        }

        // Support comma-separated host syntax: "192.168.0.1,192.168.0.2"
        if (host.Contains(','))
        {
            var parts = host.Split(',', 2, StringSplitOptions.RemoveEmptyEntries);
            host = parts[0].Trim();
            if (parts.Length > 1 && string.IsNullOrWhiteSpace(backupHost))
            {
                backupHost = parts[1].Trim();
                backupRack = rack;
                backupSlot = slot;
            }
        }

        if (string.IsNullOrWhiteSpace(host))
            throw new FormatException(
                $"Invalid S7 endpoint '{endpointUrl}'.");

        if (rack is < 0 or > 7 || slot is < 0 or > 31)
            throw new FormatException($"S7 rack ({rack}) must be 0..7 and slot ({slot}) must be 0..31 in '{endpointUrl}'.");
        if (!string.IsNullOrWhiteSpace(backupHost) && (backupRack is < 0 or > 7 || backupSlot is < 0 or > 31))
            throw new FormatException($"S7 backupRack ({backupRack}) must be 0..7 and backupSlot ({backupSlot}) must be 0..31 in '{endpointUrl}'.");

        return new S7EndpointConfig(host, rack, slot, backupHost, backupRack, backupSlot);
    }

    public override Task ConnectAsync(CancellationToken ct)
    {
        ThrowIfDisposed();

        ct.ThrowIfCancellationRequested();

        SetStatus(DeviceStatus.Connecting);

        int result;

        lock (_ioLock)
        {
            // Always make sure the client is disconnected before a fresh connect.
            try
            {
                if (_client.Connected)
                    _client.Disconnect();
            }
            catch
            {
                // Best effort.
            }

            // Attempt primary CPU host first (universal OP / PG connection fallback)
            _activeHost = _host;
            _activeRack = _rack;
            _activeSlot = _slot;
            result = ConnectCpu(_activeHost, _activeRack, _activeSlot);

            // Redundant PLC automatic failover: if primary fails, attempt standby/backup CPU
            if (result != 0 && !string.IsNullOrWhiteSpace(_backupHost))
            {
                _log.LogWarning(
                    "S7 primary CPU host {PrimaryHost} unreachable (Error={Error}). Attempting failover to redundant standby CPU {BackupHost} (Rack={Rack}, Slot={Slot})...",
                    _host,
                    GetErrorText(result),
                    _backupHost,
                    _backupRack,
                    _backupSlot);

                _activeHost = _backupHost;
                _activeRack = _backupRack;
                _activeSlot = _backupSlot;

                result = ConnectCpu(_activeHost, _activeRack, _activeSlot);
            }
        }

        if (result != 0)
        {
            SetStatus(DeviceStatus.Faulted);

            var error = GetErrorText(result);

            _log.LogError(
                "{Event} ServerId={ServerId} Host={Host} Rack={Rack} Slot={Slot} Error={Error}",
                DiagnosticEvents.S7ReadFailure,
                ServerId,
                _activeHost,
                _activeRack,
                _activeSlot,
                error);

            throw new InvalidOperationException(
                $"S7 connect to {_activeHost} " +
                $"(rack {_activeRack}, slot {_activeSlot}) failed: {error}");
        }

        Interlocked.Exchange(
            ref _consecutiveFailures,
            0);

        SetStatus(DeviceStatus.Online);

        _log.LogInformation(
            "{Event} ServerId={ServerId} Host={Host} Rack={Rack} Slot={Slot} IsRedundantStandby={IsStandby}",
            DiagnosticEvents.S7Connected,
            ServerId,
            _activeHost,
            _activeRack,
            _activeSlot,
            _activeHost == _backupHost);

        return Task.CompletedTask;
    }

    public override Task SubscribeAsync(
        IReadOnlyCollection<MonitoredTag> tags,
        CancellationToken ct)
    {
        ThrowIfDisposed();

        StopTimers();

        _addr.Clear();

        foreach (var tag in tags)
        {
            try
            {
                _addr[tag.TagName] =
                    S7Address.Parse(
                        tag.NodeId,
                        tag.DataType);
            }
            catch (Exception ex)
            {
                _log.LogError(
                    ex,
                    "S7 tag {Tag} has invalid NodeId '{NodeId}' " +
                    "and will be excluded from polling.",
                    tag.TagName,
                    tag.NodeId);
            }
        }

        var validTags = tags
            .Where(t => _addr.ContainsKey(t.TagName))
            .ToList();

        foreach (var group in validTags.GroupBy(
                     t => Math.Max(100, t.SamplingIntervalMs)))
        {
            var period = group.Key;
            var members = group.ToArray();

            var timer = new Timer(
                _ =>
                {
                    RunReadCycle(members, period);
                },
                null,
                50,
                period);

            lock (_ioLock)
            {
                _timers.Add(timer);
            }
        }

        _log.LogInformation(
            "S7 polling {Count} valid tags on {Server}",
            validTags.Count,
            ServerId);

        return Task.CompletedTask;
    }

    private void RunReadCycle(
        MonitoredTag[] members,
        int period)
    {
        if (Volatile.Read(ref _disposed) != 0)
            return;

        if (Status != DeviceStatus.Online)
            return;

        // Timer can overlap when a read takes longer than its period.
        if (Interlocked.Exchange(
                ref _readCycleRunning,
                1) != 0)
        {
            return;
        }

        try
        {
            _log.LogDebug(
                "{Event} ServerId={ServerId} NumberOfTags={NumberOfTags} PeriodMs={Period}",
                DiagnosticEvents.S7ReadStart,
                ServerId,
                members.Length,
                period);

            var diagnostics =
                _plcDiagnosticsEnabled?.Invoke() ?? false;

            foreach (var tag in members)
            {
                if (Status != DeviceStatus.Online)
                    break;

                try
                {
                    var reading = ReadOne(tag);

                    if (reading.Quality != Quality.Good)
                    {
                        _log.LogWarning(
                            "{Event} ServerId={ServerId} Tag={Tag} NodeId={NodeId} Quality={Quality} Status={Status}",
                            DiagnosticEvents.S7ReadFailure,
                            ServerId,
                            tag.TagName,
                            tag.NodeId,
                            reading.Quality,
                            reading.Status);
                    }
                    else if (diagnostics)
                    {
                        _log.LogInformation(
                            "{Event} ServerId={ServerId} Tag={Tag} NodeId={NodeId} Value={Value} Quality={Quality}",
                            DiagnosticEvents.S7ValueReceived,
                            ServerId,
                            tag.TagName,
                            tag.NodeId,
                            reading.Value,
                            reading.Quality);
                    }

                    Emit(reading);
                }
                catch (Exception ex)
                {
                    _log.LogWarning(
                        ex,
                        "{Event} ServerId={ServerId} Tag={Tag} NodeId={NodeId} Exception={Exception}",
                        DiagnosticEvents.S7ReadFailure,
                        ServerId,
                        tag.TagName,
                        tag.NodeId,
                        ex.Message);
                }
            }
        }
        finally
        {
            Volatile.Write(
                ref _readCycleRunning,
                0);
        }
    }

    public override Task<IReadOnlyList<TagReading>> ReadAsync(
        IReadOnlyCollection<MonitoredTag> tags,
        CancellationToken ct)
    {
        ThrowIfDisposed();

        var list = new List<TagReading>(tags.Count);

        foreach (var tag in tags)
        {
            ct.ThrowIfCancellationRequested();

            if (Volatile.Read(ref _disposed) != 0 || Status == DeviceStatus.Faulted)
            {
                list.Add(new TagReading
                {
                    Machine = tag.DeviceId,
                    ServerId = ServerId,
                    DeviceId = tag.DeviceId,
                    TagName = tag.TagName,
                    Value = null,
                    Quality = Quality.Bad,
                    SourceTimestamp = DateTimeOffset.UtcNow,
                    ServerTimestamp = DateTimeOffset.UtcNow,
                    Status = Volatile.Read(ref _disposed) != 0 ? "S7:Disposed" : "S7:Faulted",
                    DataType = tag.DataType
                });
                continue;
            }

            try
            {
                _addr[tag.TagName] =
                    S7Address.Parse(
                        tag.NodeId,
                        tag.DataType);

                list.Add(ReadOne(tag));
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (Exception ex)
            {
                _log.LogWarning(
                    ex,
                    "{Event} ServerId={ServerId} Tag={Tag} NodeId={NodeId} Exception={Exception}",
                    DiagnosticEvents.S7ReadFailure,
                    ServerId,
                    tag.TagName,
                    tag.NodeId,
                    ex.Message);
            }
        }

        return Task.FromResult<
            IReadOnlyList<TagReading>>(list);
    }

    private int ConnectCpu(string host, int rack, int slot)
    {
        // Universal Siemens multi-CPU compatibility:
        // Try OP connection first (0x02 - HMI / Operator Panel).
        // On S7-1200 / S7-1200 G2 / S7-1500, OP uses dedicated HMI connection resources,
        // avoiding exhaustion of the single default PG programming port.
        try { if (_client.Connected) _client.Disconnect(); } catch { }
        _client.SetConnectionType(0x02);
        int res = _client.ConnectTo(host, rack, slot);
        if (res == 0) return 0;

        // Fall back to PG connection (0x01 - Programming / Engineering tool)
        // Standard for S7-300 / S7-400 CPUs or when OP connection is restricted.
        try { if (_client.Connected) _client.Disconnect(); } catch { }
        _client.SetConnectionType(0x01);
        return _client.ConnectTo(host, rack, slot);
    }

    private TagReading ReadOne(MonitoredTag tag)
    {
        ThrowIfDisposed();

        if (!_addr.TryGetValue(
                tag.TagName,
                out var address))
        {
            address = S7Address.Parse(
                tag.NodeId,
                tag.DataType);

            _addr[tag.TagName] = address;
        }

        // Universal S7 String auto-adaptation:
        // When reading an S7 STRING with default length (>=256 bytes), reading past the DB
        // boundary or exceeding PDU limits causes error 262144 (ISO: Invalid Buffer passed to Send/Receive)
        // on S7-1200 / S7-1200 G2 / S7-1500 CPUs.
        // We first probe the 2-byte S7 header [maxLen, curLen]. If valid, adapt ByteCount to maxLen + 2.
        if (address.DataType == TagDataType.String && address.ByteCount >= S7Address.DefaultStringMax + 2)
        {
            byte[] hdr = new byte[2];
            int probeRes;
            lock (_ioLock)
            {
                probeRes = _client.Connected
                    ? ReadAreaSafe(address.Area, address.DbNumber, address.StartByte, 2, hdr)
                    : -1;
            }
            if (probeRes == 0 && hdr[0] > 0 && hdr[0] <= 254)
            {
                address = address with { ByteCount = hdr[0] + 2 };
                _addr[tag.TagName] = address;
            }
        }

        var buffer =
            new byte[Math.Max(1, address.ByteCount)];

        int result;

        lock (_ioLock)
        {
            if (!_client.Connected)
            {
                result = -1;
            }
            else
            {
                result = ReadAreaSafe(
                    address.Area,
                    address.DbNumber,
                    address.StartByte,
                    address.ByteCount,
                    buffer);
            }
        }

        if (result != 0)
        {
            return HandleReadFailure(
                tag,
                result);
        }

        Interlocked.Exchange(
            ref _consecutiveFailures,
            0);

        if (Status != DeviceStatus.Online)
            SetStatus(DeviceStatus.Online);

        object? value;

        try
        {
            value = Decode(
                address,
                buffer);
        }
        catch (Exception ex)
        {
            _log.LogError(
                ex,
                "S7 Decode failed. Server={ServerId} Tag={Tag} NodeId={NodeId}",
                ServerId,
                tag.TagName,
                tag.NodeId);

            return new TagReading
            {
                Machine = tag.DeviceId,
                ServerId = ServerId,
                DeviceId = tag.DeviceId,
                TagName = tag.TagName,
                Value = null,
                Quality = Quality.Bad,
                SourceTimestamp = DateTimeOffset.UtcNow,
                ServerTimestamp = DateTimeOffset.UtcNow,
                Status = "S7:DecodeError",
                DataType = tag.DataType
            };
        }

        return new TagReading
        {
            Machine = tag.DeviceId,
            ServerId = ServerId,
            DeviceId = tag.DeviceId,
            TagName = tag.TagName,
            Value = value,
            Quality = Quality.Good,
            SourceTimestamp = DateTimeOffset.UtcNow,
            ServerTimestamp = DateTimeOffset.UtcNow,
            Status = "S7:Good",
            DataType = tag.DataType
        };
    }

    private TagReading HandleReadFailure(
        MonitoredTag tag,
        int result)
    {
        var error = GetErrorText(result);

        // Check whether this failure is a transport-level disconnection or a tag/address-level error.
        // Transport-level errors: client is disconnected, TCP timeout, reset, or not connected.
        // Address/data errors (such as bad DB number, out-of-range address, invalid buffer size)
        // mean the PLC is responding, but this specific tag is misconfigured or out of range.
        bool isTransportFailure = result == -1 
            || !_client.Connected 
            || result == Sharp7.S7Consts.errTCPConnectionTimeout 
            || result == Sharp7.S7Consts.errTCPConnectionFailed 
            || result == Sharp7.S7Consts.errTCPConnectionReset 
            || result == Sharp7.S7Consts.errTCPNotConnected;

        if (isTransportFailure)
        {
            var failures = Interlocked.Increment(ref _consecutiveFailures);
            _log.LogWarning(
                "S7 transport read failed. Server={ServerId}, Tag={Tag}, Result={Result}, Failures={Failures}, Error={Error}",
                ServerId,
                tag.TagName,
                result,
                failures,
                error);

            if (failures >= FailureThreshold && Status != DeviceStatus.Faulted)
            {
                _log.LogError(
                    "S7 communication LOST for {ServerId}. Failures={Failures}. Automatic reconnect will be triggered.",
                    ServerId,
                    failures);

                // Stop this provider's polling.
                StopTimers();

                SetStatus(DeviceStatus.Faulted);
            }
        }
        else
        {
            _log.LogWarning(
                "S7 tag read failed. Server={ServerId}, Tag={Tag}, Result={Result}, Error={Error}",
                ServerId,
                tag.TagName,
                result,
                error);
        }

        return new TagReading
        {
            Machine = tag.DeviceId,
            ServerId = ServerId,
            DeviceId = tag.DeviceId,
            TagName = tag.TagName,
            Value = null,
            Quality = Quality.Bad,
            SourceTimestamp = DateTimeOffset.UtcNow,
            ServerTimestamp = DateTimeOffset.UtcNow,
            Status = $"S7:{error}",
            DataType = tag.DataType
        };
    }

    private static object Decode(
        S7Address address,
        byte[] buffer)
    {
        return address.DataType switch
        {
            TagDataType.Bool =>
                Sharp7.S7.GetBitAt(
                    buffer,
                    0,
                    address.Bit),

            TagDataType.Int =>
                Sharp7.S7.GetIntAt(
                    buffer,
                    0),

            TagDataType.Long =>
                Sharp7.S7.GetDIntAt(
                    buffer,
                    0),

            TagDataType.Float =>
                Sharp7.S7.GetRealAt(
                    buffer,
                    0),

            TagDataType.Double =>
                Sharp7.S7.GetLRealAt(
                    buffer,
                    0),

            TagDataType.String =>
                Sharp7.S7.GetStringAt(
                    buffer,
                    0),

            _ => address.ByteCount switch
            {
                1 => buffer[0],

                2 =>
                    Sharp7.S7.GetIntAt(
                        buffer,
                        0),

                4 =>
                    Sharp7.S7.GetDIntAt(
                        buffer,
                        0),

                _ =>
                    BitConverter.ToString(buffer)
            }
        };
    }

    public override Task WriteAsync(
        string nodeId,
        object? value,
        CancellationToken ct)
    {
        ThrowIfDisposed();

        ct.ThrowIfCancellationRequested();

        var address =
            _addr.TryGetValue(
                nodeId,
                out var known)
                ? known
                : S7Address.Parse(
                    nodeId,
                    InferType(value));

        var buffer =
            new byte[Math.Max(1, address.ByteCount)];

        switch (address.DataType)
        {
            case TagDataType.Bool:
                Sharp7.S7.SetBitAt(
                    buffer,
                    0,
                    address.Bit,
                    Convert.ToBoolean(value));
                break;

            case TagDataType.Int:
                Sharp7.S7.SetIntAt(
                    buffer,
                    0,
                    Convert.ToInt16(value));
                break;

            case TagDataType.Long:
                Sharp7.S7.SetDIntAt(
                    buffer,
                    0,
                    Convert.ToInt32(value));
                break;

            case TagDataType.Float:
                Sharp7.S7.SetRealAt(
                    buffer,
                    0,
                    Convert.ToSingle(value));
                break;

            case TagDataType.Double:
                Sharp7.S7.SetLRealAt(
                    buffer,
                    0,
                    Convert.ToDouble(value));
                break;

            case TagDataType.String:
                Sharp7.S7.SetStringAt(
                    buffer,
                    0,
                    Math.Max(1, address.ByteCount - 2),
                    Convert.ToString(value) ?? string.Empty);
                break;

            default:
                buffer[0] =
                    Convert.ToByte(value);
                break;
        }

        int result;

        lock (_ioLock)
        {
            if (!_client.Connected)
            {
                throw new InvalidOperationException(
                    $"S7 server '{ServerId}' is not connected.");
            }

            result = WriteAreaSafe(
                address.Area,
                address.DbNumber,
                address.StartByte,
                address.ByteCount,
                buffer);
        }

        if (result != 0)
        {
            throw new InvalidOperationException(
                $"S7 write to '{nodeId}' failed: " +
                GetErrorText(result));
        }

        return Task.CompletedTask;
    }

    private static TagDataType InferType(
        object? value)
    {
        return value switch
        {
            bool => TagDataType.Bool,
            short or int => TagDataType.Int,
            long => TagDataType.Long,
            float => TagDataType.Float,
            double => TagDataType.Double,
            string => TagDataType.String,
            _ => TagDataType.Int
        };
    }

    public override Task<bool> PingAsync(
        CancellationToken ct)
    {
        if (Volatile.Read(ref _disposed) != 0)
            return Task.FromResult(false);

        ct.ThrowIfCancellationRequested();

        lock (_ioLock)
        {
            return Task.FromResult(
                _client.Connected);
        }
    }

    public override Task DisconnectAsync(
        CancellationToken ct)
    {
        if (Interlocked.Exchange(
                ref _disposed,
                1) != 0)
        {
            return Task.CompletedTask;
        }

        StopTimers();

        lock (_ioLock)
        {
            try
            {
                if (_client.Connected)
                    _client.Disconnect();
            }
            catch (Exception ex)
            {
                _log.LogWarning(
                    ex,
                    "Error disconnecting S7 server {ServerId}.",
                    ServerId);
            }
        }

        Interlocked.Exchange(
            ref _consecutiveFailures,
            0);

        SetStatus(DeviceStatus.Offline);

        _log.LogInformation(
            "{Event} ServerId={ServerId}",
            DiagnosticEvents.S7Disconnected,
            ServerId);

        return Task.CompletedTask;
    }

    private void StopTimers()
    {
        Timer[] timers;

        lock (_ioLock)
        {
            timers = _timers.ToArray();
            _timers.Clear();
        }

        foreach (var timer in timers)
        {
            try
            {
                timer.Dispose();
            }
            catch
            {
                // Best effort.
            }
        }
    }

    private int ReadAreaSafe(int area, int dbNumber, int startByte, int byteCount, byte[] buffer)
    {
        // S7 read PDU overhead is 18 bytes.
        // S7-1200 / S7-300 CPUs negotiate a 240-byte PDU limit, allowing ~222 data bytes per read request.
        // If byteCount exceeds maxChunk (or if default string 256 bytes is requested),
        // Sharp7 sends a request exceeding the PLC PDU and the PLC rejects it with error 262144 (ISO: Invalid Buffer).
        // Chunking the read across multiple PDUs prevents this error.
        int pdu = _client.PduSizeNegotiated;
        int maxChunk = pdu > 32 ? pdu - 24 : 200;
        if (maxChunk <= 0) maxChunk = 200;

        if (byteCount <= maxChunk)
        {
            return _client.ReadArea(area, dbNumber, startByte, byteCount, (int)Sharp7.S7WordLength.Byte, buffer);
        }

        int bytesRemaining = byteCount;
        int currentOffset = 0;

        while (bytesRemaining > 0)
        {
            int toRead = Math.Min(bytesRemaining, maxChunk);
            byte[] chunk = new byte[toRead];
            int res = _client.ReadArea(area, dbNumber, startByte + currentOffset, toRead, (int)Sharp7.S7WordLength.Byte, chunk);
            if (res != 0)
                return res;

            Buffer.BlockCopy(chunk, 0, buffer, currentOffset, toRead);
            currentOffset += toRead;
            bytesRemaining -= toRead;
        }

        return 0;
    }

    private int WriteAreaSafe(int area, int dbNumber, int startByte, int byteCount, byte[] buffer)
    {
        // S7 write PDU overhead is 28 bytes.
        int pdu = _client.PduSizeNegotiated;
        int maxChunk = pdu > 36 ? pdu - 28 : 200;
        if (maxChunk <= 0) maxChunk = 200;

        if (byteCount <= maxChunk)
        {
            return _client.WriteArea(area, dbNumber, startByte, byteCount, (int)Sharp7.S7WordLength.Byte, buffer);
        }

        int bytesRemaining = byteCount;
        int currentOffset = 0;

        while (bytesRemaining > 0)
        {
            int toWrite = Math.Min(bytesRemaining, maxChunk);
            byte[] chunk = new byte[toWrite];
            Buffer.BlockCopy(buffer, currentOffset, chunk, 0, toWrite);
            int res = _client.WriteArea(area, dbNumber, startByte + currentOffset, toWrite, (int)Sharp7.S7WordLength.Byte, chunk);
            if (res != 0)
                return res;

            currentOffset += toWrite;
            bytesRemaining -= toWrite;
        }

        return 0;
    }

    private string GetErrorText(int result)
    {
        if (result == -1)
            return "S7 client is disconnected.";

        try
        {
            return _client.ErrorText(result);
        }
        catch
        {
            return $"S7 error {result}";
        }
    }

    private void ThrowIfDisposed()
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            throw new ObjectDisposedException(
                nameof(S7Provider));
        }
    }

    public override async ValueTask DisposeAsync()
    {
        await DisconnectAsync(
            CancellationToken.None);
    }
}