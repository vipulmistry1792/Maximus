using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using Maximus.Core.Abstractions;
using Maximus.Core.Domain.Entities;

namespace Maximus.Application.Audit;

/// <summary>
/// 21 CFR Part 11 audit trail with a tamper-evident SHA-256 hash chain: each record
/// hashes its own content plus the previous record's hash, so any later edit breaks
/// the chain and is detectable via VerifyChainAsync. Records are attributable
/// (UserName), contemporaneous (TimestampUtc), and carry old/new value + reason +
/// electronic signature meaning.
/// </summary>
public sealed class AuditService : IAuditService
{
    private readonly IUnitOfWork _uow;
    private readonly ILogger<AuditService> _log;
    private static readonly SemaphoreSlim _gate = new(1, 1); // serialise to keep chain linear

    public AuditService(IUnitOfWork uow, ILogger<AuditService> log) { _uow = uow; _log = log; }

    public async Task RecordAsync(AuditEntry e, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var repo = _uow.Repository<AuditHistory>();
            var prior = (await repo.ListAsync(null, ct)).OrderByDescending(x => x.Id).FirstOrDefault();
            var now = DateTimeOffset.UtcNow;
            var record = new AuditHistory
            {
                UserName = e.UserName, Action = e.Action, Reason = e.Reason,
                OldValue = e.OldValue, NewValue = e.NewValue, Comment = e.Comment,
                ElectronicSignature = e.ElectronicSignature,
                PreviousHash = prior?.SignatureHash, TimestampUtc = now, CreatedBy = e.UserName
            };
            record.SignatureHash = ComputeHash(record);
            await repo.AddAsync(record, ct);
            await _uow.SaveChangesAsync(ct);
        }
        finally { _gate.Release(); }
    }

    public async Task<bool> VerifyChainAsync(CancellationToken ct)
    {
        var repo = _uow.Repository<AuditHistory>();
        var all = (await repo.ListAsync(null, ct)).OrderBy(x => x.Id).ToList();
        string? prev = null;
        foreach (var r in all)
        {
            if (r.PreviousHash != prev) { _log.LogError("Audit chain break at Id {Id}", r.Id); return false; }
            if (ComputeHash(r) != r.SignatureHash) { _log.LogError("Audit tamper at Id {Id}", r.Id); return false; }
            prev = r.SignatureHash;
        }
        return true;
    }

    private static string ComputeHash(AuditHistory r)
    {
        var payload = string.Join("|", r.UserName, r.Action, r.Reason, r.OldValue, r.NewValue,
            r.Comment, r.ElectronicSignature, r.TimestampUtc.ToUnixTimeMilliseconds(), r.PreviousHash);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));
    }
}
