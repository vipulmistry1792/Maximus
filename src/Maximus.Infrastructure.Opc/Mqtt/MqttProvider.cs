using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using Maximus.Core.Abstractions;
using Maximus.Core.Domain;
using Maximus.Core.Enums;
using Maximus.Core.Security;
using Maximus.Infrastructure.Opc.Providers;
using Maximus.Infrastructure.Security;
using Microsoft.Extensions.Logging;

namespace Maximus.Infrastructure.Opc.Mqtt;

/// <summary>
/// Enterprise MQTT v3.1.1 industrial broker client supporting:
/// - Multi-broker failover + automatic exponential-backoff reconnect &amp; topic auto-resubscribe
/// - TLS (mqtts://) with optional private-CA / untrusted cert bypass (?allowUntrustedCert=true)
/// - Last Will &amp; Testament (LWT), CleanSession, QoS 1 PUBACK verification, JSON writes &amp; staleness checks
/// </summary>
public sealed class MqttProvider : OpcProviderBase
{
    public override OpcProtocol Protocol => OpcProtocol.Mqtt;

    private readonly IReadOnlyList<EndpointParser.HostPort> _brokers;
    private readonly bool _useTls;
    private readonly bool _allowUntrustedCert;
    private readonly bool _cleanSession;
    private readonly string _clientId;
    private readonly ushort _keepAliveSec;
    private readonly string? _lwtTopic;
    private readonly string? _lwtPayload;
    private readonly byte _lwtQos;
    private readonly bool _lwtRetain;
    private readonly int _staleMs;
    private readonly bool _readOnly;
    private readonly int _maxPacketBytes;
    private readonly string[] _allowedReadTopics;
    private readonly string[] _allowedWriteTopics;
    private readonly ICertificateValidationService _certValidator;
    private readonly string? _username;
    private readonly string? _password;
    private readonly ILogger _log;

    private readonly SemaphoreSlim _writeGate = new(1, 1);
    private readonly SemaphoreSlim _connGate = new(1, 1);
    private readonly ConcurrentDictionary<string, (MonitoredTag Tag, MqttAddress Addr)> _tagMap = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, TagReading> _latestReadings = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<ushort, TaskCompletionSource<bool>> _pendingPubAcks = new();

    private TcpClient? _tcp;
    private Stream? _stream;
    private int _activeIdx;
    private CancellationTokenSource? _rxCts;
    private Task? _rxTask;
    private Task? _keepAliveTask;
    private Task? _reconnectTask;
    private TaskCompletionSource<bool>? _connAckTcs;
    private TaskCompletionSource<bool>? _subAckTcs;
    private TaskCompletionSource<bool>? _pingRespTcs;
    private int _packetId;
    private volatile bool _userDisconnected;
    private int _disposed;

    public MqttProvider(string serverId, string endpointUrl, bool useSecurity,
        string? username, string? password, ILogger log,
        ICertificateValidationService? certValidator = null,
        ICredentialProvider? credentials = null)
        : base(serverId)
    {
        bool inferredTls = useSecurity ||
            endpointUrl.TrimStart().StartsWith("mqtts://", StringComparison.OrdinalIgnoreCase) ||
            endpointUrl.TrimStart().StartsWith("tls://", StringComparison.OrdinalIgnoreCase);

        var ep = EndpointParser.Parse(endpointUrl, inferredTls ? "mqtts" : "mqtt", inferredTls ? 8883 : 1883);
        if (ep.FailoverEndpoints.Count == 0)
            throw new FormatException($"MQTT endpoint '{endpointUrl}' requires a broker host.");

        _brokers = ep.FailoverEndpoints;
        _useTls = inferredTls || ep.Scheme is "mqtts" or "ssl" or "tls";
        _allowUntrustedCert = EndpointParser.GetBool(ep.Query, "allowUntrustedCert", false);
        _cleanSession = EndpointParser.GetBool(ep.Query, "cleanSession", true);
        _clientId = ep.Query.TryGetValue("clientId", out var cid) && !string.IsNullOrWhiteSpace(cid)
            ? cid
            : $"CCS_{serverId}_{Guid.NewGuid().ToString("N")[..6]}";
        _keepAliveSec = (ushort)Math.Clamp(EndpointParser.GetInt(ep.Query, "keepAlive", 30), 5, 3600);
        ep.Query.TryGetValue("lwtTopic", out _lwtTopic);
        ep.Query.TryGetValue("lwtPayload", out _lwtPayload);
        _lwtQos = (byte)Math.Clamp(EndpointParser.GetInt(ep.Query, "lwtQos", 0), 0, 1);
        _lwtRetain = EndpointParser.GetBool(ep.Query, "lwtRetain", false);
        _staleMs = EndpointParser.GetInt(ep.Query, "staleMs", 0);
        _readOnly = EndpointParser.GetBool(ep.Query, "readOnly", false);
        _maxPacketBytes = Math.Clamp(EndpointParser.GetInt(ep.Query, "maxBytes", 1_048_576), 1024, 16_777_216);
        _allowedReadTopics = ep.Query.TryGetValue("readTopics", out var rt)
            ? rt.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : Array.Empty<string>();
        _allowedWriteTopics = ep.Query.TryGetValue("writeTopics", out var wt)
            ? wt.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : Array.Empty<string>();
        _certValidator = certValidator ?? new CertificateValidationService();
        var secretSvc = credentials ?? new SecretProtectionService();
        _username = secretSvc.ResolveSecret(username);
        _password = secretSvc.ResolveSecret(password);
        _log = log;
    }

    public override async Task ConnectAsync(CancellationToken ct)
    {
        _userDisconnected = false;
        await _connGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await ConnectLockedAsync(ct).ConfigureAwait(false);
        }
        finally { _connGate.Release(); }
    }

    private async Task ConnectLockedAsync(CancellationToken ct)
    {
        SetStatus(DeviceStatus.Connecting);
        await CloseConnectionLockedAsync().ConfigureAwait(false);

        Exception? lastEx = null;
        for (int attempt = 0; attempt < _brokers.Count; attempt++)
        {
            int idx = (_activeIdx + attempt) % _brokers.Count;
            var broker = _brokers[idx];
            try
            {
                var tcp = new TcpClient { NoDelay = true };
                tcp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
                using var connectCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                connectCts.CancelAfter(TimeSpan.FromSeconds(8));
                await tcp.ConnectAsync(broker.Host, broker.Port, connectCts.Token).ConfigureAwait(false);

                Stream stream = tcp.GetStream();
                if (_useTls)
                {
                    var ssl = new SslStream(stream, false, (_, cert, chain, errs) =>
                    {
                        if (_allowUntrustedCert) return true;
                        if (cert is null) return false;
                        var x509 = cert as X509Certificate2 ?? new X509Certificate2(cert);
                        var res = _certValidator.Validate(new CertificateCheckRequest(
                            x509, chain, errs, broker.Host, RequireChainValidation: true));
                        if (!res.IsValid)
                            _log.LogError("MQTT TLS certificate rejected for {Host} on {ServerId}: {Reason}", broker.Host, ServerId, res.Reason);
                        return res.IsValid;
                    });
                    await ssl.AuthenticateAsClientAsync(broker.Host).ConfigureAwait(false);
                    stream = ssl;
                }

                _tcp = tcp;
                _stream = stream;
                _connAckTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                _rxCts = new CancellationTokenSource();
                _rxTask = Task.Run(() => ReceiveLoopAsync(_rxCts.Token));

                var connPkt = MqttPacketCodec.BuildConnect(
                    _clientId, _keepAliveSec, _username, _password, _cleanSession,
                    _lwtTopic, _lwtPayload, _lwtQos, _lwtRetain);
                await SendRawAsync(connPkt, connectCts.Token).ConfigureAwait(false);

                using var ackTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                ackTimeout.CancelAfter(TimeSpan.FromSeconds(8));
                using var reg = ackTimeout.Token.Register(() => _connAckTcs.TrySetCanceled());

                bool accepted = await _connAckTcs.Task.ConfigureAwait(false);
                if (!accepted)
                    throw new IOException($"MQTT broker {broker.Host}:{broker.Port} refused CONNECT.");

                _activeIdx = idx;
                _keepAliveTask = Task.Run(() => KeepAliveLoopAsync(_rxCts.Token));
                SetStatus(DeviceStatus.Online);
                _log.LogInformation("MQTT connected to {Host}:{Port} (TLS={Tls}, ClientId={ClientId}) on {ServerId}",
                    broker.Host, broker.Port, _useTls, _clientId, ServerId);

                if (_tagMap.Count > 0)
                    await SendSubscribeAsync(ct).ConfigureAwait(false);

                return;
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                lastEx = ex;
                await CloseConnectionLockedAsync().ConfigureAwait(false);
            }
        }

        SetStatus(DeviceStatus.Faulted);
        throw new IOException($"MQTT connect failed across {_brokers.Count} broker(s): {lastEx?.Message}", lastEx);
    }

    public override async Task DisconnectAsync(CancellationToken ct)
    {
        _userDisconnected = true;
        try
        {
            if (_stream != null && _tcp?.Connected == true)
                await SendRawAsync(MqttPacketCodec.BuildDisconnect(), ct).ConfigureAwait(false);
        }
        catch { }

        await _connGate.WaitAsync(CancellationToken.None).ConfigureAwait(false);
        try { await CloseConnectionLockedAsync().ConfigureAwait(false); }
        finally { _connGate.Release(); }
        SetStatus(DeviceStatus.Offline);
    }

    private static string TagKey(MonitoredTag tag) => $"{tag.DeviceId}::{tag.TagName}";

    public override async Task SubscribeAsync(IReadOnlyCollection<MonitoredTag> tags, CancellationToken ct)
    {
        _tagMap.Clear();
        foreach (var tag in tags)
        {
            var addr = MqttAddress.Parse(tag.NodeId);
            if (_allowedReadTopics.Length > 0 && !_allowedReadTopics.Any(f => MqttAddress.TopicMatches(f, addr.Topic)))
                throw new UnauthorizedAccessException($"MQTT read topic '{addr.Topic}' denied by topic ACL policy.");
            _tagMap[TagKey(tag)] = (tag, addr);
        }

        if (_tagMap.Count > 0 && _stream != null && _tcp?.Connected == true)
            await SendSubscribeAsync(ct).ConfigureAwait(false);
    }

    private async Task SendSubscribeAsync(CancellationToken ct)
    {
        var filters = new List<(string TopicFilter, byte Qos)>();
        var distinctTopics = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (_, entry) in _tagMap)
        {
            if (distinctTopics.Add(entry.Addr.Topic))
                filters.Add((entry.Addr.Topic, entry.Addr.Qos));
        }
        if (filters.Count == 0 || _stream == null) return;

        ushort pid = NextPacketId();
        _subAckTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var subPkt = MqttPacketCodec.BuildSubscribe(pid, filters);
        await SendRawAsync(subPkt, ct).ConfigureAwait(false);

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(5));
        using var reg = cts.Token.Register(() => _subAckTcs.TrySetResult(false));
        await _subAckTcs.Task.ConfigureAwait(false);
    }

    public override Task<IReadOnlyList<TagReading>> ReadAsync(IReadOnlyCollection<MonitoredTag> tags, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var list = new List<TagReading>(tags.Count);
        foreach (var tag in tags)
        {
            if (_latestReadings.TryGetValue(TagKey(tag), out var cached))
            {
                if (_staleMs > 0 && (now - cached.SourceTimestamp).TotalMilliseconds > _staleMs)
                {
                    list.Add(new TagReading
                    {
                        Machine = cached.Machine,
                        ServerId = cached.ServerId,
                        DeviceId = cached.DeviceId,
                        TagName = cached.TagName,
                        Value = cached.Value,
                        Quality = Quality.Uncertain,
                        SourceTimestamp = cached.SourceTimestamp,
                        ServerTimestamp = now,
                        Status = "STALE",
                        DataType = cached.DataType
                    });
                }
                else
                {
                    list.Add(cached);
                }
            }
            else
            {
                list.Add(new TagReading
                {
                    Machine = tag.DeviceId,
                    ServerId = ServerId,
                    DeviceId = tag.DeviceId,
                    TagName = tag.TagName,
                    Value = null,
                    Quality = Quality.Uncertain,
                    SourceTimestamp = now,
                    ServerTimestamp = now,
                    Status = "WAIT_MSG",
                    DataType = tag.DataType
                });
            }
        }
        return Task.FromResult<IReadOnlyList<TagReading>>(list);
    }

    public override async Task WriteAsync(string nodeId, object? value, CancellationToken ct)
    {
        if (_readOnly)
            throw new UnauthorizedAccessException($"MQTT endpoint '{ServerId}' is configured as read-only.");

        var addr = MqttAddress.Parse(nodeId);
        if (_allowedWriteTopics.Length > 0 && !_allowedWriteTopics.Any(f => MqttAddress.TopicMatches(f, addr.Topic)))
            throw new UnauthorizedAccessException($"MQTT publish topic '{addr.Topic}' is denied by topic ACL policy.");

        if (_stream == null || _tcp?.Connected != true)
            throw new IOException("MQTT broker is not connected.");
        var payload = addr.FormatWritePayload(value);
        ushort pid = NextPacketId();

        TaskCompletionSource<bool>? ackTcs = null;
        if (addr.Qos == 1)
        {
            ackTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _pendingPubAcks[pid] = ackTcs;
        }

        try
        {
            var pub = MqttPacketCodec.BuildPublish(addr.Topic, payload, addr.Qos, addr.Retain, pid);
            await SendRawAsync(pub, ct).ConfigureAwait(false);

            if (ackTcs is not null)
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(TimeSpan.FromSeconds(5));
                using var reg = cts.Token.Register(() => ackTcs.TrySetException(new TimeoutException($"MQTT QoS 1 PUBACK timeout for '{addr.Topic}'.")));
                await ackTcs.Task.ConfigureAwait(false);
            }
        }
        finally
        {
            if (addr.Qos == 1)
                _pendingPubAcks.TryRemove(pid, out _);
        }
    }

    public override async Task<bool> PingAsync(CancellationToken ct)
    {
        try
        {
            if (_stream == null || _tcp?.Connected != true) return false;
            _pingRespTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            await SendRawAsync(MqttPacketCodec.BuildPingReq(), ct).ConfigureAwait(false);
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(3));
            using var reg = cts.Token.Register(() => _pingRespTcs.TrySetResult(false));
            return await _pingRespTcs.Task.ConfigureAwait(false);
        }
        catch { return false; }
    }

    private async Task ReceiveLoopAsync(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested && _stream != null)
            {
                var (pktType, flags, body) = await MqttPacketCodec.ReadPacketAsync(_stream, ct, _maxPacketBytes).ConfigureAwait(false);
                switch (pktType)
                {
                    case MqttPacketCodec.TypeConnAck:
                        bool ok = body.Length >= 2 && body[1] == 0x00;
                        _connAckTcs?.TrySetResult(ok);
                        break;

                    case MqttPacketCodec.TypeSubAck:
                        _subAckTcs?.TrySetResult(true);
                        break;

                    case MqttPacketCodec.TypePubAck:
                        if (body.Length >= 2)
                        {
                            ushort ackId = BinaryPrimitives.ReadUInt16BigEndian(body.AsSpan(0, 2));
                            if (_pendingPubAcks.TryRemove(ackId, out var tcs))
                                tcs.TrySetResult(true);
                        }
                        break;

                    case MqttPacketCodec.TypePingResp:
                        _pingRespTcs?.TrySetResult(true);
                        break;

                    case MqttPacketCodec.TypePublish:
                    {
                        var (topic, pid, payload) = MqttPacketCodec.ParsePublishBody(body, flags);
                        byte qos = (byte)((flags >> 1) & 0x03);
                        if (qos == 1 && pid > 0)
                            _ = SendRawAsync(MqttPacketCodec.BuildPubAck(pid), ct);

                        DispatchIncomingPublish(topic, payload);
                        break;
                    }
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (Exception ex)
        {
            _connAckTcs?.TrySetResult(false);
            if (!_userDisconnected && _disposed == 0)
            {
                _log.LogWarning(ex, "MQTT connection lost on {ServerId}: {Message}. Scheduling auto-reconnect.", ServerId, ex.Message);
                SetStatus(DeviceStatus.Degraded);
                TriggerAutoReconnect();
            }
        }
    }

    private void TriggerAutoReconnect()
    {
        if (_reconnectTask is { IsCompleted: false } || _userDisconnected || _disposed != 0) return;
        _reconnectTask = Task.Run(async () =>
        {
            int delayMs = 1500;
            while (!_userDisconnected && _disposed == 0)
            {
                try
                {
                    await Task.Delay(delayMs).ConfigureAwait(false);
                    if (_userDisconnected || _disposed != 0) return;

                    await _connGate.WaitAsync().ConfigureAwait(false);
                    try
                    {
                        if (_brokers.Count > 1)
                            _activeIdx = (_activeIdx + 1) % _brokers.Count;
                        await ConnectLockedAsync(CancellationToken.None).ConfigureAwait(false);
                        return;
                    }
                    finally { _connGate.Release(); }
                }
                catch (Exception ex)
                {
                    _log.LogWarning(ex, "MQTT reconnect retry failed on {ServerId}: {Message}", ServerId, ex.Message);
                    delayMs = Math.Min(30000, delayMs * 2);
                }
            }
        });
    }

    private void DispatchIncomingPublish(string topic, byte[] payload)
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var (_, entry) in _tagMap)
        {
            if (!MqttAddress.TopicMatches(entry.Addr.Topic, topic)) continue;

            var val = entry.Addr.ExtractValue(payload, entry.Tag.DataType);
            var reading = new TagReading
            {
                Machine = entry.Tag.DeviceId,
                ServerId = ServerId,
                DeviceId = entry.Tag.DeviceId,
                TagName = entry.Tag.TagName,
                Value = val,
                Quality = val is null && !string.IsNullOrEmpty(entry.Addr.JsonPath) ? Quality.Uncertain : Quality.Good,
                SourceTimestamp = now,
                ServerTimestamp = now,
                Status = "MQTT",
                DataType = entry.Tag.DataType
            };
            _latestReadings[TagKey(entry.Tag)] = reading;
            Emit(reading);
        }
    }

    private async Task KeepAliveLoopAsync(CancellationToken ct)
    {
        var interval = TimeSpan.FromSeconds(Math.Max(2, _keepAliveSec / 2));
        try
        {
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(interval, ct).ConfigureAwait(false);
                if (_stream != null && _tcp?.Connected == true)
                    await SendRawAsync(MqttPacketCodec.BuildPingReq(), ct).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch { }
    }

    private ushort NextPacketId()
    {
        ushort pid = unchecked((ushort)Interlocked.Increment(ref _packetId));
        return pid == 0 ? NextPacketId() : pid;
    }

    private async Task SendRawAsync(byte[] data, CancellationToken ct)
    {
        await _writeGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (_stream == null) return;
            await _stream.WriteAsync(data, ct).ConfigureAwait(false);
            await _stream.FlushAsync(ct).ConfigureAwait(false);
        }
        finally { _writeGate.Release(); }
    }

    private async Task CloseConnectionLockedAsync()
    {
        try { _rxCts?.Cancel(); } catch { }
        try { _stream?.Dispose(); } catch { }
        try { _tcp?.Dispose(); } catch { }
        if (_rxTask != null && Task.CurrentId != _rxTask.Id) { try { await _rxTask.ConfigureAwait(false); } catch { } }
        if (_keepAliveTask != null) { try { await _keepAliveTask.ConfigureAwait(false); } catch { } }
        try { _rxCts?.Dispose(); } catch { }
        foreach (var kv in _pendingPubAcks)
        {
            if (_pendingPubAcks.TryRemove(kv.Key, out var tcs))
                tcs.TrySetCanceled();
        }
        _stream = null;
        _tcp = null;
        _rxCts = null;
        _rxTask = null;
        _keepAliveTask = null;
    }

    public override async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _userDisconnected = true;
        await DisconnectAsync(CancellationToken.None).ConfigureAwait(false);
        _writeGate.Dispose();
        _connGate.Dispose();
    }
}
