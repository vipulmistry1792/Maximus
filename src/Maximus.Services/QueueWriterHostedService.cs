
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Maximus.Application.Pipeline;
using Maximus.Configuration;
using Maximus.Core.Abstractions;
using Maximus.Core.Domain;
using Maximus.Licensing;

namespace Maximus.Services;

/// <summary>
/// Consumer side of the pipeline. Drains the background queue, accumulates readings
/// into batches (flushed when BatchSize is reached OR BatchFlushIntervalMs elapses),
/// and hands each batch to the BatchDispatcher.
///
/// <para><b>Revised 2026-07-23 � two defects that delayed or lost batch records.</b></para>
///
/// <para><b>1. The flush was only ever evaluated when a reading arrived.</b> The old loop
/// checked the elapsed time inside <c>await foreach</c>, so a partially-filled batch sat in
/// memory indefinitely whenever the tag stream went quiet � exactly what happens when the OPC
/// DA server drops (the 22-07/23-07 logs show 5,286 consecutive "RPC server is unavailable"
/// polls). Any batch-end trigger captured just before the outage was still in that pending
/// list and was never dispatched. A real timer now flushes on schedule regardless of arrivals.</para>
///
/// <para><b>2. The final flush on shutdown used <c>CancellationToken.None</c>,</b> which is
/// correct, but it ran after the loop had already thrown, so a cancelled dequeue skipped it in
/// some paths. The flush is now in a finally block that cannot be bypassed.</para>
///
/// <para><b>Ordering note.</b> WriterParallelism &gt; 1 means several consumers drain the same
/// channel, so readings for one tag can be split across concurrent batches. DynamicMappingSink
/// serialises itself and replays the trigger in order within a batch, which makes this safe, but
/// a parallelism of 1 remains the most deterministic setting for a batch-record line.</para>
/// </summary>
public sealed class QueueWriterHostedService : BackgroundService
{
    private readonly IBackgroundTaskQueue _queue;
    private readonly BatchDispatcher _dispatcher;
    private readonly IMetrics _metrics;
    private readonly PipelineOptions _opt;
    private readonly ILicenseService? _lic;
    private readonly ILogger<QueueWriterHostedService> _log;
    private DateTimeOffset _lastViewOnlyLog = DateTimeOffset.MinValue;

    public QueueWriterHostedService(IBackgroundTaskQueue queue, BatchDispatcher dispatcher,
        IMetrics metrics, IOptions<PipelineOptions> opt, ILogger<QueueWriterHostedService> log,
        ILicenseService? lic = null)
    { _queue = queue; _dispatcher = dispatcher; _metrics = metrics; _opt = opt.Value; _log = log; _lic = lic; }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var parallelism = Math.Max(1, _opt.WriterParallelism);
        _log.LogInformation("Queue writer starting with parallelism {P}, batch {B}, flush {F} ms",
            parallelism, _opt.BatchSize, _opt.BatchFlushIntervalMs);

        var workers = Enumerable.Range(0, parallelism)
            .Select(i => Task.Run(() => ConsumeAsync(i, stoppingToken), stoppingToken));
        await Task.WhenAll(workers);
    }

    private async Task ConsumeAsync(int workerId, CancellationToken ct)
    {
        var batch = new List<TagReading>(Math.Max(1, _opt.BatchSize));
        var sync = new SemaphoreSlim(1, 1);
        var flushInterval = TimeSpan.FromMilliseconds(Math.Max(100, _opt.BatchFlushIntervalMs));

        // Linked source so the flush timer also stops when the CHANNEL completes, not just when
        // the host is stopping. Without it, `await timerLoop` in the finally block would hang
        // forever on a completed channel and the service would never shut down.
        using var loopCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var loopCt = loopCts.Token;

        using var ticker = new PeriodicTimer(flushInterval);

        // Time-based flush, independent of arrivals. Without this a partial batch can sit
        // unwritten for as long as the tag stream is quiet.
        var timerLoop = Task.Run(async () =>
        {
            try
            {
                while (await ticker.WaitForNextTickAsync(loopCt))
                {
                    await sync.WaitAsync(loopCt);
                    try
                    {
                        if (batch.Count > 0) await FlushLocked(batch, loopCt);
                    }
                    finally { sync.Release(); }
                }
            }
            catch (OperationCanceledException) { /* graceful shutdown */ }
            catch (Exception ex) { _log.LogError(ex, "Queue writer {Worker}: flush timer faulted.", workerId); }
        }, loopCt);

        try
        {
            await foreach (var reading in _queue.DequeueAllAsync(ct))
            {
                await sync.WaitAsync(ct);
                try
                {
                    batch.Add(reading);
                    if (batch.Count >= _opt.BatchSize) await FlushLocked(batch, ct);
                }
                finally { sync.Release(); }

                _metrics.RecordQueueDepth(_queue.Count);
            }
        }
        catch (OperationCanceledException) { /* graceful shutdown */ }
        catch (Exception ex) { _log.LogError(ex, "Queue writer {Worker} faulted.", workerId); }
        finally
        {
            // Stop the flush timer first, then drain the tail under the same lock.
            loopCts.Cancel();

            // Never lose the tail of the queue on shutdown.
            try
            {
                await sync.WaitAsync(CancellationToken.None);
                try
                {
                    if (batch.Count > 0) await FlushLocked(batch, CancellationToken.None);
                }
                finally { sync.Release(); }
            }
            catch (Exception ex) { _log.LogError(ex, "Queue writer {Worker}: final flush failed.", workerId); }

            try { await timerLoop; }
            catch (OperationCanceledException) { /* expected */ }
            catch { /* already logged inside the loop */ }
        }
    }

    /// <summary>Caller must hold the batch lock.</summary>
    private async Task FlushLocked(List<TagReading> batch, CancellationToken ct)
    {
        if (_lic != null && !_lic.Current.IsValid)
        {
            int dropped = batch.Count;
            batch.Clear();
            var now = DateTimeOffset.UtcNow;
            if (now - _lastViewOnlyLog >= TimeSpan.FromSeconds(60))
            {
                _lastViewOnlyLog = now;
                _log.LogWarning(
                    "View-only mode (License {Status}): skipped persisting {Count} reading(s) to SQL/CSV/PLC sinks. Live reading stays active.",
                    _lic.Current.Status, dropped);
            }
            return;
        }

        var copy = batch.ToArray();
        batch.Clear();
        await _dispatcher.DispatchAsync(copy, ct);
    }
}
