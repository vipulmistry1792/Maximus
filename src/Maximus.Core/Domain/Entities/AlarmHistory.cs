namespace Maximus.Core.Domain.Entities;

/// <summary>AlarmHistory table entity.</summary>
public class AlarmHistory : EntityBase
{
    public string Machine { get; set; } = string.Empty;
    public string? TagName { get; set; }
    public string? AlarmClass { get; set; }
    public string Message { get; set; } = string.Empty;
    /// <summary>raw WinCC-compatible alarm state</summary>
    public int State { get; set; }
    public int Priority { get; set; }
    public DateTimeOffset RaisedUtc { get; set; }
    public DateTimeOffset? ClearedUtc { get; set; }
    public string? AckedBy { get; set; }
    public DateTimeOffset? AckedUtc { get; set; }
}
