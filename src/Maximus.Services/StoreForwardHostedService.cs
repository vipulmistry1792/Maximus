using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Maximus.Application.Pipeline;
using Maximus.Configuration;
using Maximus.Core.Abstractions;

namespace Maximus.Services;

/// <summary>
/// Periodically re-drives store-and-forward batches back into the durable sink once
/// the primary database is reachable again. Successful batches are marked forwarded;
/// failing ones are re-scheduled with backoff and eventually dead-lettered by the store.
///
/// <para><b>Revised 2026-07-23.</b> The replay is now flagged, so <c>BatchDispatcher</c> skips
/// sinks marked <see cref="IReplayExcludedSink"/>. Previously a replayed batch was fanned out to
/// <c>DynamicMappingSink</c> as if it were live data: the historical readings were folded into the
/// live per-tag accumulators and the trigger tag was re-evaluated against stale values, so the NEXT
/// batch record could be built from a mixture of two batches, and the remembered trigger level
/// could be overwritten so the next real edge was missed entirely.</para>
/// </summary>
public sealed class StoreForwardHostedService : BackgroundService
{
    private readonly IStoreForwardStore _store;
    private readonly BatchDispatcher _dispatcher;
    private readonly ILogger<StoreForwardHostedService> _log;
    private readonly bool _enabled;

    public StoreForwardHostedService(IStoreForwardStore store, BatchDispatcher dispatcher,
        IOptions<PipelineOptions> opt, ILogger<StoreForwardHostedService> log)
    { _store = store; _dispatcher = dispatcher; _log = log; _enabled = opt.Value.StoreAndForward; }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_enabled) return;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var pending = await _store.DequeueForForwardAsync(50, stoppingToken);
                foreach (var b in pending)
                {
                    try
                    {
                        await _dispatcher.DispatchAsync(b.Readings.ToArray(), stoppingToken, isReplay: true);
                        await _store.MarkForwardedAsync(b.Id, stoppingToken);
                    }
                    catch (Exception ex)
                    {
                        _log.LogWarning(ex, "Store-and-forward replay of batch {BatchId} failed.", b.Id);
                        await _store.MarkFailedAsync(b.Id, ex.Message, stoppingToken);
                    }
                }
                if (pending.Count > 0) _log.LogInformation("Forwarded {Count} store-and-forward batches", pending.Count);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { _log.LogWarning(ex, "Store-and-forward cycle error"); }

            try { await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }
}
