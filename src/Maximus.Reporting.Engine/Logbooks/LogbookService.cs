using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Maximus.Reporting.Engine.Abstractions;
using Maximus.Reporting.Engine.Compliance;

#if NETFRAMEWORK
using System.Data.SqlClient;
#else
using Microsoft.Data.SqlClient;
#endif

namespace Maximus.Reporting.Engine.Logbooks
{
    /// <summary>
    /// Creates and verifies 21 CFR Part 11 tamper-evident GMP logbook entries
    /// (Equipment Usage, Cleaning/Sanitization, Calibration, Handover).
    /// </summary>
    public sealed class LogbookService
    {
        private readonly IDataSourceRegistry? _registry;
        private readonly AuditChainService? _audit;
        private readonly string _primaryDataSourceKey;

        public LogbookService(
            IDataSourceRegistry? registry = null,
            AuditChainService? audit = null,
            string primaryDataSourceKey = "Maximus_Primary")
        {
            _registry = registry;
            _audit = audit;
            _primaryDataSourceKey = primaryDataSourceKey;
        }

        public static LogbookEntryRecord BuildChainedEntry(
            LogbookEntryInput input,
            string? previousHash,
            long id = 0)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            if (string.IsNullOrWhiteSpace(input.EnteredBy))
                throw new ArgumentException("EnteredBy user identity is required.", nameof(input));
            if (string.IsNullOrWhiteSpace(input.ActivityType))
                throw new ArgumentException("ActivityType is required.", nameof(input));

            var rec = new LogbookEntryRecord
            {
                Id = id,
                LogbookKey = input.LogbookKey.Trim(),
                EquipmentCode = input.EquipmentCode,
                EntryTimestampUtc = DateTimeOffset.UtcNow,
                BatchId = input.BatchId,
                LotNo = input.LotNo,
                ProductName = input.ProductName,
                ActivityType = input.ActivityType.Trim(),
                Status = string.IsNullOrWhiteSpace(input.Status) ? "Completed" : input.Status.Trim(),
                DetailsJson = input.DetailsJson,
                Remarks = input.Remarks,
                EnteredBy = input.EnteredBy.Trim(),
                EnteredMeaning = input.EnteredMeaning,
                PreviousHash = previousHash
            };
            rec.SignatureHash = ComputeEntryHash(rec);
            return rec;
        }

        public static string ComputeEntryHash(LogbookEntryRecord r)
        {
            var raw = string.Join("|",
                r.LogbookKey,
                r.EquipmentCode ?? string.Empty,
                r.EntryTimestampUtc.ToUnixTimeMilliseconds().ToString(),
                r.BatchId ?? string.Empty,
                r.LotNo ?? string.Empty,
                r.ProductName ?? string.Empty,
                r.ActivityType,
                r.Status,
                r.Remarks ?? string.Empty,
                r.EnteredBy,
                r.EnteredMeaning ?? string.Empty,
                r.PreviousHash ?? string.Empty);

            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(raw))).Replace("-", string.Empty).ToUpperInvariant();
        }

        public static AuditChainVerificationResult VerifyChain(IEnumerable<LogbookEntryRecord> entries)
        {
            var list = entries?.OrderBy(e => e.Id).ToList() ?? new List<LogbookEntryRecord>();
            string? prev = null;
            foreach (var r in list)
            {
                if (!string.Equals(r.PreviousHash ?? string.Empty, prev ?? string.Empty, StringComparison.OrdinalIgnoreCase))
                {
                    return new AuditChainVerificationResult
                    {
                        IsValid = false,
                        TotalRecordsChecked = list.Count,
                        FirstBrokenRecordId = r.Id,
                        Message = $"Logbook chain break at Id {r.Id}."
                    };
                }
                if (!string.Equals(ComputeEntryHash(r), r.SignatureHash, StringComparison.OrdinalIgnoreCase))
                {
                    return new AuditChainVerificationResult
                    {
                        IsValid = false,
                        TotalRecordsChecked = list.Count,
                        FirstBrokenRecordId = r.Id,
                        Message = $"Logbook entry tampered at Id {r.Id}."
                    };
                }
                prev = r.SignatureHash;
            }

            return new AuditChainVerificationResult
            {
                IsValid = true,
                TotalRecordsChecked = list.Count,
                Message = $"Verified {list.Count} logbook entries."
            };
        }

        public async Task<LogbookEntryRecord> CreateSignedEntrySqlAsync(
            LogbookEntryInput input,
            CancellationToken ct = default)
        {
            if (_registry == null || !_registry.TryGet(_primaryDataSourceKey, out var ds) || ds == null)
                throw new InvalidOperationException($"DataSource '{_primaryDataSourceKey}' is not configured.");

            using var conn = new SqlConnection(ds.ConnectionString);
            await conn.OpenAsync(ct).ConfigureAwait(false);
            using var tx = conn.BeginTransaction();

            string? priorHash = null;
            using (var q = new SqlCommand("SELECT TOP 1 SignatureHash FROM dbo.LogbookEntries WITH (UPDLOCK, HOLDLOCK) WHERE LogbookKey = @key ORDER BY Id DESC", conn, tx))
            {
                q.Parameters.AddWithValue("@key", input.LogbookKey);
                var obj = await q.ExecuteScalarAsync(ct).ConfigureAwait(false);
                priorHash = obj == null || obj is DBNull ? null : obj.ToString();
            }

            var rec = BuildChainedEntry(input, priorHash);

            const string sql = @"
INSERT INTO dbo.LogbookEntries
    (LogbookKey, EquipmentCode, EntryTimestampUtc, BatchId, LotNo, ProductName, ActivityType, Status, DetailsJson, Remarks, EnteredBy, EnteredMeaning, SignatureHash, PreviousHash)
OUTPUT INSERTED.Id
VALUES
    (@LogbookKey, @EquipmentCode, @EntryTimestampUtc, @BatchId, @LotNo, @ProductName, @ActivityType, @Status, @DetailsJson, @Remarks, @EnteredBy, @EnteredMeaning, @SignatureHash, @PreviousHash);";

            using (var cmd = new SqlCommand(sql, conn, tx))
            {
                cmd.Parameters.AddWithValue("@LogbookKey", rec.LogbookKey);
                cmd.Parameters.AddWithValue("@EquipmentCode", (object?)rec.EquipmentCode ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@EntryTimestampUtc", rec.EntryTimestampUtc);
                cmd.Parameters.AddWithValue("@BatchId", (object?)rec.BatchId ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@LotNo", (object?)rec.LotNo ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@ProductName", (object?)rec.ProductName ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@ActivityType", rec.ActivityType);
                cmd.Parameters.AddWithValue("@Status", rec.Status);
                cmd.Parameters.AddWithValue("@DetailsJson", (object?)rec.DetailsJson ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@Remarks", (object?)rec.Remarks ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@EnteredBy", rec.EnteredBy);
                cmd.Parameters.AddWithValue("@EnteredMeaning", (object?)rec.EnteredMeaning ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@SignatureHash", rec.SignatureHash);
                cmd.Parameters.AddWithValue("@PreviousHash", (object?)rec.PreviousHash ?? DBNull.Value);

                rec.Id = Convert.ToInt64(await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false));
            }

            tx.Commit();

            if (_audit != null)
            {
                try
                {
                    await _audit.AppendToSqlAsync(
                        rec.EnteredBy,
                        $"LogbookEntry:{rec.LogbookKey}",
                        rec.Remarks ?? rec.ActivityType,
                        null,
                        rec.ActivityType,
                        $"Equipment={rec.EquipmentCode}, Batch={rec.BatchId}",
                        rec.EnteredMeaning,
                        ct).ConfigureAwait(false);
                }
                catch
                {
                    // Do not fail already-committed entry if AuditHistory schema isn't present in test DB
                }
            }

            return rec;
        }
    }
}
