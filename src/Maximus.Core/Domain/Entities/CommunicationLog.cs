namespace Maximus.Core.Domain.Entities;

/// <summary>CommunicationLog table entity.</summary>
public class CommunicationLog : EntityBase
{
    public string ServerId { get; set; } = string.Empty;
    public string? DeviceKey { get; set; }
    /// <summary>Inbound/Outbound</summary>
    public string Direction { get; set; } = string.Empty;
    /// <summary>Connect/Subscribe/Read/Reconnect/Error</summary>
    public string Category { get; set; } = string.Empty;
    public string? Detail { get; set; }
    public bool Success { get; set; }
    public long? DurationMs { get; set; }
    public DateTimeOffset OccurredUtc { get; set; }
}
