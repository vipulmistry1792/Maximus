namespace Maximus.Core.Domain.Entities;

/// <summary>EventHistory table entity.</summary>
public class EventHistory : EntityBase
{
    public string Source { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public int Severity { get; set; }
    public DateTimeOffset OccurredUtc { get; set; }
}
