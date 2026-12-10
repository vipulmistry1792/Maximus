namespace Maximus.Core.Domain.Entities;

/// <summary>StoreForwardQueue table entity.</summary>
public class StoreForwardQueue : EntityBase
{
    /// <summary>serialized TagReading batch (JSON)</summary>
    public string Payload { get; set; } = string.Empty;
    public Maximus.Core.Enums.ForwardState State { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset EnqueuedUtc { get; set; }
    public DateTimeOffset? NextAttemptUtc { get; set; }
    public string? LastError { get; set; }
}
