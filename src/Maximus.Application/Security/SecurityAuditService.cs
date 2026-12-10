using Maximus.Core.Abstractions;
using Maximus.Core.Security;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Maximus.Application.Security;

/// <summary>
/// Centralized security audit sink routing security events into both structured logging
/// (with secret redaction) and the persistent tamper-evident 21 CFR Part 11 SHA-256 hash-chained
/// <see cref="IAuditService"/> when a scoped repository is available.
/// </summary>
public sealed class SecurityAuditService : ISecurityAuditService
{
    private readonly IServiceScopeFactory? _scopeFactory;
    private readonly ISecretProtectionService? _secrets;
    private readonly ILogger<SecurityAuditService> _log;

    public SecurityAuditService(
        ILogger<SecurityAuditService> log,
        IServiceScopeFactory? scopeFactory = null,
        ISecretProtectionService? secrets = null)
    {
        _log = log;
        _scopeFactory = scopeFactory;
        _secrets = secrets;
    }

    public async Task RecordAsync(SecurityAuditEvent evt, CancellationToken ct = default)
    {
        string details = _secrets?.RedactSecrets(evt.Details) ?? (evt.Details ?? string.Empty);

        _log.LogInformation(
            "SECURITY_AUDIT TimestampUtc={TimestampUtc} User={User} Action={Action} Resource={Resource} Outcome={Outcome} CorrelationId={CorrelationId} Source={Source} Details={Details}",
            evt.TimestampUtc, evt.UserIdentity, evt.Action, evt.TargetResource, evt.Outcome, evt.CorrelationId,
            evt.SourceDetails ?? "local", details);

        if (_scopeFactory is null) return;

        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var auditSvc = scope.ServiceProvider.GetService<IAuditService>();
            if (auditSvc is null) return;

            await auditSvc.RecordAsync(new AuditEntry(
                UserName: string.IsNullOrWhiteSpace(evt.UserIdentity) ? "system" : evt.UserIdentity,
                Action: evt.Action,
                Reason: evt.Outcome,
                OldValue: null,
                NewValue: evt.TargetResource,
                Comment: $"[{evt.CorrelationId}] {details}".Trim(),
                ElectronicSignature: evt.SourceDetails), ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Could not persist security audit entry {Action} to SQL audit table.", evt.Action);
        }
    }
}
