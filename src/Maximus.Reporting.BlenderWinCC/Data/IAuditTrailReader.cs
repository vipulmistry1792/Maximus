
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Maximus.Reporting.BlenderWinCC.Data
{
    public interface IAuditTrailReader
    {
        bool IsConfigured { get; }
        int UtcOffsetMinutes { get; }
        string SourceDescription { get; }
        Task EnsureReachableAsync(CancellationToken ct);
        Task<IReadOnlyList<AuditRow>> QueryAuditAsync(
            DateTime fromLocal, DateTime toLocal, CancellationToken ct);
    }
}
