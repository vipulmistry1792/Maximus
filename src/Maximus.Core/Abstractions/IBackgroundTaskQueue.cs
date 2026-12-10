////using Maximus.Core.Domain;

////namespace Maximus.Core.Abstractions;

/////// <summary>
/////// Bounded producer/consumer queue (System.Threading.Channels) decoupling OPC
/////// acquisition from persistence. Backpressure protects memory under DB slowness.
/////// </summary>
////public interface IBackgroundTaskQueue
////{
////    ValueTask EnqueueAsync(TagReading reading, CancellationToken ct);
////    IAsyncEnumerable<TagReading> DequeueAllAsync(CancellationToken ct);
////    int Count { get; }
////    int Capacity { get; }
////}
//using Maximus.Core.Domain;

//namespace Maximus.Core.Abstractions;

///// <summary>
///// Bounded producer/consumer queue between the OPC providers and the batch writer.
///// </summary>
//public interface IBackgroundTaskQueue
//{
//    int Capacity { get; }
//    int Count { get; }

//    ValueTask EnqueueAsync(TagReading reading, CancellationToken ct);

//    /// <summary>
//    /// Synchronous, order-preserving enqueue. Returns false when the channel is full.
//    ///
//    /// <para>Added 2026-07-23. The OPC callback used to discard the ValueTask returned by
//    /// <see cref="EnqueueAsync"/>. Under backpressure that reorders readings � and a trigger tag
//    /// whose 0 and 1 arrive out of order produces no rising edge, so the batch record is never
//    /// written. TryWrite completes inline and therefore preserves the order in which the provider
//    /// raised the values.</para>
//    /// </summary>
//    bool TryEnqueue(TagReading reading);

//    IAsyncEnumerable<TagReading> DequeueAllAsync(CancellationToken ct);
//}
//using MFIC.Core.Domain;

//namespace MFIC.Core.Abstractions;

///// <summary>
///// Bounded producer/consumer queue (System.Threading.Channels) decoupling OPC
///// acquisition from persistence. Backpressure protects memory under DB slowness.
///// </summary>
//public interface IBackgroundTaskQueue
//{
//    ValueTask EnqueueAsync(TagReading reading, CancellationToken ct);
//    IAsyncEnumerable<TagReading> DequeueAllAsync(CancellationToken ct);
//    int Count { get; }
//    int Capacity { get; }
//}
using Maximus.Core.Domain;


namespace Maximus.Core.Abstractions;

/// <summary>
/// Bounded producer/consumer queue between the OPC providers and the batch writer.
/// </summary>
public interface IBackgroundTaskQueue
{
    int Capacity { get; }
    int Count { get; }

    ValueTask EnqueueAsync(TagReading reading, CancellationToken ct);

    /// <summary>
    /// Synchronous, order-preserving enqueue. Returns false when the channel is full.
    ///
    /// <para>Added 2026-07-23. The OPC callback used to discard the ValueTask returned by
    /// <see cref="EnqueueAsync"/>. Under backpressure that reorders readings � and a trigger tag
    /// whose 0 and 1 arrive out of order produces no rising edge, so the batch record is never
    /// written. TryWrite completes inline and therefore preserves the order in which the provider
    /// raised the values.</para>
    /// </summary>
    bool TryEnqueue(TagReading reading);

    IAsyncEnumerable<TagReading> DequeueAllAsync(CancellationToken ct);
}

