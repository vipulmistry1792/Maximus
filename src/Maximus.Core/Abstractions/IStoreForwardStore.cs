using Maximus.Core.Domain;

namespace Maximus.Core.Abstractions;

/// <summary>
/// Durable local buffer used when the primary database is unreachable. Batches are
/// persisted here and forwarded when connectivity returns; exhausted batches move
/// to the dead-letter queue.
/// </summary>
public interface IStoreForwardStore
{
    Task PersistAsync(IReadOnlyList<TagReading> batch, CancellationToken ct);
    Task<IReadOnlyList<StoredBatch>> DequeueForForwardAsync(int max, CancellationToken ct);
    Task MarkForwardedAsync(long id, CancellationToken ct);
    Task MarkFailedAsync(long id, string error, CancellationToken ct);
    Task DeadLetterAsync(long id, string reason, CancellationToken ct);
    Task<int> PendingCountAsync(CancellationToken ct);
}

public sealed record StoredBatch(long Id, IReadOnlyList<TagReading> Readings, int Attempts);
