namespace Maximus.Core.Domain.Entities;

/// <summary>BatchSummary table entity.</summary>
public class BatchSummary : EntityBase
{
    public string BatchId { get; set; } = string.Empty;
    public double? LotNo { get; set; }
    public double? ChargeNo { get; set; }
    public string RunningMode { get; set; } = string.Empty;
    public string Device { get; set; } = string.Empty;
    public DateTimeOffset? PathStartTimeUtc { get; set; }
    public double? Minimum { get; set; }
    public double? Maximum { get; set; }
    public double? Average { get; set; }
    public string? Units { get; set; }
}
