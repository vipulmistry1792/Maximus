////using System.Threading.Channels;
////using Maximus.Core.Abstractions;
////using Maximus.Core.Domain;

////namespace Maximus.Infrastructure.Queue;

/////// <summary>
/////// Bounded, thread-safe producer/consumer queue backed by System.Threading.Channels.
/////// Multiple OPC providers (producers) enqueue; the batch writer(s) (consumers) drain.
/////// FullMode=Wait applies backpressure so a slow database cannot exhaust memory.
/////// </summary>
////public sealed class BackgroundTaskQueue : IBackgroundTaskQueue
////{
////    private readonly Channel<TagReading> _channel;
////    public int Capacity { get; }

////    public BackgroundTaskQueue(int capacity)
////    {
////        Capacity = capacity;
////        _channel = Channel.CreateBounded<TagReading>(new BoundedChannelOptions(capacity)
////        {
////            FullMode = BoundedChannelFullMode.Wait,
////            SingleReader = false,
////            SingleWriter = false
////        });
////    }

////    public ValueTask EnqueueAsync(TagReading reading, CancellationToken ct)
////        => _channel.Writer.WriteAsync(reading, ct);

////    public IAsyncEnumerable<TagReading> DequeueAllAsync(CancellationToken ct)
////        => _channel.Reader.ReadAllAsync(ct);

////    public int Count => _channel.Reader.CanCount ? _channel.Reader.Count : -1;
////}
//using System.Threading.Channels;
//using Maximus.Core.Abstractions;
//using Maximus.Core.Domain;

//namespace Maximus.Infrastructure.Queue;

///// <summary>
///// Bounded, thread-safe producer/consumer queue backed by System.Threading.Channels.
///// Multiple OPC providers (producers) enqueue; the batch writer(s) (consumers) drain.
///// FullMode=Wait applies backpressure so a slow database cannot exhaust memory.
/////
///// <para><b>Revised 2026-07-23.</b> Exposes <see cref="TryEnqueue"/> so the OPC callback can
///// enqueue synchronously and in order. See <see cref="IBackgroundTaskQueue.TryEnqueue"/> for why
///// ordering is load-bearing for batch-end detection.</para>
///// </summary>
//public sealed class BackgroundTaskQueue : IBackgroundTaskQueue
//{
//    private readonly Channel<TagReading> _channel;
//    public int Capacity { get; }

//    public BackgroundTaskQueue(int capacity)
//    {
//        Capacity = capacity;
//        _channel = Channel.CreateBounded<TagReading>(new BoundedChannelOptions(capacity)
//        {
//            FullMode = BoundedChannelFullMode.Wait,
//            SingleReader = false,
//            SingleWriter = false
//        });
//    }

//    public ValueTask EnqueueAsync(TagReading reading, CancellationToken ct)
//        => _channel.Writer.WriteAsync(reading, ct);

//    public bool TryEnqueue(TagReading reading) => _channel.Writer.TryWrite(reading);

//    public IAsyncEnumerable<TagReading> DequeueAllAsync(CancellationToken ct)
//        => _channel.Reader.ReadAllAsync(ct);

//    public int Count => _channel.Reader.CanCount ? _channel.Reader.Count : -1;
//}
//using System.Threading.Channels;
//using MFIC.Core.Abstractions;
//using MFIC.Core.Domain;

//namespace MFIC.Infrastructure.Queue;

///// <summary>
///// Bounded, thread-safe producer/consumer queue backed by System.Threading.Channels.
///// Multiple OPC providers (producers) enqueue; the batch writer(s) (consumers) drain.
///// FullMode=Wait applies backpressure so a slow database cannot exhaust memory.
///// </summary>
//public sealed class BackgroundTaskQueue : IBackgroundTaskQueue
//{
//    private readonly Channel<TagReading> _channel;
//    public int Capacity { get; }

//    public BackgroundTaskQueue(int capacity)
//    {
//        Capacity = capacity;
//        _channel = Channel.CreateBounded<TagReading>(new BoundedChannelOptions(capacity)
//        {
//            FullMode = BoundedChannelFullMode.Wait,
//            SingleReader = false,
//            SingleWriter = false
//        });
//    }

//    public ValueTask EnqueueAsync(TagReading reading, CancellationToken ct)
//        => _channel.Writer.WriteAsync(reading, ct);

//    public IAsyncEnumerable<TagReading> DequeueAllAsync(CancellationToken ct)
//        => _channel.Reader.ReadAllAsync(ct);

//    public int Count => _channel.Reader.CanCount ? _channel.Reader.Count : -1;
//}
using Maximus.Core.Abstractions;
using Maximus.Core.Domain;

using System.Threading.Channels;

namespace Maximus.Infrastructure.Queue;

/// <summary>
/// Bounded, thread-safe producer/consumer queue backed by System.Threading.Channels.
/// Multiple OPC providers (producers) enqueue; the batch writer(s) (consumers) drain.
/// FullMode=Wait applies backpressure so a slow database cannot exhaust memory.
///
/// <para><b>Revised 2026-07-23.</b> Exposes <see cref="TryEnqueue"/> so the OPC callback can
/// enqueue synchronously and in order. See <see cref="IBackgroundTaskQueue.TryEnqueue"/> for why
/// ordering is load-bearing for batch-end detection.</para>
/// </summary>
public sealed class BackgroundTaskQueue : IBackgroundTaskQueue
{
    private readonly Channel<TagReading> _channel;
    public int Capacity { get; }

    public BackgroundTaskQueue(int capacity)
    {
        Capacity = capacity;
        _channel = Channel.CreateBounded<TagReading>(new BoundedChannelOptions(capacity)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = false,
            SingleWriter = false
        });
    }

    public ValueTask EnqueueAsync(TagReading reading, CancellationToken ct)
        => _channel.Writer.WriteAsync(reading, ct);

    public bool TryEnqueue(TagReading reading) => _channel.Writer.TryWrite(reading);

    public IAsyncEnumerable<TagReading> DequeueAllAsync(CancellationToken ct)
        => _channel.Reader.ReadAllAsync(ct);

    public int Count => _channel.Reader.CanCount ? _channel.Reader.Count : -1;
}
