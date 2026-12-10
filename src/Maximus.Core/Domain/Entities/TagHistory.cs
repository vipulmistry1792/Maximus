namespace Maximus.Core.Domain.Entities;

/// <summary>TagHistory table entity.</summary>
public class TagHistory : EntityBase
{
    public string Machine { get; set; } = string.Empty;
    public string TagName { get; set; } = string.Empty;
    /// <summary>numeric value (null if non-numeric)</summary>
    public double? Value { get; set; }
    /// <summary>raw string form</summary>
    public string? StringValue { get; set; }
    public Maximus.Core.Enums.Quality Quality { get; set; }
    public DateTimeOffset SourceTimestampUtc { get; set; }
    public DateTimeOffset ServerTimestampUtc { get; set; }
    public string Status { get; set; } = string.Empty;
}
