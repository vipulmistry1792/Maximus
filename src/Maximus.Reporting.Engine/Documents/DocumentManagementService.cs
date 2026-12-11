using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Maximus.Reporting.Engine.Reports;

namespace Maximus.Reporting.Engine.Documents
{
    /// <summary>
    /// Controlled SOP / Validation Document Management service enforcing revision control,
    /// automatic superseding of prior revisions upon approval, retention dates, SHA-256
    /// integrity checks on read/download, and immutable access audit trails.
    /// </summary>
    public sealed class DocumentManagementService
    {
        private readonly ConcurrentDictionary<string, List<ControlledDocumentRecord>> _docs =
            new ConcurrentDictionary<string, List<ControlledDocumentRecord>>(StringComparer.OrdinalIgnoreCase);

        private readonly ConcurrentQueue<DocumentAccessAuditRecord> _accessLog = new();
        private long _nextId = 1;

        public ControlledDocumentRecord CreateDraftRevision(ControlledDocumentUpload upload)
        {
            if (upload == null) throw new ArgumentNullException(nameof(upload));
            if (string.IsNullOrWhiteSpace(upload.DocumentKey))
                throw new ArgumentException("DocumentKey is required.", nameof(upload));
            if (string.IsNullOrWhiteSpace(upload.CreatedBy))
                throw new ArgumentException("CreatedBy user identity is required.", nameof(upload));
            if (upload.FileBytes == null || upload.FileBytes.Length == 0)
                throw new ArgumentException("FileBytes cannot be empty.", nameof(upload));

            var revisions = _docs.GetOrAdd(upload.DocumentKey.Trim(), _ => new List<ControlledDocumentRecord>());
            lock (revisions)
            {
                int nextRev = revisions.Count == 0 ? 1 : revisions.Max(r => r.Revision) + 1;
                var rec = new ControlledDocumentRecord
                {
                    Id = System.Threading.Interlocked.Increment(ref _nextId),
                    DocumentKey = upload.DocumentKey.Trim(),
                    Title = string.IsNullOrWhiteSpace(upload.Title) ? upload.DocumentKey : upload.Title.Trim(),
                    Category = string.IsNullOrWhiteSpace(upload.Category) ? "SOP" : upload.Category.Trim(),
                    EquipmentCode = upload.EquipmentCode?.Trim(),
                    Revision = nextRev,
                    Status = DocumentLifecycleStatus.Draft,
                    RetentionYears = Math.Max(1, upload.RetentionYears),
                    FileName = upload.FileName,
                    ContentType = upload.ContentType,
                    FileBytes = (byte[])upload.FileBytes.Clone(),
                    Sha256Hex = UniversalReportFactory.ComputeSha256(upload.FileBytes),
                    SiteConfigurationId = upload.SiteConfigurationId,
                    CreatedBy = upload.CreatedBy.Trim(),
                    CreatedAtUtc = DateTimeOffset.UtcNow
                };

                revisions.Add(rec);
                return rec;
            }
        }

        public ControlledDocumentRecord ApproveAndMakeEffective(
            string documentKey,
            int revision,
            string approvedBy,
            DateTimeOffset? effectiveFromUtc = null)
        {
            if (string.IsNullOrWhiteSpace(approvedBy))
                throw new ArgumentException("Approver identity is required.", nameof(approvedBy));

            if (!_docs.TryGetValue(documentKey.Trim(), out var revisions))
                throw new KeyNotFoundException($"Document '{documentKey}' not found.");

            lock (revisions)
            {
                var target = revisions.FirstOrDefault(r => r.Revision == revision)
                             ?? throw new KeyNotFoundException($"Document '{documentKey}' Rev {revision} not found.");

                if (target.Status == DocumentLifecycleStatus.Effective)
                    return target;

                foreach (var prior in revisions.Where(r => r.Status == DocumentLifecycleStatus.Effective))
                    prior.Status = DocumentLifecycleStatus.Superseded;

                var now = DateTimeOffset.UtcNow;
                target.Status = DocumentLifecycleStatus.Effective;
                target.EffectiveFromUtc = effectiveFromUtc ?? now;
                target.RetainUntilUtc = target.EffectiveFromUtc.Value.AddYears(target.RetentionYears);
                target.ApprovedBy = approvedBy.Trim();
                target.ApprovedAtUtc = now;

                _accessLog.Enqueue(new DocumentAccessAuditRecord
                {
                    DocumentId = target.Id,
                    DocumentKey = target.DocumentKey,
                    Revision = target.Revision,
                    UserName = target.ApprovedBy,
                    Action = "Approve",
                    AccessChannel = "System",
                    AccessedAtUtc = now
                });

                return target;
            }
        }

        public ControlledDocumentRecord AccessVerifiedDocument(
            string documentKey,
            int? revision,
            string userName,
            string action = "Download",
            string channel = "Web")
        {
            if (string.IsNullOrWhiteSpace(userName))
                throw new ArgumentException("UserName is required for document access audit.", nameof(userName));

            if (!_docs.TryGetValue(documentKey.Trim(), out var revisions))
                throw new KeyNotFoundException($"Document '{documentKey}' not found.");

            ControlledDocumentRecord? target;
            lock (revisions)
            {
                target = revision.HasValue
                    ? revisions.FirstOrDefault(r => r.Revision == revision.Value)
                    : revisions.FirstOrDefault(r => r.Status == DocumentLifecycleStatus.Effective)
                      ?? revisions.OrderByDescending(r => r.Revision).FirstOrDefault();
            }

            if (target == null)
                throw new KeyNotFoundException($"Document '{documentKey}' has no matching revision.");

            var actualSha = UniversalReportFactory.ComputeSha256(target.FileBytes);
            if (!string.Equals(actualSha, target.Sha256Hex, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"SHA-256 integrity failure on '{target.DocumentKey}' Rev {target.Revision}.");

            _accessLog.Enqueue(new DocumentAccessAuditRecord
            {
                DocumentId = target.Id,
                DocumentKey = target.DocumentKey,
                Revision = target.Revision,
                UserName = userName.Trim(),
                Action = action,
                AccessChannel = channel,
                AccessedAtUtc = DateTimeOffset.UtcNow
            });

            return target;
        }

        public IReadOnlyList<ControlledDocumentRecord> ListAll(long? siteId = null)
        {
            var result = new List<ControlledDocumentRecord>();
            foreach (var kv in _docs)
            {
                lock (kv.Value)
                {
                    result.AddRange(kv.Value.Where(d => !siteId.HasValue || d.SiteConfigurationId == null || d.SiteConfigurationId == siteId.Value));
                }
            }
            return result.OrderBy(d => d.DocumentKey).ThenByDescending(d => d.Revision).ToList();
        }

        public IReadOnlyList<ControlledDocumentRecord> LookupByEquipment(string equipmentCode)
        {
            if (string.IsNullOrWhiteSpace(equipmentCode))
                return Array.Empty<ControlledDocumentRecord>();

            var code = equipmentCode.Trim();
            return ListAll()
                .Where(d => string.Equals(d.EquipmentCode, code, StringComparison.OrdinalIgnoreCase) &&
                            d.Status == DocumentLifecycleStatus.Effective)
                .ToList();
        }

        public IReadOnlyList<DocumentAccessAuditRecord> GetAccessAudit(string? documentKey = null) =>
            string.IsNullOrWhiteSpace(documentKey)
                ? _accessLog.ToList()
                : _accessLog.Where(a => a.DocumentKey.Equals(documentKey!.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
    }
}
