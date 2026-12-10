using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Maximus.Core.Abstractions;
using Maximus.Core.Domain;
using Maximus.Core.Enums;
using Maximus.Infrastructure.Opc.Providers;

namespace Maximus.Infrastructure.Opc.Da;

/// <summary>
/// Enterprise OPC DA (classic) COM provider:
/// - Supports primary / redundant fallback ProgIDs (comma-separated in EndpointUrl)
/// - Maps ItemId -> MonitoredTag metadata (DeviceId, TagName, DataType) while preserving ItemId fallback
/// - Maps Good (0xC0), Uncertain (0x40), and Bad quality consistently across subscription &amp; polling reads
/// </summary>
public sealed class OpcDaProvider : OpcProviderBase
{
    public override OpcProtocol Protocol => OpcProtocol.Da;

    private readonly IReadOnlyList<string> _progIds;
    private readonly IOpcDaClient _client;
    private readonly ILogger _log;
    private readonly ConcurrentDictionary<string, MonitoredTag> _tagByItemId = new(StringComparer.OrdinalIgnoreCase);
    private int _activeIdx;

    private static readonly Regex SafeProgIdRe = new(@"^[A-Za-z0-9_.\-]{1,128}$", RegexOptions.Compiled);

    public OpcDaProvider(string serverId, string progId, IOpcDaClient client, ILogger log) : base(serverId)
    {
        if (string.IsNullOrWhiteSpace(progId))
            throw new ArgumentException("OPC DA ProgID cannot be empty.", nameof(progId));
        _progIds = progId.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Trim())
            .Where(p => !string.IsNullOrEmpty(p))
            .ToArray();
        foreach (var p in _progIds)
        {
            if (!SafeProgIdRe.IsMatch(p))
                throw new ArgumentException($"Unsafe or invalid OPC DA ProgID '{p}'.", nameof(progId));
        }
        _client = client;
        _log = log;
    }

    public override async Task ConnectAsync(CancellationToken ct)
    {
        SetStatus(DeviceStatus.Connecting);
        _client.DataChanged -= OnDataChanged;
        _client.ConnectionStateChanged -= OnConnectionStateChanged;

        Exception? lastEx = null;
        for (int attempt = 0; attempt < _progIds.Count; attempt++)
        {
            int idx = (_activeIdx + attempt) % _progIds.Count;
            var candidate = _progIds[idx];
            try
            {
                await _client.ConnectAsync(candidate, ct).ConfigureAwait(false);
                _client.DataChanged += OnDataChanged;
                _client.ConnectionStateChanged += OnConnectionStateChanged;
                _activeIdx = idx;
                SetStatus(DeviceStatus.Online);
                _log.LogInformation("OPC DA connected to {ProgId} on {ServerId}", candidate, ServerId);
                return;
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                lastEx = ex;
                _log.LogWarning(ex, "OPC DA connect failed for ProgID {ProgId} on {ServerId}: {Message}",
                    candidate, ServerId, ex.Message);
            }
        }

        SetStatus(DeviceStatus.Faulted);
        throw lastEx ?? new IOException($"OPC DA connect failed on {ServerId}.");
    }

    private void OnConnectionStateChanged(object? sender, bool connected)
    {
        if (connected)
        {
            SetStatus(DeviceStatus.Online);
            _log.LogInformation("OPC DA connection recovered: {ProgId}", _progIds[_activeIdx]);
        }
        else
        {
            SetStatus(DeviceStatus.Faulted);
            _log.LogError("OPC DA connection lost: {ProgId}", _progIds[_activeIdx]);
        }
    }

    public override async Task SubscribeAsync(IReadOnlyCollection<MonitoredTag> tags, CancellationToken ct)
    {
        _tagByItemId.Clear();
        foreach (var t in tags)
            _tagByItemId[t.NodeId] = t;

        foreach (var grp in tags.GroupBy(t => t.SamplingIntervalMs))
        {
            var itemIds = grp.Select(t => t.NodeId).ToArray();
            var deadband = (float)grp.Max(t => t.Deadband);
            await _client.AddGroupAsync($"{ServerId}:{grp.Key}", grp.Key, deadband, itemIds, ct).ConfigureAwait(false);
        }
        _log.LogInformation("OPC DA groups created for {Count} items on {Server}", tags.Count, ServerId);
    }

    private void OnDataChanged(object? sender, OpcDaItemUpdate u)
    {
        _tagByItemId.TryGetValue(u.ItemId, out var meta);
        var fallbackMachine = u.ItemId.Contains('.') ? u.ItemId[..u.ItemId.IndexOf('.')] : ServerId;
        Emit(new TagReading
        {
            Machine = meta?.DeviceId ?? fallbackMachine,
            ServerId = ServerId,
            DeviceId = meta?.DeviceId ?? ServerId,
            TagName = meta?.TagName ?? u.ItemId,
            Value = u.Value,
            Quality = MapDaQuality(u.Quality),
            SourceTimestamp = u.Timestamp,
            ServerTimestamp = DateTimeOffset.UtcNow,
            Status = $"DA:0x{u.Quality:X2}",
            DataType = meta?.DataType ?? TagDataType.Float
        });
    }

    public override async Task<IReadOnlyList<TagReading>> ReadAsync(IReadOnlyCollection<MonitoredTag> tags, CancellationToken ct)
    {
        var byNode = tags.GroupBy(t => t.NodeId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var updates = await _client.ReadAsync(tags.Select(t => t.NodeId).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(), ct).ConfigureAwait(false);
        var now = DateTimeOffset.UtcNow;

        return updates.Select(u =>
        {
            byNode.TryGetValue(u.ItemId, out var meta);
            return new TagReading
            {
                Machine = meta?.DeviceId ?? ServerId,
                ServerId = ServerId,
                DeviceId = meta?.DeviceId ?? ServerId,
                TagName = meta?.TagName ?? u.ItemId,
                Value = u.Value,
                Quality = MapDaQuality(u.Quality),
                SourceTimestamp = u.Timestamp,
                ServerTimestamp = now,
                Status = $"DA:0x{u.Quality:X2}",
                DataType = meta?.DataType ?? TagDataType.Float
            };
        }).ToList();
    }

    private static Quality MapDaQuality(short q) =>
        (q & 0xC0) == 0xC0 ? Quality.Good
      : (q & 0x40) == 0x40 ? Quality.Uncertain
      : Quality.Bad;

    public override Task WriteAsync(string nodeId, object? value, CancellationToken ct)
        => _client.WriteAsync(nodeId, value, ct);

    public override Task<bool> PingAsync(CancellationToken ct) => _client.IsConnectedAsync(ct);

    public override async Task DisconnectAsync(CancellationToken ct)
    {
        _client.DataChanged -= OnDataChanged;
        _client.ConnectionStateChanged -= OnConnectionStateChanged;

        try
        {
            await _client.DisconnectAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            SetStatus(DeviceStatus.Offline);
        }
    }

    public override async ValueTask DisposeAsync() => await DisconnectAsync(CancellationToken.None).ConfigureAwait(false);
}

public interface IOpcDaClient
{
    event EventHandler<OpcDaItemUpdate>? DataChanged;
    event EventHandler<bool>? ConnectionStateChanged;
    Task ConnectAsync(string progId, CancellationToken ct);
    Task AddGroupAsync(string groupName, int updateRateMs, float deadband, string[] itemIds, CancellationToken ct);
    Task<IReadOnlyList<OpcDaItemUpdate>> ReadAsync(string[] itemIds, CancellationToken ct);
    Task WriteAsync(string itemId, object? value, CancellationToken ct);
    Task<bool> IsConnectedAsync(CancellationToken ct);
    Task DisconnectAsync(CancellationToken ct);
}

public sealed record OpcDaItemUpdate(string ItemId, object? Value, short Quality, DateTimeOffset Timestamp);
