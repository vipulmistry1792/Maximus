namespace Maximus.Core.Domain.Entities;

/// <summary>BatchHistory table entity.</summary>
public class BatchHistory : EntityBase
{
    public string BatchId { get; set; } = string.Empty;
    public string RecipeType { get; set; } = string.Empty;
    public string? RecipeName { get; set; }
    public DateTimeOffset? StartTimeUtc { get; set; }
    public DateTimeOffset? EndTimeUtc { get; set; }
    public string? CheckedBy { get; set; }
    public string? ApprovedBy { get; set; }
    public double? LotNo { get; set; }
    public double? ChargeNo { get; set; }
    public string? ExecStatus { get; set; }
    public string? AlarmStatus { get; set; }
}
