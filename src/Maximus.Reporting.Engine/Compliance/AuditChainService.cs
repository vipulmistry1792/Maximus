using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Maximus.Reporting.Engine.Abstractions;

#if NETFRAMEWORK
using System.Data.SqlClient;
#else
using Microsoft.Data.SqlClient;
#endif

namespace Maximus.Reporting.Engine.Compliance
{
    /// <summary>
    /// 21 CFR Part 11 SHA-256 hash-chain builder and verifier matching <c>Maximus.Application.Audit.AuditService</c>.
    /// </summary>
    public sealed class AuditChainService
    {
        private readonly IDataSourceRegistry? _registry;
        private readonly string _primaryDataSourceKey;

        public AuditChainService(IDataSourceRegistry? registry = null, string primaryDataSourceKey = "Maximus_Primary")
        {
            _registry = registry;
            _primaryDataSourceKey = primaryDataSourceKey;
        }

        /// <summary>
        /// Canonical SHA-256 hash matching <c>Maximus.Application.Audit.AuditService.ComputeHash</c>.
        /// </summary>
        public static string ComputeHash(AuditChainRecord r)
        {
            var payload = string.Join("|",
                r.UserName,
                r.Action,
                r.Reason ?? string.Empty,
                r.OldValue ?? string.Empty,
                r.NewValue ?? string.Empty,
                r.Comment ?? string.Empty,
                r.ElectronicSignature ?? string.Empty,
                r.TimestampUtc.ToUnixTimeMilliseconds().ToString(),
                r.PreviousHash ?? string.Empty);

            using var sha = SHA256.Create();
            var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(payload));
            return BitConverter.ToString(bytes).Replace("-", string.Empty).ToUpperInvariant();
        }

        public static AuditChainVerificationResult VerifyChain(IEnumerable<AuditChainRecord> orderedRecords)
        {
            var records = orderedRecords?.OrderBy(r => r.Id).ToList() ?? new List<AuditChainRecord>();
            string? expectedPrev = null;

            foreach (var r in records)
            {
                if (!string.Equals(r.PreviousHash ?? string.Empty, expectedPrev ?? string.Empty, StringComparison.OrdinalIgnoreCase))
                {
                    return new AuditChainVerificationResult
                    {
                        IsValid = false,
                        TotalRecordsChecked = records.Count,
                        FirstBrokenRecordId = r.Id,
                        Message = $"Audit chain break at Id {r.Id}: PreviousHash mismatch."
                    };
                }

                var recomputed = ComputeHash(r);
                if (!string.Equals(recomputed, r.SignatureHash, StringComparison.OrdinalIgnoreCase))
                {
                    return new AuditChainVerificationResult
                    {
                        IsValid = false,
                        TotalRecordsChecked = records.Count,
                        FirstBrokenRecordId = r.Id,
                        Message = $"Tamper detected at Id {r.Id}: SignatureHash mismatch."
                    };
                }

                expectedPrev = r.SignatureHash;
            }

            return new AuditChainVerificationResult
            {
                IsValid = true,
                TotalRecordsChecked = records.Count,
                Message = $"Verified {records.Count} audit record(s) with intact SHA-256 chain."
            };
        }

        public async Task<AuditChainRecord> AppendToSqlAsync(
            string userName,
            string action,
            string? reason,
            string? oldValue,
            string? newValue,
            string? comment,
            string? electronicSignature,
            CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(userName))
                throw new ArgumentException("Attributable UserName is required for 21 CFR Part 11 audit trail.", nameof(userName));

            var connStr = ResolveConnectionString();
            using var conn = new SqlConnection(connStr);
            await conn.OpenAsync(ct).ConfigureAwait(false);
            using var tx = conn.BeginTransaction();

            string? priorHash = null;
            using (var getPrev = new SqlCommand("SELECT TOP 1 SignatureHash FROM dbo.AuditHistory WITH (UPDLOCK, HOLDLOCK) ORDER BY Id DESC", conn, tx))
            {
                var obj = await getPrev.ExecuteScalarAsync(ct).ConfigureAwait(false);
                priorHash = obj == null || obj is DBNull ? null : obj.ToString();
            }

            var rec = new AuditChainRecord
            {
                UserName = userName.Trim(),
                Action = action,
                Reason = reason,
                OldValue = oldValue,
                NewValue = newValue,
                Comment = comment,
                ElectronicSignature = electronicSignature,
                PreviousHash = priorHash,
                TimestampUtc = DateTimeOffset.UtcNow
            };
            rec.SignatureHash = ComputeHash(rec);

            const string insertSql = @"
INSERT INTO dbo.AuditHistory
    (UserName, Action, Reason, OldValue, NewValue, Comment, ElectronicSignature, SignatureHash, PreviousHash, TimestampUtc, CreatedAtUtc, CreatedBy)
OUTPUT INSERTED.Id
VALUES
    (@UserName, @Action, @Reason, @OldValue, @NewValue, @Comment, @ElectronicSignature, @SignatureHash, @PreviousHash, @TimestampUtc, @CreatedAtUtc, @CreatedBy);";

            using (var ins = new SqlCommand(insertSql, conn, tx))
            {
                ins.Parameters.AddWithValue("@UserName", rec.UserName);
                ins.Parameters.AddWithValue("@Action", rec.Action);
                ins.Parameters.AddWithValue("@Reason", (object?)rec.Reason ?? DBNull.Value);
                ins.Parameters.AddWithValue("@OldValue", (object?)rec.OldValue ?? DBNull.Value);
                ins.Parameters.AddWithValue("@NewValue", (object?)rec.NewValue ?? DBNull.Value);
                ins.Parameters.AddWithValue("@Comment", (object?)rec.Comment ?? DBNull.Value);
                ins.Parameters.AddWithValue("@ElectronicSignature", (object?)rec.ElectronicSignature ?? DBNull.Value);
                ins.Parameters.AddWithValue("@SignatureHash", rec.SignatureHash);
                ins.Parameters.AddWithValue("@PreviousHash", (object?)rec.PreviousHash ?? DBNull.Value);
                ins.Parameters.AddWithValue("@TimestampUtc", rec.TimestampUtc);
                ins.Parameters.AddWithValue("@CreatedAtUtc", rec.TimestampUtc);
                ins.Parameters.AddWithValue("@CreatedBy", rec.UserName);

                rec.Id = Convert.ToInt64(await ins.ExecuteScalarAsync(ct).ConfigureAwait(false));
            }

            tx.Commit();
            return rec;
        }

        public async Task<AuditChainVerificationResult> VerifySqlChainAsync(CancellationToken ct = default)
        {
            var connStr = ResolveConnectionString();
            var list = new List<AuditChainRecord>();

            using var conn = new SqlConnection(connStr);
            await conn.OpenAsync(ct).ConfigureAwait(false);
            using var cmd = new SqlCommand(
                "SELECT Id, UserName, Action, Reason, OldValue, NewValue, Comment, ElectronicSignature, SignatureHash, PreviousHash, TimestampUtc FROM dbo.AuditHistory ORDER BY Id ASC",
                conn);
            using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                list.Add(new AuditChainRecord
                {
                    Id = reader.GetInt64(0),
                    UserName = reader.GetString(1),
                    Action = reader.GetString(2),
                    Reason = reader.IsDBNull(3) ? null : reader.GetString(3),
                    OldValue = reader.IsDBNull(4) ? null : reader.GetString(4),
                    NewValue = reader.IsDBNull(5) ? null : reader.GetString(5),
                    Comment = reader.IsDBNull(6) ? null : reader.GetString(6),
                    ElectronicSignature = reader.IsDBNull(7) ? null : reader.GetString(7),
                    SignatureHash = reader.GetString(8),
                    PreviousHash = reader.IsDBNull(9) ? null : reader.GetString(9),
                    TimestampUtc = reader.GetDateTimeOffset(10)
                });
            }

            return VerifyChain(list);
        }

        private string ResolveConnectionString()
        {
            if (_registry != null && _registry.TryGet(_primaryDataSourceKey, out var ds) && ds != null && !string.IsNullOrWhiteSpace(ds.ConnectionString))
                return ds.ConnectionString;
            throw new InvalidOperationException($"DataSource '{_primaryDataSourceKey}' is not registered or has no ConnectionString.");
        }
    }
}
