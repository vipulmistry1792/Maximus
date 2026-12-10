using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Maximus.Auth.Core.Models;

namespace Maximus.Auth.Infrastructure;

public interface IAuditLoggerService
{
    Task LogEventAsync(string username, string action, string? details = null, string? oldValue = null, string? newValue = null, string? reason = null, string? result = null, string? screen = null, string? station = null, CancellationToken ct = default);
    Task<IReadOnlyList<AuditLogEntry>> GetAuditLogsAsync(DateTime? fromDate = null, DateTime? toDate = null, string? username = null, string? action = null, CancellationToken ct = default);
}

public sealed class AuditLoggerService : IAuditLoggerService
{
    private readonly IAuthRepository _repository;

    public AuditLoggerService(IAuthRepository repository)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
    }

    public async Task LogEventAsync(
        string username,
        string action,
        string? details = null,
        string? oldValue = null,
        string? newValue = null,
        string? reason = null,
        string? result = null,
        string? screen = null,
        string? station = null,
        CancellationToken ct = default)
    {
        await _repository.LogAuditAsync(username, action, details, oldValue, newValue, reason, result, screen, station, ct).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<AuditLogEntry>> GetAuditLogsAsync(
        DateTime? fromDate = null,
        DateTime? toDate = null,
        string? username = null,
        string? action = null,
        CancellationToken ct = default)
    {
        return await _repository.GetAuditLogsAsync(fromDate, toDate, username, action, ct).ConfigureAwait(false);
    }
}
