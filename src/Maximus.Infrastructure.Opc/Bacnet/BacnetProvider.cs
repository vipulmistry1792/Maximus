using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using Maximus.Core.Abstractions;
using Maximus.Core.Domain;
using Maximus.Core.Enums;
using Maximus.Infrastructure.Opc.Providers;
using Microsoft.Extensions.Logging;

namespace Maximus.Infrastructure.Opc.Bacnet;

/// <summary>
/// Enterprise BACnet/IP (ASHRAE 135 Annex J UDP 47808) client with:
/// - ReadPropertyMultiple (0x0E) batch reads + automatic downgrade to ReadProperty (0x0C) if unsupported
/// - Primary / Backup endpoint failover &amp; exponential backoff reconnect
/// - DNET/DADR NPDU routing (MS/TP routers) &amp; BBMD Foreign Device registration renewal
/// - Strict InvokeId correlation (discards stray broadcast/IAm frames)
/// </summary>
public sealed class BacnetProvider : PollingOpcProviderBase
{
    public override OpcProtocol Protocol => OpcProtocol.Bacnet;
    protected override bool IsTransportHealthy => _udp != null;

    private readonly IReadOnlyList<EndpointParser.HostPort> _targets;
    private readonly BacnetNetworkRoute _route;
    private readonly bool _bbmd;
    private readonly ushort _bbmdTtlSec;
    private readonly int _timeoutMs;
    private readonly int _batchSize;
    private readonly bool _readOnly;
    private readonly SemaphoreSlim _ioGate = new(1, 1);
    private readonly ConcurrentDictionary<string, BacnetAddress> _addresses = new(StringComparer.OrdinalIgnoreCase);

    private UdpClient? _udp;
    private Timer? _bbmdTimer;
    private int _activeIdx;
    private int _invokeSeq;
    private volatile bool _rpmSupported = true;

    public BacnetProvider(string serverId, string endpointUrl, ILogger log)
        : base(serverId, log)
    {
        var ep = EndpointParser.Parse(endpointUrl, "bacnet", 47808);
        if (ep.FailoverEndpoints.Count == 0)
            throw new FormatException($"BACnet endpoint '{endpointUrl}' requires a target IP/hostname.");

        _targets = ep.FailoverEndpoints;
        _timeoutMs = EndpointParser.GetInt(ep.Query, "timeoutMs", 3000);
        _batchSize = Math.Clamp(EndpointParser.GetInt(ep.Query, "batchSize", 12), 1, 40);
        _readOnly = EndpointParser.GetBool(ep.Query, "readOnly", false);
        _route = BacnetNetworkRoute.Parse(ep.Query);
        _bbmd = EndpointParser.GetBool(ep.Query, "bbmd", false);
        _bbmdTtlSec = (ushort)Math.Clamp(EndpointParser.GetInt(ep.Query, "ttl", 120), 30, 3600);
        if (EndpointParser.GetBool(ep.Query, "noRpm", false))
            _rpmSupported = false;
    }

    public override async Task ConnectAsync(CancellationToken ct)
    {
        SetStatus(DeviceStatus.Connecting);
        await _ioGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            CloseUdpLocked();
            Exception? lastEx = null;

            for (int attempt = 0; attempt < _targets.Count; attempt++)
            {
                int idx = (_activeIdx + attempt) % _targets.Count;
                var target = _targets[idx];
                try
                {
                    var addrs = await Dns.GetHostAddressesAsync(target.Host, ct).ConfigureAwait(false);
                    var ip = addrs.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork) ?? addrs.First();
                    var udp = new UdpClient(new IPEndPoint(IPAddress.Any, 0));
                    udp.Client.ReceiveTimeout = _timeoutMs;
                    udp.Connect(new IPEndPoint(ip, target.Port));
                    _udp = udp;
                    _activeIdx = idx;

                    if (_bbmd)
                    {
                        await SendRegisterForeignDeviceLockedAsync(udp, ct).ConfigureAwait(false);
                        int renewMs = Math.Max(10_000, (_bbmdTtlSec * 1000) / 2);
                        _bbmdTimer = new Timer(_ => _ = RenewBbmdSafeAsync(), null, renewMs, renewMs);
                    }

                    ResetFailureCounter();
                    SetStatus(DeviceStatus.Online);
                    Log.LogInformation("BACnet/IP UDP ready for {Host}:{Port} (BBMD={Bbmd}) on {ServerId}",
                        target.Host, target.Port, _bbmd, ServerId);
                    return;
                }
                catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
                {
                    lastEx = ex;
                    CloseUdpLocked();
                }
            }

            SetStatus(DeviceStatus.Faulted);
            throw new IOException($"BACnet/IP connect failed across {_targets.Count} endpoint(s): {lastEx?.Message}", lastEx);
        }
        finally { _ioGate.Release(); }
    }

    public override async Task DisconnectAsync(CancellationToken ct)
    {
        StopTimers();
        await _ioGate.WaitAsync(CancellationToken.None).ConfigureAwait(false);
        try { CloseUdpLocked(); }
        finally { _ioGate.Release(); }
        SetStatus(DeviceStatus.Offline);
    }

    public override Task SubscribeAsync(IReadOnlyCollection<MonitoredTag> tags, CancellationToken ct)
    {
        _addresses.Clear();
        foreach (var t in tags)
            _addresses[t.NodeId] = BacnetAddress.Parse(t.NodeId);
        return base.SubscribeAsync(tags, ct);
    }

    public override async Task<IReadOnlyList<TagReading>> ReadAsync(IReadOnlyCollection<MonitoredTag> tags, CancellationToken ct)
    {
        if (_udp == null)
            await ConnectAsync(ct).ConfigureAwait(false);

        var results = new List<TagReading>(tags.Count);
        var valid = new List<(MonitoredTag Tag, BacnetAddress Addr)>(tags.Count);

        foreach (var tag in tags)
        {
            try { valid.Add((tag, _addresses.GetOrAdd(tag.NodeId, BacnetAddress.Parse))); }
            catch (Exception ex)
            {
                Log.LogWarning(ex, "BACnet/IP invalid NodeId '{NodeId}': {Message}", tag.NodeId, ex.Message);
                results.Add(CreateReading(tag, null, Quality.Bad, "ADDR_ERR"));
            }
        }

        if (_rpmSupported && valid.Count > 1)
        {
            int idx = 0;
            while (idx < valid.Count && _rpmSupported)
            {
                ct.ThrowIfCancellationRequested();
                var chunk = valid.Skip(idx).Take(_batchSize).ToList();
                idx += chunk.Count;

                if (chunk.Count == 1)
                {
                    await ReadSingleIntoAsync(chunk[0].Tag, chunk[0].Addr, results, ct).ConfigureAwait(false);
                    continue;
                }

                try
                {
                    byte invokeId = NextInvokeId();
                    var req = BacnetCodec.BuildReadPropertyMultiplePacket(invokeId, chunk.Select(c => c.Addr).ToList(), _route);
                    var resp = await ExchangeConfirmedUdpAsync(req, invokeId, ct).ConfigureAwait(false);

                    var expectedTypes = new Dictionary<(ushort, uint, uint, uint?), TagDataType>();
                    foreach (var c in chunk)
                        expectedTypes[(c.Addr.ObjectType, c.Addr.Instance, c.Addr.PropertyId, c.Addr.ArrayIndex)] = c.Tag.DataType;

                    var decoded = BacnetCodec.DecodeReadPropertyMultipleResponse(resp, invokeId, expectedTypes);
                    var byKey = new Dictionary<(ushort, uint, uint, uint?), BacnetCodec.RpmItemResult>();
                    foreach (var d in decoded)
                        byKey.TryAdd((d.ObjectType, d.Instance, d.PropertyId, d.ArrayIndex), d);

                    foreach (var item in chunk)
                    {
                        if ((byKey.TryGetValue((item.Addr.ObjectType, item.Addr.Instance, item.Addr.PropertyId, item.Addr.ArrayIndex), out var r) ||
                             byKey.TryGetValue((item.Addr.ObjectType, item.Addr.Instance, item.Addr.PropertyId, null), out r)) && !r.IsError)
                            results.Add(CreateReading(item.Tag, r.Value, Quality.Good));
                        else
                            results.Add(CreateReading(item.Tag, null, Quality.Bad, "ERR"));
                    }
                }
                catch (BacnetServiceUnsupportedException)
                {
                    _rpmSupported = false;
                    Log.LogInformation("BACnet ReadPropertyMultiple (0x0E) not supported on {ServerId}; falling back to ReadProperty (0x0C).", ServerId);
                    foreach (var item in chunk)
                        await ReadSingleIntoAsync(item.Tag, item.Addr, results, ct).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    Log.LogWarning(ex, "BACnet RPM chunk failed on {ServerId}: {Message}; retrying chunk individually.", ServerId, ex.Message);
                    foreach (var item in chunk)
                        await ReadSingleIntoAsync(item.Tag, item.Addr, results, ct).ConfigureAwait(false);
                }
            }

            if (_rpmSupported || idx >= valid.Count)
                return results;

            for (int r = idx; r < valid.Count; r++)
                await ReadSingleIntoAsync(valid[r].Tag, valid[r].Addr, results, ct).ConfigureAwait(false);
            return results;
        }

        foreach (var item in valid)
        {
            ct.ThrowIfCancellationRequested();
            await ReadSingleIntoAsync(item.Tag, item.Addr, results, ct).ConfigureAwait(false);
        }
        return results;
    }

    private async Task ReadSingleIntoAsync(MonitoredTag tag, BacnetAddress addr, List<TagReading> results, CancellationToken ct)
    {
        try
        {
            byte invokeId = NextInvokeId();
            var req = BacnetCodec.BuildReadPropertyPacket(invokeId, addr, _route);
            var resp = await ExchangeConfirmedUdpAsync(req, invokeId, ct).ConfigureAwait(false);
            var val = BacnetCodec.DecodeReadPropertyResponse(resp, invokeId, tag.DataType);
            results.Add(CreateReading(tag, val, Quality.Good));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Log.LogWarning(ex, "BACnet/IP read failed for {Tag} ({NodeId}): {Message}",
                tag.TagName, tag.NodeId, ex.Message);
            results.Add(CreateReading(tag, null, Quality.Bad, "ERR"));
        }
    }

    public override async Task WriteAsync(string nodeId, object? value, CancellationToken ct)
    {
        if (_readOnly)
            throw new UnauthorizedAccessException($"BACnet/IP endpoint '{ServerId}' is configured as read-only.");
        if (_udp == null)
            await ConnectAsync(ct).ConfigureAwait(false);

        var addr = _addresses.GetOrAdd(nodeId, BacnetAddress.Parse);
        var dt = value switch
        {
            bool => TagDataType.Bool,
            int or long => TagDataType.Int,
            double => TagDataType.Double,
            string => TagDataType.String,
            _ => TagDataType.Float
        };
        byte invokeId = NextInvokeId();
        var req = BacnetCodec.BuildWritePropertyPacket(invokeId, addr, value, dt, _route);
        var resp = await ExchangeConfirmedUdpAsync(req, invokeId, ct).ConfigureAwait(false);
        BacnetCodec.ValidateWritePropertyResponse(resp, invokeId);
    }

    public override async Task<bool> PingAsync(CancellationToken ct)
    {
        await _ioGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (_udp == null) return false;
            var whoIs = BacnetCodec.BuildWhoIsPacket();
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(_timeoutMs);
            await _udp.SendAsync(whoIs, cts.Token).ConfigureAwait(false);
            var result = await _udp.ReceiveAsync(cts.Token).ConfigureAwait(false);
            return result.Buffer.Length >= 6 && result.Buffer[0] == BacnetCodec.BvlcType;
        }
        catch { return false; }
        finally { _ioGate.Release(); }
    }

    private async Task<byte[]> ExchangeConfirmedUdpAsync(byte[] packet, byte expectedInvokeId, CancellationToken ct)
    {
        await _ioGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (_udp == null)
                throw new IOException("BACnet/IP UDP client is not initialized.");

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(_timeoutMs);

            await _udp.SendAsync(packet, cts.Token).ConfigureAwait(false);

            // Discard unconfirmed broadcasts / stale packets until matching InvokeId arrives
            while (true)
            {
                var result = await _udp.ReceiveAsync(cts.Token).ConfigureAwait(false);
                if (result.Buffer.Length > 1497 || result.Buffer.Length < 6)
                    continue;
                ushort bvlcLen = BinaryPrimitives.ReadUInt16BigEndian(result.Buffer.AsSpan(2, 2));
                if (bvlcLen != result.Buffer.Length)
                    continue;
                if (BacnetCodec.TryGetInvokeId(result.Buffer, out byte respInvokeId, out _) && respInvokeId == expectedInvokeId)
                    return result.Buffer;
            }
        }
        catch (Exception ex) when (ex is not BacnetException and not BacnetServiceUnsupportedException && !(ex is OperationCanceledException && ct.IsCancellationRequested))
        {
            if (_targets.Count > 1)
            {
                CloseUdpLocked();
                _activeIdx = (_activeIdx + 1) % _targets.Count;
            }
            throw;
        }
        finally { _ioGate.Release(); }
    }

    private async Task SendRegisterForeignDeviceLockedAsync(UdpClient udp, CancellationToken ct)
    {
        var pkt = BacnetCodec.BuildRegisterForeignDevicePacket(_bbmdTtlSec);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(_timeoutMs);
        await udp.SendAsync(pkt, cts.Token).ConfigureAwait(false);
        var ack = await udp.ReceiveAsync(cts.Token).ConfigureAwait(false);
        if (ack.Buffer.Length < 6 || ack.Buffer[1] != BacnetCodec.BvlcResult || ack.Buffer[5] != 0x00)
            throw new IOException("BACnet BBMD Register-Foreign-Device rejected.");
    }

    private async Task RenewBbmdSafeAsync()
    {
        if (_disposed != 0) return;
        try
        {
            await _ioGate.WaitAsync().ConfigureAwait(false);
            try
            {
                if (_udp != null)
                    await SendRegisterForeignDeviceLockedAsync(_udp, CancellationToken.None).ConfigureAwait(false);
            }
            finally { _ioGate.Release(); }
        }
        catch (Exception ex)
        {
            Log.LogWarning(ex, "BACnet BBMD renewal failed on {ServerId}: {Message}", ServerId, ex.Message);
        }
    }

    private byte NextInvokeId() => (byte)(Interlocked.Increment(ref _invokeSeq) & 0xFF);

    private void CloseUdpLocked()
    {
        try { _bbmdTimer?.Dispose(); } catch { }
        try { _udp?.Dispose(); } catch { }
        _bbmdTimer = null;
        _udp = null;
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync().ConfigureAwait(false);
        _ioGate.Dispose();
    }
}
