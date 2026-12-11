using System;
using System.Collections.Generic;

namespace Maximus.Reporting.Engine.Compliance
{
    public sealed class AuditChainRecord
    {
        public long Id { get; set; }
        public string UserName { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
        public string? Reason { get; set; }
        public string? OldValue { get; set; }
        public string? NewValue { get; set; }
        public string? Comment { get; set; }
        public string? ElectronicSignature { get; set; }
        public string SignatureHash { get; set; } = string.Empty;
        public string? PreviousHash { get; set; }
        public DateTimeOffset TimestampUtc { get; set; } = DateTimeOffset.UtcNow;
    }

    public sealed class AuditChainVerificationResult
    {
        public bool IsValid { get; set; }
        public int TotalRecordsChecked { get; set; }
        public long? FirstBrokenRecordId { get; set; }
        public string Message { get; set; } = string.Empty;
    }

    public sealed class SignatureRequest
    {
        public string ReportKey { get; set; } = string.Empty;
        public string ScopeKey { get; set; } = string.Empty;
        public string TemplateKey { get; set; } = string.Empty;
        public int TemplateRevision { get; set; } = 1;
        public int StepNumber { get; set; } = 1;
        public string RoleName { get; set; } = string.Empty;
        public string Decision { get; set; } = "Signed"; // Signed | Rejected
        public string SignedByUser { get; set; } = string.Empty;
        public string? SignedByFullName { get; set; }
        public string SignatureMeaning { get; set; } = string.Empty;
        public string ReasonForSigning { get; set; } = string.Empty;
        public string AuthMethod { get; set; } = "Password";
        public string RecordSha256 { get; set; } = string.Empty;
    }

    public sealed class SignatureRecord
    {
        public int StepNumber { get; set; }
        public string RoleName { get; set; } = string.Empty;
        public string Decision { get; set; } = "Signed";
        public string SignedByUser { get; set; } = string.Empty;
        public string? SignedByFullName { get; set; }
        public string SignatureMeaning { get; set; } = string.Empty;
        public string ReasonForSigning { get; set; } = string.Empty;
        public string AuthMethod { get; set; } = "Password";
        public string RecordSha256 { get; set; } = string.Empty;
        public string SignatureHash { get; set; } = string.Empty;
        public string? PreviousHash { get; set; }
        public DateTimeOffset SignedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    }

    public sealed class ReportApprovalState
    {
        public string ReportKey { get; set; } = string.Empty;
        public string ScopeKey { get; set; } = string.Empty;
        public string TemplateKey { get; set; } = string.Empty;
        public int TemplateRevision { get; set; } = 1;
        public int CurrentStep { get; set; } = 1;
        public int TotalSteps { get; set; } = 2;
        public string Status { get; set; } = "Pending"; // Pending | InReview | Approved | Rejected
        public bool IsLocked { get; set; }
        public List<SignatureRecord> Signatures { get; set; } = new();
    }

    public sealed class ImmutableSnapshotRecord
    {
        public string ReportKey { get; set; } = string.Empty;
        public string ScopeKey { get; set; } = string.Empty;
        public string TemplateKey { get; set; } = string.Empty;
        public int TemplateRevision { get; set; } = 1;
        public string FileFormat { get; set; } = "PDFA";
        public byte[] ContentBytes { get; set; } = Array.Empty<byte>();
        public string Sha256Hex { get; set; } = string.Empty;
        public string ApprovedBy { get; set; } = string.Empty;
        public string ApprovedMeaning { get; set; } = string.Empty;
        public DateTimeOffset ApprovedAtUtc { get; set; } = DateTimeOffset.UtcNow;
        public bool IsLocked { get; set; } = true;
    }
}
