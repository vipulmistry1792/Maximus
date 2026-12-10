namespace Maximus.Core.Domain.Entities;

/// <summary>Common auditing columns for every persisted entity.</summary>
public abstract class EntityBase
{
    public long Id { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? CreatedBy { get; set; }
}
