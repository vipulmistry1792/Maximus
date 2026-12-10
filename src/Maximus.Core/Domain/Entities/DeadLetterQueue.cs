namespace Maximus.Core.Domain.Entities;

/// <summary>DeadLetterQueue table entity.</summary>
public class DeadLetterQueue : EntityBase
{
    /// <summary>serialized failed batch (JSON)</summary>
    public string Payload { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public int Attempts { get; set; }
    public DateTimeOffset FirstFailedUtc { get; set; }
    public DateTimeOffset LastFailedUtc { get; set; }
}
