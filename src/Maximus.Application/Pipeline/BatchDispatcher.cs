////using Microsoft.Extensions.Logging;
////using Maximus.Core.Abstractions;
////using Maximus.Core.Domain;

////namespace Maximus.Application.Pipeline;

/////// <summary>
/////// The persistence use-case at the heart of the pipeline. Given a drained batch of
/////// readings it:
///////   1. fans out to every registered sink (CSV, SQL history) in parallel,
///////   2. wraps each sink write in the injected resilience policy (Polly retry +
///////      circuit breaker) supplied by the caller,
///////   3. on exhausted failure of the durable (SQL) sink, hands the batch to
///////      store-and-forward so no data is lost,
///////   4. emits metrics for throughput, latency and store-forward depth.
///////
/////// The concrete resilience policy is passed in as a delegate so this Application
/////// class stays free of any Polly dependency (kept in Infrastructure).
/////// </summary>
////public sealed class BatchDispatcher
////{
////    private readonly IReadOnlyList<ITagDataSink> _sinks;
////    private readonly IStoreForwardStore? _storeForward;
////    private readonly IMetrics _metrics;
////    private readonly ILogger<BatchDispatcher> _log;

////    /// <summary>Executes an async unit of work under the resilience policy. Returns true on success.</summary>
////    public delegate Task<bool> ResilientExecutor(string operation, Func<CancellationToken, Task> action, CancellationToken ct);

////    private readonly ResilientExecutor _execute;

////    public BatchDispatcher(
////        IEnumerable<ITagDataSink> sinks,
////        IMetrics metrics,
////        ResilientExecutor execute,
////        ILogger<BatchDispatcher> log,
////        IStoreForwardStore? storeForward = null)
////    {
////        _sinks = sinks.ToList();
////        _metrics = metrics;
////        _execute = execute;
////        _log = log;
////        _storeForward = storeForward;
////    }

////    /// <summary>Names of sinks that are the durable system of record (failure => store-and-forward).</summary>
////    private static bool IsDurable(ITagDataSink s) => s.Name.Contains("Sql", StringComparison.OrdinalIgnoreCase);

////    public async Task DispatchAsync(IReadOnlyList<TagReading> batch, CancellationToken ct)
////    {
////        if (batch.Count == 0) return;
////        var sw = System.Diagnostics.Stopwatch.StartNew();

////        // Fan out to all sinks in parallel; each protected by the resilience policy.
////        var durableFailed = false;
////        await Parallel.ForEachAsync(_sinks, ct, async (sink, token) =>
////        {
////            var ok = await _execute($"sink:{sink.Name}",
////                t => sink.WriteBatchAsync(batch, t), token);
////            if (!ok && IsDurable(sink))
////            {
////                durableFailed = true;
////                _log.LogWarning("Durable sink {Sink} failed after retries; batch of {Count} will be stored for forward.",
////                    sink.Name, batch.Count);
////            }
////        });

////        // If the durable sink failed and store-and-forward is enabled, persist locally.
////        if (durableFailed && _storeForward is not null)
////        {
////            await _storeForward.PersistAsync(batch, ct);
////            _metrics.IncStoreForward(batch.Count);
////        }
////        else
////        {
////            _metrics.IncPersisted(batch.Count);
////        }

////        sw.Stop();
////        _metrics.RecordBatchLatency(sw.Elapsed.TotalMilliseconds);
////    }
////}
//using Microsoft.Extensions.Logging;
//using Maximus.Core.Abstractions;
//using Maximus.Core.Domain;

//namespace Maximus.Application.Pipeline;

///// <summary>
///// The persistence use-case at the heart of the pipeline. Given a drained batch of
///// readings it:
/////   1. fans out to every registered sink (CSV, SQL history) in parallel,
/////   2. wraps each sink write in the injected resilience policy (Polly retry +
/////      circuit breaker) supplied by the caller,
/////   3. on exhausted failure of the durable (SQL) sink, hands the batch to
/////      store-and-forward so no data is lost,
/////   4. emits metrics for throughput, latency and store-forward depth.
/////
///// The concrete resilience policy is passed in as a delegate so this Application
///// class stays free of any Polly dependency (kept in Infrastructure).
/////
///// <para><b>Revised 2026-07-23.</b> Added the <c>isReplay</c> flag so store-and-forward can
///// re-drive historian data WITHOUT re-driving it through stateful sinks � see
///// <see cref="IReplayExcludedSink"/>. Also fixed the non-volatile cross-thread write of
///// <c>durableFailed</c> inside <c>Parallel.ForEachAsync</c>.</para>
///// </summary>
//public sealed class BatchDispatcher
//{
//    private readonly IReadOnlyList<ITagDataSink> _sinks;
//    private readonly IStoreForwardStore? _storeForward;
//    private readonly IMetrics _metrics;
//    private readonly ILogger<BatchDispatcher> _log;

//    /// <summary>Executes an async unit of work under the resilience policy. Returns true on success.</summary>
//    public delegate Task<bool> ResilientExecutor(string operation, Func<CancellationToken, Task> action, CancellationToken ct);

//    private readonly ResilientExecutor _execute;

//    public BatchDispatcher(
//        IEnumerable<ITagDataSink> sinks,
//        IMetrics metrics,
//        ResilientExecutor execute,
//        ILogger<BatchDispatcher> log,
//        IStoreForwardStore? storeForward = null)
//    {
//        _sinks = sinks.ToList();
//        _metrics = metrics;
//        _execute = execute;
//        _log = log;
//        _storeForward = storeForward;
//    }

//    /// <summary>Names of sinks that are the durable system of record (failure => store-and-forward).</summary>
//    private static bool IsDurable(ITagDataSink s) => s.Name.Contains("Sql", StringComparison.OrdinalIgnoreCase);

//    /// <param name="isReplay">
//    /// true when the batch is being re-driven from the store-and-forward queue. Sinks marked
//    /// <see cref="IReplayExcludedSink"/> are skipped, because feeding historical readings into a
//    /// live batch state machine produces batch records built from a mixture of two batches.
//    /// </param>
//    public async Task DispatchAsync(IReadOnlyList<TagReading> batch, CancellationToken ct, bool isReplay = false)
//    {
//        if (batch.Count == 0) return;
//        var sw = System.Diagnostics.Stopwatch.StartNew();

//        var targets = isReplay
//            ? _sinks.Where(s => s is not IReplayExcludedSink).ToList()
//            : _sinks;

//        if (isReplay && targets.Count != _sinks.Count)
//        {
//            _log.LogDebug("Replay of {Count} reading(s): skipping {Skipped} stateful sink(s).",
//                batch.Count, _sinks.Count - targets.Count);
//        }

//        // Fan out to all sinks in parallel; each protected by the resilience policy.
//        // Interlocked because the lambda body runs on pool threads.
//        var durableFailures = 0;
//        await Parallel.ForEachAsync(targets, ct, async (sink, token) =>
//        {
//            var ok = await _execute($"sink:{sink.Name}",
//                t => sink.WriteBatchAsync(batch, t), token);
//            if (!ok && IsDurable(sink))
//            {
//                Interlocked.Increment(ref durableFailures);
//                _log.LogWarning("Durable sink {Sink} failed after retries; batch of {Count} will be stored for forward.",
//                    sink.Name, batch.Count);
//            }
//        });

//        // If the durable sink failed and store-and-forward is enabled, persist locally.
//        // Never re-persist a batch that is ITSELF a replay: that is an infinite growth loop.
//        if (Volatile.Read(ref durableFailures) > 0 && _storeForward is not null && !isReplay)
//        {
//            await _storeForward.PersistAsync(batch, ct);
//            _metrics.IncStoreForward(batch.Count);
//        }
//        else
//        {
//            _metrics.IncPersisted(batch.Count);
//        }

//        sw.Stop();
//        _metrics.RecordBatchLatency(sw.Elapsed.TotalMilliseconds);
//    }
//}
//using Microsoft.Extensions.Logging;
//using MFIC.Core.Abstractions;
//using MFIC.Core.Domain;

//namespace MFIC.Application.Pipeline;

///// <summary>
///// The persistence use-case at the heart of the pipeline. Given a drained batch of
///// readings it:
/////   1. fans out to every registered sink (CSV, SQL history) in parallel,
/////   2. wraps each sink write in the injected resilience policy (Polly retry +
/////      circuit breaker) supplied by the caller,
/////   3. on exhausted failure of the durable (SQL) sink, hands the batch to
/////      store-and-forward so no data is lost,
/////   4. emits metrics for throughput, latency and store-forward depth.
/////
///// The concrete resilience policy is passed in as a delegate so this Application
///// class stays free of any Polly dependency (kept in Infrastructure).
///// </summary>
//public sealed class BatchDispatcher
//{
//    private readonly IReadOnlyList<ITagDataSink> _sinks;
//    private readonly IStoreForwardStore? _storeForward;
//    private readonly IMetrics _metrics;
//    private readonly ILogger<BatchDispatcher> _log;

//    /// <summary>Executes an async unit of work under the resilience policy. Returns true on success.</summary>
//    public delegate Task<bool> ResilientExecutor(string operation, Func<CancellationToken, Task> action, CancellationToken ct);

//    private readonly ResilientExecutor _execute;

//    public BatchDispatcher(
//        IEnumerable<ITagDataSink> sinks,
//        IMetrics metrics,
//        ResilientExecutor execute,
//        ILogger<BatchDispatcher> log,
//        IStoreForwardStore? storeForward = null)
//    {
//        _sinks = sinks.ToList();
//        _metrics = metrics;
//        _execute = execute;
//        _log = log;
//        _storeForward = storeForward;
//    }

//    /// <summary>Names of sinks that are the durable system of record (failure => store-and-forward).</summary>
//    private static bool IsDurable(ITagDataSink s) => s.Name.Contains("Sql", StringComparison.OrdinalIgnoreCase);

//    public async Task DispatchAsync(IReadOnlyList<TagReading> batch, CancellationToken ct)
//    {
//        if (batch.Count == 0) return;
//        var sw = System.Diagnostics.Stopwatch.StartNew();

//        // Fan out to all sinks in parallel; each protected by the resilience policy.
//        var durableFailed = false;
//        await Parallel.ForEachAsync(_sinks, ct, async (sink, token) =>
//        {
//            var ok = await _execute($"sink:{sink.Name}",
//                t => sink.WriteBatchAsync(batch, t), token);
//            if (!ok && IsDurable(sink))
//            {
//                durableFailed = true;
//                _log.LogWarning("Durable sink {Sink} failed after retries; batch of {Count} will be stored for forward.",
//                    sink.Name, batch.Count);
//            }
//        });

//        // If the durable sink failed and store-and-forward is enabled, persist locally.
//        if (durableFailed && _storeForward is not null)
//        {
//            await _storeForward.PersistAsync(batch, ct);
//            _metrics.IncStoreForward(batch.Count);
//        }
//        else
//        {
//            _metrics.IncPersisted(batch.Count);
//        }

//        sw.Stop();
//        _metrics.RecordBatchLatency(sw.Elapsed.TotalMilliseconds);
//    }
//}
using Maximus.Configuration;
using Maximus.Core.Abstractions;
using Maximus.Core.Domain;

using Microsoft.Extensions.Logging;

namespace Maximus.Application.Pipeline;

/// <summary>
/// The persistence use-case at the heart of the pipeline. Given a drained batch of
/// readings it:
///   1. fans out to every registered sink (CSV, SQL history) in parallel,
///   2. wraps each sink write in the injected resilience policy (Polly retry +
///      circuit breaker) supplied by the caller,
///   3. on exhausted failure of the durable (SQL) sink, hands the batch to
///      store-and-forward so no data is lost,
///   4. emits metrics for throughput, latency and store-forward depth.
///
/// The concrete resilience policy is passed in as a delegate so this Application
/// class stays free of any Polly dependency (kept in Infrastructure).
///
/// <para><b>Revised 2026-07-23.</b> Added the <c>isReplay</c> flag so store-and-forward can
/// re-drive historian data WITHOUT re-driving it through stateful sinks � see
/// <see cref="IReplayExcludedSink"/>. Also fixed the non-volatile cross-thread write of
/// <c>durableFailed</c> inside <c>Parallel.ForEachAsync</c>.</para>
/// </summary>
public sealed class BatchDispatcher
{
    private readonly IReadOnlyList<ITagDataSink> _sinks;
    private readonly IStoreForwardStore? _storeForward;
    private readonly IMetrics _metrics;
    private readonly ILogger<BatchDispatcher> _log;
    private readonly PipelineOptions _options;
    /// <summary>Executes an async unit of work under the resilience policy. Returns true on success.</summary>
    public delegate Task<bool> ResilientExecutor(string operation, Func<CancellationToken, Task> action, CancellationToken ct);

    private readonly ResilientExecutor _execute;

    public BatchDispatcher(
        IEnumerable<ITagDataSink> sinks,
        IMetrics metrics,
        ResilientExecutor execute,
        ILogger<BatchDispatcher> log,
        PipelineOptions options,
        IStoreForwardStore? storeForward = null)
    {
        _sinks = sinks.ToList();
        _metrics = metrics;
        _execute = execute;
        _log = log;
        _options = options;
        _storeForward = storeForward;
    }

    /// <summary>Names of sinks that are the durable system of record (failure => store-and-forward).</summary>
    private static bool IsDurable(ITagDataSink s) => s.Name.Contains("Sql", StringComparison.OrdinalIgnoreCase);

    /// <param name="isReplay">
    /// true when the batch is being re-driven from the store-and-forward queue. Sinks marked
    /// <see cref="IReplayExcludedSink"/> are skipped, because feeding historical readings into a
    /// live batch state machine produces batch records built from a mixture of two batches.
    /// </param>
    public async Task DispatchAsync(IReadOnlyList<TagReading> batch, CancellationToken ct, bool isReplay = false)
    {
        if (batch.Count == 0) return;
        var sw = System.Diagnostics.Stopwatch.StartNew();

        var targets = isReplay
            ? _sinks.Where(s => s is not IReplayExcludedSink).ToList()
            : _sinks;

        if (isReplay && targets.Count != _sinks.Count)
        {
            _log.LogDebug("Replay of {Count} reading(s): skipping {Skipped} stateful sink(s).",
                batch.Count, _sinks.Count - targets.Count);
        }

        // Fan out to all sinks in parallel; each protected by the resilience policy.
        // Interlocked because the lambda body runs on pool threads.
        var durableFailures = 0;
        await Parallel.ForEachAsync(targets, ct, async (sink, token) =>
        {
            var ok = await _execute($"sink:{sink.Name}",
                t => sink.WriteBatchAsync(batch, t), token);
            if (!ok && IsDurable(sink))
            {
                Interlocked.Increment(ref durableFailures);
                _log.LogWarning("Durable sink {Sink} failed after retries; batch of {Count} will be stored for forward.",
                    sink.Name, batch.Count);
            }
        });

        // If the durable sink failed and store-and-forward is enabled, persist locally.
        // Never re-persist a batch that is ITSELF a replay: that is an infinite growth loop.
        //if (Volatile.Read(ref durableFailures) > 0 && _storeForward is not null && !isReplay)
        //{
        //    await _storeForward.PersistAsync(batch, ct);
        //    _metrics.IncStoreForward(batch.Count);
        //}
        //else
        //{
        //    _metrics.IncPersisted(batch.Count);
        //}
        if (Volatile.Read(ref durableFailures) > 0 &&
            _options.StoreForwardEnabled &&
            _storeForward is not null &&
            !isReplay)
        {
            _log.LogWarning(
                "Durable sink failed after retries; storing batch of {Count} readings for forward.",
                batch.Count);

            await _storeForward.PersistAsync(batch, ct);
            _metrics.IncStoreForward(batch.Count);
        }
        else
        {
            if (Volatile.Read(ref durableFailures) > 0 && !_options.StoreForwardEnabled)
            {
                _log.LogError(
                    "Durable sink failed after retries for batch of {Count} readings. " +
                    "Store-and-forward is DISABLED; batch will not be persisted locally.",
                    batch.Count);
            }

            _metrics.IncPersisted(batch.Count);
        }
        sw.Stop();
        _metrics.RecordBatchLatency(sw.Elapsed.TotalMilliseconds);
    }
}
