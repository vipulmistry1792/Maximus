using System;
using System.Threading;
using System.Threading.Tasks;

namespace Maximus.Auth.Infrastructure;

/// <summary>
/// Writes electronic audit trail events directly into the Siemens WinCC Audit table (CL_TRAILDATA).
/// </summary>
public interface IWinCcAuditTrailRepository
{
    Task WriteAuditTrailEntryAsync(
        string username,
        string action,
        string? details = null,
        string? oldValue = null,
        string? newValue = null,
        string? reason = null,
        string? result = null,
        string? screen = null,
        string? station = null,
        CancellationToken ct = default);
}

