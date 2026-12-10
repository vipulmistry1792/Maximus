namespace Maximus.Core.Domain.Entities;

/// <summary>AuditHistory table entity.</summary>
public class AuditHistory : EntityBase
{
    /// <summary>attributable user (Part 11)</summary>
    public string UserName { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string? Reason { get; set; }
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public string? Comment { get; set; }
    /// <summary>signature meaning / signer</summary>
    public string? ElectronicSignature { get; set; }
    /// <summary>SHA-256 of this record</summary>
    public string SignatureHash { get; set; } = string.Empty;
    /// <summary>hash of prior record (tamper-evident chain)</summary>
    public string? PreviousHash { get; set; }
    public DateTimeOffset TimestampUtc { get; set; }
}
