using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using DevExpress.XtraReports.UI;
using Maximus.Reporting.Engine.Reports;

namespace Maximus.Reporting.Engine.Compliance
{
    /// <summary>
    /// Enforces 21 CFR Part 11 multi-level sign-off sequencing, attributable electronic signature
    /// capture (User + Meaning + Reason), and immutable approved PDF/A snapshot locking.
    /// </summary>
    public sealed class SignatureAndSnapshotService
    {
        private readonly ConcurrentDictionary<string, ReportApprovalState> _instances =
            new ConcurrentDictionary<string, ReportApprovalState>(StringComparer.OrdinalIgnoreCase);

        private readonly ConcurrentDictionary<string, ImmutableSnapshotRecord> _snapshots =
            new ConcurrentDictionary<string, ImmutableSnapshotRecord>(StringComparer.OrdinalIgnoreCase);

        private static string InstanceKey(string reportKey, string scopeKey) =>
            $"{reportKey.Trim()}::{scopeKey.Trim()}";

        public ReportApprovalState GetOrCreateState(
            string reportKey,
            string scopeKey,
            string templateKey,
            int templateRevision,
            int totalSteps = 2)
        {
            var key = InstanceKey(reportKey, scopeKey);
            return _instances.GetOrAdd(key, _ => new ReportApprovalState
            {
                ReportKey = reportKey,
                ScopeKey = scopeKey,
                TemplateKey = templateKey,
                TemplateRevision = templateRevision,
                CurrentStep = 1,
                TotalSteps = Math.Max(1, totalSteps),
                Status = "Pending"
            });
        }

        public SignatureRecord ApplySignature(
            SignatureRequest request,
            int totalSteps = 2)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (string.IsNullOrWhiteSpace(request.SignedByUser))
                throw new ArgumentException("Individual user identity (SignedByUser) is required (21 CFR Part 11).", nameof(request));
            if (string.IsNullOrWhiteSpace(request.SignatureMeaning))
                throw new ArgumentException("SignatureMeaning is required (21 CFR Part 11 §11.50).", nameof(request));
            if (string.IsNullOrWhiteSpace(request.ReasonForSigning))
                throw new ArgumentException("ReasonForSigning is required.", nameof(request));

            var state = GetOrCreateState(request.ReportKey, request.ScopeKey, request.TemplateKey, request.TemplateRevision, totalSteps);

            lock (state)
            {
                if (state.IsLocked || state.Status.Equals("Approved", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException($"Record '{request.ReportKey}/{request.ScopeKey}' is already approved and immutable.");

                if (request.StepNumber != state.CurrentStep)
                    throw new InvalidOperationException($"Expected approval step {state.CurrentStep}, but received step {request.StepNumber}.");

                if (state.Signatures.Any(s => s.SignedByUser.Equals(request.SignedByUser, StringComparison.OrdinalIgnoreCase) &&
                                              s.Decision.Equals("Signed", StringComparison.OrdinalIgnoreCase)) &&
                    state.TotalSteps > 1 &&
                    request.Decision.Equals("Signed", StringComparison.OrdinalIgnoreCase))
                {
                    // Separation of duties check for multi-tier GMP review
                    throw new InvalidOperationException($"User '{request.SignedByUser}' already signed an earlier stage; independent reviewer required.");
                }

                var prevHash = state.Signatures.Count > 0 ? state.Signatures[state.Signatures.Count - 1].SignatureHash : null;
                var sig = new SignatureRecord
                {
                    StepNumber = request.StepNumber,
                    RoleName = request.RoleName,
                    Decision = request.Decision,
                    SignedByUser = request.SignedByUser.Trim(),
                    SignedByFullName = request.SignedByFullName,
                    SignatureMeaning = request.SignatureMeaning.Trim(),
                    ReasonForSigning = request.ReasonForSigning.Trim(),
                    AuthMethod = request.AuthMethod,
                    RecordSha256 = request.RecordSha256,
                    PreviousHash = prevHash,
                    SignedAtUtc = DateTimeOffset.UtcNow
                };
                sig.SignatureHash = ComputeSignatureHash(sig);
                state.Signatures.Add(sig);

                if (request.Decision.Equals("Rejected", StringComparison.OrdinalIgnoreCase))
                {
                    state.Status = "Rejected";
                }
                else if (request.StepNumber >= state.TotalSteps)
                {
                    state.Status = "Approved";
                    state.IsLocked = true;
                }
                else
                {
                    state.Status = "InReview";
                    state.CurrentStep = request.StepNumber + 1;
                }

                return sig;
            }
        }

        public ImmutableSnapshotRecord LockApprovedSnapshot(
            string reportKey,
            string scopeKey,
            string templateKey,
            int templateRevision,
            XtraReport approvedReport,
            string approvedBy,
            string approvedMeaning)
        {
            var key = InstanceKey(reportKey, scopeKey);
            if (_snapshots.TryGetValue(key, out var existing) && existing.IsLocked)
                throw new InvalidOperationException($"Immutable snapshot already locked for '{reportKey}/{scopeKey}'.");

            var exported = UniversalReportFactory.Export(approvedReport, "pdfa");
            var snapshot = new ImmutableSnapshotRecord
            {
                ReportKey = reportKey,
                ScopeKey = scopeKey,
                TemplateKey = templateKey,
                TemplateRevision = templateRevision,
                FileFormat = "PDFA",
                ContentBytes = exported.Bytes,
                Sha256Hex = exported.Sha256Hex,
                ApprovedBy = approvedBy,
                ApprovedMeaning = approvedMeaning,
                ApprovedAtUtc = DateTimeOffset.UtcNow,
                IsLocked = true
            };

            if (!_snapshots.TryAdd(key, snapshot))
                throw new InvalidOperationException($"Immutable snapshot already exists for '{reportKey}/{scopeKey}'.");

            return snapshot;
        }

        public bool TryGetSnapshot(string reportKey, string scopeKey, out ImmutableSnapshotRecord? snapshot) =>
            _snapshots.TryGetValue(InstanceKey(reportKey, scopeKey), out snapshot);

        public static bool VerifySnapshotIntegrity(ImmutableSnapshotRecord snapshot)
        {
            if (snapshot == null || snapshot.ContentBytes.Length == 0) return false;
            var actual = UniversalReportFactory.ComputeSha256(snapshot.ContentBytes);
            return string.Equals(actual, snapshot.Sha256Hex, StringComparison.OrdinalIgnoreCase);
        }

        private static string ComputeSignatureHash(SignatureRecord sig)
        {
            var raw = string.Join("|",
                sig.StepNumber,
                sig.RoleName,
                sig.Decision,
                sig.SignedByUser,
                sig.SignatureMeaning,
                sig.ReasonForSigning,
                sig.RecordSha256,
                sig.SignedAtUtc.ToUnixTimeMilliseconds(),
                sig.PreviousHash ?? string.Empty);

            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(raw))).Replace("-", string.Empty).ToUpperInvariant();
        }
    }
}
