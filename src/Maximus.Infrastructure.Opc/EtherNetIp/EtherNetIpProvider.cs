using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net.Sockets;
using Maximus.Core.Abstractions;
using Maximus.Core.Domain;
using Maximus.Core.Enums;
using Maximus.Infrastructure.Opc.Providers;
using Microsoft.Extensions.Logging;

namespace Maximus.Infrastructure.Opc.EtherNetIp;

/// <summary>
/// Enterprise EtherNet/IP (CIP) provider over TCP port 44818 with:
/// - CIP MultipleServicePacket (0x0A) batch reads + automatic downgrade to single-tag reads if unsupported
/// - Primary / Backup endpoint failover &amp; automatic session re-registration
/// - Multi-hop backplane/Ethernet routing &amp; CIP Read-Modify-Write (0x4E) bit writes
/// </summary>
public sealed class EtherNetIpProvider : PollingOpcProviderBase
{
    public override OpcProtocol Protocol => OpcProtocol.EtherNetIp;
    protected override bool IsTransportHealthy => _tcp?.Connected == true && _stream != null && _sessionHandle != 0;

    private readonly IReadOnlyList<EndpointParser.HostPort> _targets;
    private readonly byte[]? _routePath;
    private readonly int _timeoutMs;
    private readonly int _maxBatchSize;
    private readonly bool _readOnly;
    private readonly SemaphoreSlim _ioGate = new(1, 1);
    private readonly ConcurrentDictionary<string, CipCodec.EipTagTarget> _targetsCache = new(StringComparer.OrdinalIgnoreCase);

    private TcpClient? _tcp;
    private NetworkStream? _stream;
    private uint _sessionHandle;
    private int _activeIdx;
    private volatile bool _multiServiceSupported = true;

    public EtherNetIpProvider(string serverId, string endpointUrl, ILogger log)
        : base(serverId, log)
    {
        var ep = EndpointParser.Parse(endpointUrl, "eip", 44818);
        if (ep.FailoverEndpoints.Count == 0)
            throw new FormatException($"EtherNet/IP endpoint '{endpointUrl}' requires a host IP/hostname.");

        _targets = ep.FailoverEndpoints;
        _timeoutMs = EndpointParser.GetInt(ep.Query, "timeoutMs", 4000);
        _maxBatchSize = Math.Clamp(EndpointParser.GetInt(ep.Query, "batchSize", 20), 1, 64);
        _readOnly = EndpointParser.GetBool(ep.Query, "readOnly", false);

        bool direct = EndpointParser.GetBool(ep.Query, "direct", false);
        bool disableMulti = EndpointParser.GetBool(ep.Query, "noBatch", false);
        if (disableMulti) _multiServiceSupported = false;

        if (direct)
        {
            _routePath = null;
        }
        else if (ep.Query.TryGetValue("path", out var pathStr) && !string.IsNullOrWhiteSpace(pathStr))
        {
            _routePath = CipCodec.BuildRoutePath(pathStr);
        }
        else
        {
            int slot = EndpointParser.GetInt(ep.Query, "slot", 0);
            _routePath = new byte[] { 0x01, (byte)slot };
        }
    }

    public override async Task ConnectAsync(CancellationToken ct)
    {
        SetStatus(DeviceStatus.Connecting);
        await _ioGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await CloseSessionLockedAsync().ConfigureAwait(false);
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
                    var stream = tcp.GetStream();

                    var reg = CipCodec.BuildRegisterSessionPacket();
                    await stream.WriteAsync(reg, cts.Token).ConfigureAwait(false);
                    await stream.FlushAsync(cts.Token).ConfigureAwait(false);

                    var (cmd, session, status, _) = await ReadEncapFrameAsync(stream, cts.Token).ConfigureAwait(false);
                    if (cmd != CipCodec.CmdRegisterSession || status != 0 || session == 0)
                        throw new IOException($"EtherNet/IP RegisterSession rejected (cmd=0x{cmd:X4}, status=0x{status:X8}).");

                    _tcp = tcp;
                    _stream = stream;
                    _sessionHandle = session;
                    _activeIdx = idx;
                    ResetFailureCounter();
                    SetStatus(DeviceStatus.Online);
                    Log.LogInformation("EtherNet/IP connected to {Host}:{Port} (Session=0x{Session:X8}) on {ServerId}",
                        target.Host, target.Port, _sessionHandle, ServerId);
                    return;
                }
                catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
                {
                    lastEx = ex;
                }
            }

            SetStatus(DeviceStatus.Faulted);
            throw new IOException($"EtherNet/IP connect failed across {_targets.Count} endpoint(s): {lastEx?.Message}", lastEx);
        }
        finally { _ioGate.Release(); }
    }

    public override async Task DisconnectAsync(CancellationToken ct)
    {
        StopTimers();
        await _ioGate.WaitAsync(CancellationToken.None).ConfigureAwait(false);
        try { await CloseSessionLockedAsync().ConfigureAwait(false); }
        finally { _ioGate.Release(); }
        SetStatus(DeviceStatus.Offline);
    }

    public override Task SubscribeAsync(IReadOnlyCollection<MonitoredTag> tags, CancellationToken ct)
    {
        _targetsCache.Clear();
        foreach (var t in tags)
            _targetsCache[t.NodeId] = CipCodec.ParseTarget(t.NodeId, t.DataType);
        return base.SubscribeAsync(tags, ct);
    }

    public override async Task<IReadOnlyList<TagReading>> ReadAsync(IReadOnlyCollection<MonitoredTag> tags, CancellationToken ct)
    {
        if (!IsTransportHealthy)
            await ConnectAsync(ct).ConfigureAwait(false);

        var results = new List<TagReading>(tags.Count);
        var valid = new List<(MonitoredTag Tag, CipCodec.EipTagTarget Target, byte[] Req)>(tags.Count);

        foreach (var tag in tags)
        {
            try
            {
                var target = _targetsCache.GetOrAdd(tag.NodeId, n => CipCodec.ParseTarget(n, tag.DataType));
                valid.Add((tag, target, CipCodec.BuildReadRequest(target)));
            }
            catch (Exception ex)
            {
                Log.LogWarning(ex, "EtherNet/IP invalid tag address {NodeId}: {Message}", tag.NodeId, ex.Message);
                results.Add(CreateReading(tag, null, Quality.Bad, "ADDR_ERR"));
            }
        }

        if (_multiServiceSupported && valid.Count > 1)
        {
            int idx = 0;
            while (idx < valid.Count && _multiServiceSupported)
            {
                ct.ThrowIfCancellationRequested();
                var chunk = TakeCipPacketChunk(valid, ref idx, _maxBatchSize, maxPayloadBytes: 420);
                if (chunk.Count == 1)
                {
                    await ReadSingleIntoAsync(chunk[0].Tag, chunk[0].Target, chunk[0].Req, results, ct).ConfigureAwait(false);
                    continue;
                }

                try
                {
                    var multiReq = CipCodec.BuildMultipleServicePacket(chunk.Select(c => c.Req).ToList());
                    var multiResp = await SendCipAsync(multiReq, ct).ConfigureAwait(false);
                    var replies = CipCodec.SplitMultipleServiceResponse(multiResp);

                    for (int i = 0; i < chunk.Count; i++)
                    {
                        var item = chunk[i];
                        try
                        {
                            var val = CipCodec.DecodeReadResponse(replies[i], item.Target, item.Tag.DataType);
                            results.Add(CreateReading(item.Tag, val, Quality.Good));
                        }
                        catch (Exception itemEx)
                        {
                            Log.LogWarning(itemEx, "EtherNet/IP batch item failed for {Tag}: {Message}", item.Tag.TagName, itemEx.Message);
                            results.Add(CreateReading(item.Tag, null, Quality.Bad, "ERR"));
                        }
                    }
                }
                catch (CipException cex) when (cex.GeneralStatus is 0x08 or 0x11) // 0x08=Service Unsupported, 0x11=Reply Too Large
                {
                    if (cex.GeneralStatus == 0x08)
                        _multiServiceSupported = false;
                    Log.LogInformation("CIP MultipleServicePacket (0x0A) returned 0x{Status:X2} on {ServerId}; falling back to single-tag reads for chunk.",
                        cex.GeneralStatus, ServerId);
                    foreach (var item in chunk)
                        await ReadSingleIntoAsync(item.Tag, item.Target, item.Req, results, ct).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    Log.LogWarning(ex, "EtherNet/IP batch read failed on {ServerId}: {Message}; retrying chunk per-tag.", ServerId, ex.Message);
                    foreach (var item in chunk)
                        await ReadSingleIntoAsync(item.Tag, item.Target, item.Req, results, ct).ConfigureAwait(false);
                }
            }

            if (_multiServiceSupported || idx >= valid.Count)
                return results;

            // Remainder after fallback
            for (int r = idx; r < valid.Count; r++)
                await ReadSingleIntoAsync(valid[r].Tag, valid[r].Target, valid[r].Req, results, ct).ConfigureAwait(false);
            return results;
        }

        foreach (var item in valid)
        {
            ct.ThrowIfCancellationRequested();
            await ReadSingleIntoAsync(item.Tag, item.Target, item.Req, results, ct).ConfigureAwait(false);
        }
        return results;
    }

    private static List<(MonitoredTag Tag, CipCodec.EipTagTarget Target, byte[] Req)> TakeCipPacketChunk(
        List<(MonitoredTag Tag, CipCodec.EipTagTarget Target, byte[] Req)> items,
        ref int idx,
        int maxCount,
        int maxPayloadBytes)
    {
        var chunk = new List<(MonitoredTag, CipCodec.EipTagTarget, byte[])>();
        int bytes = 8;
        while (idx < items.Count && chunk.Count < maxCount)
        {
            int nextSize = items[idx].Req.Length + 2;
            if (chunk.Count > 0 && bytes + nextSize > maxPayloadBytes)
                break;
            chunk.Add(items[idx++]);
            bytes += nextSize;
        }
        return chunk;
    }

    private async Task ReadSingleIntoAsync(MonitoredTag tag, CipCodec.EipTagTarget target, byte[] req, List<TagReading> results, CancellationToken ct)
    {
        try
        {
            var cipResp = await SendCipAsync(req, ct).ConfigureAwait(false);
            var val = CipCodec.DecodeReadResponse(cipResp, target, tag.DataType);
            results.Add(CreateReading(tag, val, Quality.Good));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Log.LogWarning(ex, "EtherNet/IP read failed for {Tag} ({NodeId}): {Message}",
                tag.TagName, tag.NodeId, ex.Message);
            results.Add(CreateReading(tag, null, Quality.Bad, "ERR"));
        }
    }

    public override async Task WriteAsync(string nodeId, object? value, CancellationToken ct)
    {
        if (_readOnly)
            throw new UnauthorizedAccessException($"EtherNet/IP endpoint '{ServerId}' is configured as read-only.");
        if (!IsTransportHealthy)
            await ConnectAsync(ct).ConfigureAwait(false);

        var dt = value switch
        {
            bool => TagDataType.Bool,
            float => TagDataType.Float,
            double => TagDataType.Double,
            long => TagDataType.Long,
            string => TagDataType.String,
            _ => TagDataType.Int
        };
        var target = _targetsCache.GetOrAdd(nodeId, n => CipCodec.ParseTarget(n, dt));
        var req = CipCodec.BuildWriteRequest(target, value, dt);
        var cipResp = await SendCipAsync(req, ct).ConfigureAwait(false);
        CipCodec.ValidateWriteResponse(cipResp);
    }

    public override async Task<bool> PingAsync(CancellationToken ct)
    {
        await _ioGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (_stream == null || _tcp?.Connected != true || _sessionHandle == 0)
                return false;

            var pkt = CipCodec.BuildEncapPacket(CipCodec.CmdListIdentity, 0, ReadOnlySpan<byte>.Empty);
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(_timeoutMs);
            await _stream.WriteAsync(pkt, cts.Token).ConfigureAwait(false);
            await _stream.FlushAsync(cts.Token).ConfigureAwait(false);
            var (cmd, _, status, _) = await ReadEncapFrameAsync(_stream, cts.Token).ConfigureAwait(false);
            return cmd == CipCodec.CmdListIdentity && status == 0;
        }
        catch { return false; }
        finally { _ioGate.Release(); }
    }

    private async Task<byte[]> SendCipAsync(byte[] cipRequest, CancellationToken ct)
    {
        await _ioGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (_stream == null || _tcp?.Connected != true || _sessionHandle == 0)
                throw new IOException("EtherNet/IP session is not connected.");

            var encap = CipCodec.BuildSendRrDataPacket(_sessionHandle, cipRequest, _routePath);
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(_timeoutMs);

            await _stream.WriteAsync(encap, cts.Token).ConfigureAwait(false);
            await _stream.FlushAsync(cts.Token).ConfigureAwait(false);

            var (cmd, _, status, data) = await ReadEncapFrameAsync(_stream, cts.Token).ConfigureAwait(false);
            if (cmd != CipCodec.CmdSendRrData || status != 0)
                throw new IOException($"EtherNet/IP SendRRData error (cmd=0x{cmd:X4}, status=0x{status:X8}).");

            return CipCodec.ExtractSendRrDataCipPayload(data);
        }
        catch (CipException)
        {
            throw; // Logical CIP error (e.g. tag missing / service unsupported) keeps TCP session alive
        }
        catch
        {
            await CloseSessionLockedAsync().ConfigureAwait(false);
            if (_targets.Count > 1)
                _activeIdx = (_activeIdx + 1) % _targets.Count;
            throw;
        }
        finally { _ioGate.Release(); }
    }

    private static async Task<(ushort Cmd, uint Session, uint Status, byte[] Data)> ReadEncapFrameAsync(NetworkStream stream, CancellationToken ct)
    {
        var hdr = new byte[24];
        await stream.ReadExactlyAsync(hdr, ct).ConfigureAwait(false);
        ushort cmd = BinaryPrimitives.ReadUInt16LittleEndian(hdr.AsSpan(0, 2));
        ushort len = BinaryPrimitives.ReadUInt16LittleEndian(hdr.AsSpan(2, 2));
        uint session = BinaryPrimitives.ReadUInt32LittleEndian(hdr.AsSpan(4, 4));
        uint status = BinaryPrimitives.ReadUInt32LittleEndian(hdr.AsSpan(8, 4));

        var data = len > 0 ? new byte[len] : Array.Empty<byte>();
        if (len > 0)
            await stream.ReadExactlyAsync(data, ct).ConfigureAwait(false);

        return (cmd, session, status, data);
    }

    private async Task CloseSessionLockedAsync()
    {
        if (_stream != null && _sessionHandle != 0 && _tcp?.Connected == true)
        {
            try
            {
                var unreg = CipCodec.BuildEncapPacket(CipCodec.CmdUnregisterSession, _sessionHandle, ReadOnlySpan<byte>.Empty);
                using var cts = new CancellationTokenSource(400);
                await _stream.WriteAsync(unreg, cts.Token).ConfigureAwait(false);
            }
            catch { }
        }
        try { _stream?.Dispose(); } catch { }
        try { _tcp?.Dispose(); } catch { }
        _stream = null;
        _tcp = null;
        _sessionHandle = 0;
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync().ConfigureAwait(false);
        _ioGate.Dispose();
    }
}
