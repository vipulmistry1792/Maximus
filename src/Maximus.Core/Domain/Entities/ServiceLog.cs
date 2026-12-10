namespace Maximus.Core.Domain.Entities;

/// <summary>ServiceLog table entity.</summary>
public class ServiceLog : EntityBase
{
    public string Level { get; set; } = string.Empty;
    public string? Category { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? Exception { get; set; }
    public string? MachineName { get; set; }
    public DateTimeOffset OccurredUtc { get; set; }
}
