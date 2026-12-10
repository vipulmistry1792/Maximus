using System.Collections.Concurrent;
using Maximus.Core.Abstractions;
using Maximus.Core.Domain;
using Maximus.Core.Enums;
using Maximus.Infrastructure.Opc.Providers;
using Microsoft.Extensions.Logging;

namespace Maximus.Infrastructure.Opc.Modbus;

/// <summary>
/// Enterprise Modbus provider handling Modbus TCP and Modbus RTU with:
/// - Contiguous register &amp; coil block coalescing (with automatic single-tag fallback on sparse address holes)
/// - Primary / Backup endpoint failover &amp; exponential backoff reconnect
/// - Write echo verification and read-modify-write register bit updates
/// </summary>
public sealed class ModbusProvider : PollingOpcProviderBase
{
    private readonly OpcProtocol _protocol;
    private readonly IModbusTransport _transport;
    private readonly byte _defaultUnitId;
    private readonly ModbusWordOrder _defaultWordOrder;
    private readonly int _maxGapRegisters;
    private readonly bool _readOnly;
    private readonly ConcurrentDictionary<string, ModbusAddress> _addressCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, byte> _uncoalesceableSpans = new(StringComparer.Ordinal);

    public override OpcProtocol Protocol => _protocol;
    protected override bool IsTransportHealthy => _transport.IsConnected;

    public ModbusProvider(string serverId, OpcProtocol protocol, string endpointUrl, ILogger log)
        : base(serverId, log)
    {
        if (protocol is not (OpcProtocol.ModbusTcp or OpcProtocol.ModbusRtu))
            throw new ArgumentOutOfRangeException(nameof(protocol));

        _protocol = protocol;
        var (_, transport, unitId, wordOrder, maxGap, readOnly) = ParseEndpoint(protocol, endpointUrl);
        _transport = transport;
        _defaultUnitId = unitId;
        _defaultWordOrder = wordOrder;
        _maxGapRegisters = maxGap;
        _readOnly = readOnly;
    }

    internal ModbusProvider(string serverId, OpcProtocol protocol, IModbusTransport transport,
        byte defaultUnitId, ModbusWordOrder defaultWordOrder, ILogger log, int maxGap = 8, bool readOnly = false)
        : base(serverId, log)
    {
        _protocol = protocol;
        _transport = transport;
        _defaultUnitId = defaultUnitId;
        _defaultWordOrder = defaultWordOrder;
        _maxGapRegisters = maxGap;
        _readOnly = readOnly;
    }

    public static (string Target, IModbusTransport Transport, byte UnitId, ModbusWordOrder WordOrder, int MaxGap, bool ReadOnly) ParseEndpoint(
        OpcProtocol protocol, string endpointUrl)
    {
        int defaultPort = protocol == OpcProtocol.ModbusTcp ? 502 : 0;
        var ep = EndpointParser.Parse(endpointUrl, protocol == OpcProtocol.ModbusTcp ? "modbustcp" : "modbusrtu", defaultPort);
        byte unitId = (byte)Math.Clamp(EndpointParser.GetInt(ep.Query, "unitId",
            EndpointParser.GetInt(ep.Query, "unit", EndpointParser.GetInt(ep.Query, "slaveId", 1))), 0, 255);
        int timeoutMs = EndpointParser.GetInt(ep.Query, "timeoutMs", 3000);
        int retries = EndpointParser.GetInt(ep.Query, "retries", protocol == OpcProtocol.ModbusRtu ? 2 : 1);
        int maxGap = Math.Clamp(EndpointParser.GetInt(ep.Query, "maxGap", 8), 0, 64);
        bool readOnly = EndpointParser.GetBool(ep.Query, "readOnly", false);

        var wordOrder = ep.Query.TryGetValue("wordOrder", out var woStr) || ep.Query.TryGetValue("swap", out woStr)
            ? ModbusAddress.ParseWordOrder(woStr)
            : ModbusWordOrder.AbCd;

        if (protocol == OpcProtocol.ModbusTcp)
        {
            if (ep.FailoverEndpoints.Count == 0)
                throw new FormatException($"Modbus TCP endpoint '{endpointUrl}' requires a host.");
            var transport = new ModbusTcpTransport(ep.FailoverEndpoints, timeoutMs, retries);
            return ($"{ep.FailoverEndpoints[0].Host}:{ep.FailoverEndpoints[0].Port}", transport, unitId, wordOrder, maxGap, readOnly);
        }

        string raw = endpointUrl.Trim();
        if (raw.Contains("tcp://", StringComparison.OrdinalIgnoreCase) || ep.Scheme is "rtutcp" or "modbusrtutcp")
        {
            var inner = raw.Replace("modbusrtu://", "", StringComparison.OrdinalIgnoreCase);
            var tcpEp = EndpointParser.Parse(inner, "tcp", 502);
            if (tcpEp.FailoverEndpoints.Count == 0)
                throw new FormatException($"Modbus RTU-over-TCP endpoint '{endpointUrl}' requires a host.");
            return ($"{tcpEp.FailoverEndpoints[0].Host}:{tcpEp.FailoverEndpoints[0].Port}",
                new ModbusRtuTransport(tcpEp.FailoverEndpoints[0].Host, timeoutMs: timeoutMs, retries: retries, tcpTargets: tcpEp.FailoverEndpoints),
                unitId, wordOrder, maxGap, readOnly);
        }

        if (string.IsNullOrWhiteSpace(ep.Host))
            throw new FormatException($"Modbus RTU endpoint '{endpointUrl}' requires a COM port (e.g. modbusrtu://COM3) or tcp://host:port.");

        int baud = EndpointParser.GetInt(ep.Query, "baud", 9600);
        string parity = ep.Query.TryGetValue("parity", out var par) ? par : "None";
        int dataBits = EndpointParser.GetInt(ep.Query, "dataBits", 8);
        string stopBits = ep.Query.TryGetValue("stopBits", out var sb) ? sb : "1";

        return (ep.Host, new ModbusRtuTransport(ep.Host, baud, parity, dataBits, stopBits, 0, timeoutMs, retries), unitId, wordOrder, maxGap, readOnly);
    }

    public override async Task ConnectAsync(CancellationToken ct)
    {
        SetStatus(DeviceStatus.Connecting);
        try
        {
            await _transport.ConnectAsync(ct).ConfigureAwait(false);
            ResetFailureCounter();
            SetStatus(DeviceStatus.Online);
            Log.LogInformation("{Protocol} connected ({Target}) on {ServerId}", ProtocolTag, _transport.ActiveEndpoint, ServerId);
        }
        catch (Exception ex)
        {
            SetStatus(DeviceStatus.Faulted);
            Log.LogError(ex, "{Protocol} connect failed on {ServerId}: {Message}", ProtocolTag, ServerId, ex.Message);
            throw;
        }
    }

    public override async Task DisconnectAsync(CancellationToken ct)
    {
        StopTimers();
        await _transport.DisconnectAsync(ct).ConfigureAwait(false);
        SetStatus(DeviceStatus.Offline);
    }

    public override Task SubscribeAsync(IReadOnlyCollection<MonitoredTag> tags, CancellationToken ct)
    {
        _addressCache.Clear();
        _uncoalesceableSpans.Clear();
        foreach (var t in tags)
            _addressCache[t.NodeId] = ModbusAddress.Parse(t.NodeId, t.DataType, _defaultWordOrder);
        return base.SubscribeAsync(tags, ct);
    }

    public override async Task<IReadOnlyList<TagReading>> ReadAsync(IReadOnlyCollection<MonitoredTag> tags, CancellationToken ct)
    {
        if (!_transport.IsConnected)
            await _transport.ConnectAsync(ct).ConfigureAwait(false);

        var parsed = new List<(MonitoredTag Tag, ModbusAddress Addr, byte UnitId)>(tags.Count);
        var unparsed = new List<TagReading>();

        foreach (var tag in tags)
        {
            try
            {
                var addr = _addressCache.GetOrAdd(tag.NodeId, _ => ModbusAddress.Parse(tag.NodeId, tag.DataType, _defaultWordOrder));
                parsed.Add((tag, addr, addr.UnitIdOverride ?? _defaultUnitId));
            }
            catch (Exception ex)
            {
                Log.LogWarning(ex, "{Protocol} invalid address {NodeId} on {Tag}: {Message}", ProtocolTag, tag.NodeId, tag.TagName, ex.Message);
                unparsed.Add(CreateReading(tag, null, Quality.Bad, "ADDR_ERR"));
            }
        }

        var blocks = PlanReadBlocks(parsed);
        var results = new List<TagReading>(tags.Count);
        results.AddRange(unparsed);

        foreach (var block in blocks)
        {
            ct.ThrowIfCancellationRequested();
            if (block.Items.Count == 1)
            {
                await ReadSingleTagIntoAsync(block.Items[0].Tag, block.Items[0].Addr, block.UnitId, results, ct).ConfigureAwait(false);
                continue;
            }

            string spanKey = $"{block.UnitId}:{(int)block.Area}:{block.StartAddress}:{block.TotalCount}";
            if (_uncoalesceableSpans.ContainsKey(spanKey))
            {
                foreach (var item in block.Items)
                    await ReadSingleTagIntoAsync(item.Tag, item.Addr, block.UnitId, results, ct).ConfigureAwait(false);
                continue;
            }

            try
            {
                var pdu = ModbusCodec.BuildReadPdu(block.Area, block.StartAddress, block.TotalCount);
                var resp = await _transport.ExchangePduAsync(block.UnitId, pdu, ct).ConfigureAwait(false);
                DecodeBlockItems(block, resp, results);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Sparse hole, unsupported block size, or transient I/O error:
                // blacklist span only on ModbusException, and fall back to per-tag reads so siblings stay isolated.
                if (ex is ModbusException)
                    _uncoalesceableSpans[spanKey] = 1;

                Log.LogWarning(ex, "{Protocol} block {Area} {Start}+{Count} failed ({Err}); falling back to per-tag reads.",
                    ProtocolTag, block.Area, block.StartAddress, block.TotalCount, ex.Message);

                foreach (var item in block.Items)
                    await ReadSingleTagIntoAsync(item.Tag, item.Addr, block.UnitId, results, ct).ConfigureAwait(false);
            }
        }

        return results;
    }

    private void DecodeBlockItems(ReadBlock block, byte[] resp, List<TagReading> results)
    {
        var payload = ModbusCodec.ExtractReadPayload(block.Area, resp);
        foreach (var item in block.Items)
        {
            var val = ModbusCodec.DecodeFromBlockPayload(item.Addr, block.StartAddress, payload);
            results.Add(CreateReading(item.Tag, val, Quality.Good));
        }
    }

    private async Task ReadSingleTagIntoAsync(MonitoredTag tag, ModbusAddress addr, byte unitId, List<TagReading> results, CancellationToken ct)
    {
        try
        {
            var reqPdu = ModbusCodec.BuildReadPdu(addr);
            var respPdu = await _transport.ExchangePduAsync(unitId, reqPdu, ct).ConfigureAwait(false);
            var val = ModbusCodec.DecodeReadResponse(addr, respPdu);
            results.Add(CreateReading(tag, val, Quality.Good));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Log.LogWarning(ex, "{Protocol} read failed for {Tag} ({NodeId}): {Message}",
                ProtocolTag, tag.TagName, tag.NodeId, ex.Message);
            results.Add(CreateReading(tag, null, Quality.Bad, "ERR"));
        }
    }

    private List<ReadBlock> PlanReadBlocks(List<(MonitoredTag Tag, ModbusAddress Addr, byte UnitId)> items)
    {
        var blocks = new List<ReadBlock>();
        foreach (var grp in items.GroupBy(x => (x.UnitId, x.Addr.Area)))
        {
            bool isBitArea = grp.Key.Area is ModbusArea.Coil or ModbusArea.DiscreteInput;
            int maxSpan = isBitArea ? 2000 : 125;
            int maxGap = isBitArea ? Math.Max(16, _maxGapRegisters * 8) : _maxGapRegisters;

            var sorted = grp.OrderBy(x => x.Addr.Address).ToList();
            ReadBlock? cur = null;

            foreach (var item in sorted)
            {
                int itemEnd = item.Addr.Address + item.Addr.RegisterCount;
                if (cur is null)
                {
                    cur = new ReadBlock(grp.Key.UnitId, grp.Key.Area, item.Addr.Address, itemEnd, new() { (item.Tag, item.Addr) });
                    continue;
                }

                int gap = item.Addr.Address - cur.EndAddress;
                int proposedEnd = Math.Max(cur.EndAddress, itemEnd);
                int proposedCount = proposedEnd - cur.StartAddress;

                if (gap <= maxGap && proposedCount <= maxSpan)
                {
                    cur.EndAddress = proposedEnd;
                    cur.Items.Add((item.Tag, item.Addr));
                }
                else
                {
                    blocks.Add(cur);
                    cur = new ReadBlock(grp.Key.UnitId, grp.Key.Area, item.Addr.Address, itemEnd, new() { (item.Tag, item.Addr) });
                }
            }
            if (cur is not null) blocks.Add(cur);
        }
        return blocks;
    }

    private sealed class ReadBlock
    {
        public byte UnitId { get; }
        public ModbusArea Area { get; }
        public ushort StartAddress { get; }
        public int EndAddress { get; set; }
        public ushort TotalCount => (ushort)Math.Max(1, EndAddress - StartAddress);
        public List<(MonitoredTag Tag, ModbusAddress Addr)> Items { get; }

        public ReadBlock(byte unitId, ModbusArea area, ushort start, int end, List<(MonitoredTag Tag, ModbusAddress Addr)> items)
        {
            UnitId = unitId; Area = area; StartAddress = start; EndAddress = end; Items = items;
        }
    }

    public override async Task WriteAsync(string nodeId, object? value, CancellationToken ct)
    {
        if (_readOnly)
            throw new UnauthorizedAccessException($"Modbus endpoint '{ServerId}' is configured as read-only.");
        if (!_transport.IsConnected)
            await _transport.ConnectAsync(ct).ConfigureAwait(false);

        var inferredDt = InferDataType(value);
        if (_addressCache.TryGetValue(nodeId, out var cached))
            inferredDt = cached.DataType;

        var addr = ModbusAddress.Parse(nodeId, inferredDt, _defaultWordOrder);
        byte unitId = addr.UnitIdOverride ?? _defaultUnitId;

        if (addr.Area == ModbusArea.DiscreteInput || addr.Area == ModbusArea.InputRegister)
            throw new InvalidOperationException($"Modbus area {addr.Area} ('{nodeId}') is read-only.");

        if (addr.Area == ModbusArea.Coil)
        {
            bool coilVal = value is bool b ? b : Convert.ToDouble(value ?? 0) != 0;
            var pdu = ModbusCodec.BuildWriteSingleCoilPdu(addr.Address, coilVal);
            var resp = await _transport.ExchangePduAsync(unitId, pdu, ct).ConfigureAwait(false);
            ModbusCodec.ValidateWriteEcho(ModbusCodec.FcWriteSingleCoil, addr.Address, coilVal ? (ushort)0xFF00 : (ushort)0x0000, resp);
            return;
        }

        if (addr.BitIndex.HasValue)
        {
            var rdPdu = ModbusCodec.BuildReadPdu(addr with { RegisterCount = 1 });
            var rdResp = await _transport.ExchangePduAsync(unitId, rdPdu, ct).ConfigureAwait(false);
            ModbusCodec.ThrowIfExceptionResponse(ModbusCodec.FcReadHoldingRegisters, rdResp);
            ushort cur = (ushort)((rdResp[2] << 8) | rdResp[3]);
            bool bitOn = value is bool bb ? bb : Convert.ToDouble(value ?? 0) != 0;
            ushort updated = bitOn ? (ushort)(cur | (1 << addr.BitIndex.Value)) : (ushort)(cur & ~(1 << addr.BitIndex.Value));
            var wrSingle = ModbusCodec.BuildWriteSingleRegisterPdu(addr.Address, updated);
            var wrResp = await _transport.ExchangePduAsync(unitId, wrSingle, ct).ConfigureAwait(false);
            ModbusCodec.ValidateWriteEcho(ModbusCodec.FcWriteSingleRegister, addr.Address, updated, wrResp);
            return;
        }

        var regs = ModbusCodec.EncodeRegisters(value, addr.DataType, addr.RegisterCount, addr.WordOrderOverride ?? _defaultWordOrder, addr.Scale, addr.Offset);
        if (regs.Length == 1)
        {
            var wrSingle = ModbusCodec.BuildWriteSingleRegisterPdu(addr.Address, regs[0]);
            var wrResp = await _transport.ExchangePduAsync(unitId, wrSingle, ct).ConfigureAwait(false);
            ModbusCodec.ValidateWriteEcho(ModbusCodec.FcWriteSingleRegister, addr.Address, regs[0], wrResp);
        }
        else
        {
            var wrMulti = ModbusCodec.BuildWriteMultipleRegistersPdu(addr.Address, regs);
            var wrResp = await _transport.ExchangePduAsync(unitId, wrMulti, ct).ConfigureAwait(false);
            ModbusCodec.ValidateWriteEcho(ModbusCodec.FcWriteMultipleRegisters, addr.Address, (ushort)regs.Length, wrResp);
        }
    }

    public override async Task<bool> PingAsync(CancellationToken ct)
    {
        try
        {
            if (!_transport.IsConnected)
                await _transport.ConnectAsync(ct).ConfigureAwait(false);
            return _transport.IsConnected;
        }
        catch { return false; }
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync().ConfigureAwait(false);
        await _transport.DisposeAsync().ConfigureAwait(false);
    }

    private static TagDataType InferDataType(object? value) => value switch
    {
        bool => TagDataType.Bool,
        short or ushort or int => TagDataType.Int,
        long or uint or ulong => TagDataType.Long,
        float => TagDataType.Float,
        double or decimal => TagDataType.Double,
        string => TagDataType.String,
        _ => TagDataType.Int
    };
}
