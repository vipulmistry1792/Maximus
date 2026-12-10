using Maximus.Core.Abstractions;
using Maximus.Core.Domain;
using Maximus.Core.Enums;
using Microsoft.Extensions.Logging;

namespace Maximus.Infrastructure.Opc.Providers;

/// <summary>
/// Enterprise polling provider base offering non-reentrant timer scheduling,
/// failure-threshold state transitions (Online -> Degraded -> Faulted), automatic
/// exponential-backoff reconnect hooks, and standardized TagReading emission.
/// </summary>
public abstract class PollingOpcProviderBase : OpcProviderBase
{
    protected readonly ILogger Log;
    private readonly List<Timer> _timers = new();
    private readonly object _timerLock = new();
    private CancellationTokenSource _lifecycleCts = new();
    private int _readCycleRunning;
    private int _consecutiveFailures;
    private DateTimeOffset _nextReconnectAtUtc = DateTimeOffset.MinValue;
    protected int _disposed;

    protected virtual int FailureThreshold => 3;
    protected virtual int BaseReconnectBackoffMs => 1000;
    protected virtual int MaxReconnectBackoffMs => 30000;
    protected virtual string ProtocolTag => Protocol.ToString().ToUpperInvariant();

    /// <summary>
    /// Override in derived classes when the underlying connection is healthy vs broken
    /// so PollGroupAsync can run automatic backoff reconnect before polling.
    /// </summary>
    protected virtual bool IsTransportHealthy => true;

    protected PollingOpcProviderBase(string serverId, ILogger log) : base(serverId)
    {
        Log = log;
    }

    public override Task SubscribeAsync(IReadOnlyCollection<MonitoredTag> tags, CancellationToken ct)
    {
        StopTimers();
        if (tags.Count == 0) return Task.CompletedTask;

        lock (_timerLock)
        {
            if (_disposed != 0) return Task.CompletedTask;
            _lifecycleCts = new CancellationTokenSource();
            var cycleToken = _lifecycleCts.Token;

            foreach (var grp in tags.GroupBy(t => Math.Max(100, t.SamplingIntervalMs)))
            {
                var batch = grp.ToArray();
                var periodMs = grp.Key;
                var timer = new Timer(_ => _ = PollGroupAsync(batch, cycleToken), null, 0, periodMs);
                _timers.Add(timer);
            }
        }
        return Task.CompletedTask;
    }

    private async Task PollGroupAsync(IReadOnlyCollection<MonitoredTag> batch, CancellationToken ct)
    {
        if (ct.IsCancellationRequested || _disposed != 0) return;
        if (Interlocked.Exchange(ref _readCycleRunning, 1) == 1) return;

        try
        {
            if (!IsTransportHealthy)
            {
                if (DateTimeOffset.UtcNow < _nextReconnectAtUtc) return;
                try
                {
                    await ReconnectInternalAsync(ct).ConfigureAwait(false);
                }
                catch (Exception rex) when (rex is not OperationCanceledException)
                {
                    ScheduleNextBackoff();
                    Log.LogWarning(rex, "{Protocol} reconnect attempt failed on {ServerId}: {Message}",
                        ProtocolTag, ServerId, rex.Message);
                    return;
                }
            }

            var readings = await ReadAsync(batch, ct).ConfigureAwait(false);
            var goodCount = 0;
            foreach (var r in readings)
            {
                Emit(r);
                if (r.Quality == Quality.Good) goodCount++;
            }

            if (goodCount > 0 || batch.Count == 0)
            {
                ResetFailureCounter();
                SetStatus(DeviceStatus.Online);
            }
            else
            {
                ScheduleNextBackoff();
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Normal shutdown/unsubscribe
        }
        catch (Exception ex)
        {
            ScheduleNextBackoff();
            Log.LogWarning(ex, "{Protocol} poll cycle failed on {ServerId}: {Message}",
                ProtocolTag, ServerId, ex.Message);
        }
        finally
        {
            Interlocked.Exchange(ref _readCycleRunning, 0);
        }
    }

    protected virtual Task ReconnectInternalAsync(CancellationToken ct) => ConnectAsync(ct);

    private void ScheduleNextBackoff()
    {
        var fails = Interlocked.Increment(ref _consecutiveFailures);
        int exp = Math.Min(fails - 1, 5);
        int delay = Math.Min(MaxReconnectBackoffMs, BaseReconnectBackoffMs * (1 << exp));
        _nextReconnectAtUtc = DateTimeOffset.UtcNow.AddMilliseconds(delay);
        SetStatus(fails >= FailureThreshold ? DeviceStatus.Faulted : DeviceStatus.Degraded);
    }

    protected TagReading CreateReading(MonitoredTag tag, object? value, Quality quality, string? statusOverride = null)
    {
        var now = DateTimeOffset.UtcNow;
        return new TagReading
        {
            Machine = tag.DeviceId,
            ServerId = ServerId,
            DeviceId = tag.DeviceId,
            TagName = tag.TagName,
            Value = value,
            Quality = quality,
            SourceTimestamp = now,
            ServerTimestamp = now,
            Status = statusOverride ?? (quality == Quality.Good ? ProtocolTag : "BAD"),
            DataType = tag.DataType
        };
    }

    protected void StopTimers()
    {
        lock (_timerLock)
        {
            try { _lifecycleCts.Cancel(); } catch { }
            foreach (var t in _timers)
            {
                try { t.Dispose(); } catch { }
            }
            _timers.Clear();
        }
    }

    protected void ResetFailureCounter()
    {
        Interlocked.Exchange(ref _consecutiveFailures, 0);
        _nextReconnectAtUtc = DateTimeOffset.MinValue;
    }

    public override async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        StopTimers();
        try { await DisconnectAsync(CancellationToken.None).ConfigureAwait(false); } catch { }
        try { _lifecycleCts.Dispose(); } catch { }
    }
}
