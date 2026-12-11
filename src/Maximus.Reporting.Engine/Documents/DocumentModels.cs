using System;

namespace Maximus.Reporting.Engine.Documents
{
    public enum DocumentLifecycleStatus
    {
        Draft,
        InReview,
        Effective,
        Superseded,
        Retired
    }

    public sealed class ControlledDocumentUpload
    {
        public string DocumentKey { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Category { get; set; } = "SOP"; // SOP | Validation | Manual | BMR_Spec | Certificate
        public string? EquipmentCode { get; set; }
        public int RetentionYears { get; set; } = 7;
        public long? SiteConfigurationId { get; set; }
        public string FileName { get; set; } = string.Empty;
        public string ContentType { get; set; } = "application/pdf";
        public byte[] FileBytes { get; set; } = Array.Empty<byte>();
        public string CreatedBy { get; set; } = string.Empty;
    }

    public sealed class ControlledDocumentRecord
    {
        public long Id { get; set; }
        public string DocumentKey { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Category { get; set; } = "SOP";
        public string? EquipmentCode { get; set; }
        public int Revision { get; set; } = 1;
        public DocumentLifecycleStatus Status { get; set; } = DocumentLifecycleStatus.Draft;
        public DateTimeOffset? EffectiveFromUtc { get; set; }
        public int RetentionYears { get; set; } = 7;
        public DateTimeOffset? RetainUntilUtc { get; set; }
        public string FileName { get; set; } = string.Empty;
        public string ContentType { get; set; } = "application/pdf";
        public byte[] FileBytes { get; set; } = Array.Empty<byte>();
        public string Sha256Hex { get; set; } = string.Empty;
        public long? SiteConfigurationId { get; set; }
        public string CreatedBy { get; set; } = string.Empty;
        public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
        public string? ApprovedBy { get; set; }
        public DateTimeOffset? ApprovedAtUtc { get; set; }
    }

    public sealed class DocumentAccessAuditRecord
    {
        public long DocumentId { get; set; }
        public string DocumentKey { get; set; } = string.Empty;
        public int Revision { get; set; }
        public string UserName { get; set; } = string.Empty;
        public string Action { get; set; } = "View"; // View | Download | Print | Approve
        public string AccessChannel { get; set; } = "Web";
        public DateTimeOffset AccessedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    }
}
