using System.Collections.Concurrent;
using System.Globalization;
using System.Text.RegularExpressions;
using Maximus.Configuration;
using Maximus.Core.Abstractions;
using Maximus.Core.Enums;
using Maximus.Core.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Maximus.Application.Security;

/// <summary>
/// Central Industrial Write Authorization Gateway enforcing all 10 mandatory safety and
/// security controls on every PLC/protocol write operation:
///  1. Authenticated user or explicit system service identity
///  2. User role &amp; granular Tags.Write / PLC.Write permission
///  3. Device-level authorization
///  4. Tag-level permission &amp; blocked write-node pattern enforcement
///  5. Data type compatibility
///  6. Engineering range bounds
///  7. Device operational state (Online / Degraded only)
///  8. Simulation vs production strict separation
///  9. Sliding-window write rate limiting
/// 10. Optional dual operator confirmation (4-eyes principle)
/// Every allowed and rejected write decision is recorded in the security audit trail.
/// </summary>
public sealed class IndustrialWriteAuthorizationService : IIndustrialWriteAuthorizationService
{
    private readonly IAuthorizationService _authz;
    private readonly ISecurityAuditService _audit;
    private readonly IOptionsMonitor<CcsSecurityOptions> _securityOptions;
    private readonly ILogger<IndustrialWriteAuthorizationService> _log;
    private readonly ConcurrentDictionary<string, Queue<DateTimeOffset>> _rateWindows = new(StringComparer.OrdinalIgnoreCase);

    public IndustrialWriteAuthorizationService(
        IAuthorizationService authz,
        ISecurityAuditService audit,
        IOptionsMonitor<CcsSecurityOptions> securityOptions,
        ILogger<IndustrialWriteAuthorizationService> log)
    {
        _authz = authz;
        _audit = audit;
        _securityOptions = securityOptions;
        _log = log;
    }

    public async Task<WriteAuthorizationResult> AuthorizeWriteAsync(IndustrialWriteRequest request, CancellationToken ct = default)
    {
        var opts = _securityOptions.CurrentValue;
        string corrId = request.Principal.CorrelationId ?? Guid.NewGuid().ToString("N")[..12];
        string target = $"{request.ServerId}/{request.DeviceId}/{request.TagName} ({request.NodeId})";

        async Task<WriteAuthorizationResult> RejectAsync(string reason, bool dual = false)
        {
            _log.LogWarning("PLC write DENIED [{CorrelationId}] User={User} Target={Target} Reason={Reason}",
                corrId, request.Principal.UserName, target, reason);

            await SafeAuditAsync(new SecurityAuditEvent(
                DateTimeOffset.UtcNow,
                request.Principal.UserName,
                "PLC.Write.Denied",
                target,
                "Denied",
                corrId,
                reason,
                request.Principal.SourceIp), ct).ConfigureAwait(false);

            return WriteAuthorizationResult.Deny(reason, dual);
        }

        if (!opts.EnableWriteAuthorizationGateway)
        {
            await SafeAuditAsync(new SecurityAuditEvent(
                DateTimeOffset.UtcNow,
                request.Principal.UserName,
                "PLC.Write.Bypassed",
                target,
                "Allowed",
                corrId,
                "WriteAuthorizationGateway disabled by configuration.",
                request.Principal.SourceIp), ct).ConfigureAwait(false);
            return WriteAuthorizationResult.Allow();
        }

        // 1. Authenticated user or explicit authorized service identity
        if (!request.Principal.IsAuthenticated)
            return await RejectAsync("Unauthenticated principal cannot perform industrial writes.").ConfigureAwait(false);

        // 2 & 3. Role + permission + device-level permission
        var tagAuth = _authz.Authorize(request.Principal, CcsPermissions.TagsWrite, request.DeviceId);
        if (!tagAuth.Allowed)
            return await RejectAsync(tagAuth.Reason).ConfigureAwait(false);

        var plcAuth = _authz.Authorize(request.Principal, CcsPermissions.PlcWrite, request.DeviceId);
        if (!plcAuth.Allowed)
            return await RejectAsync(plcAuth.Reason).ConfigureAwait(false);

        if (opts.AllowedWriteDeviceIds is { Length: > 0 } &&
            !opts.AllowedWriteDeviceIds.Contains(request.DeviceId, StringComparer.OrdinalIgnoreCase) &&
            !opts.AllowedWriteDeviceIds.Contains(request.ServerId, StringComparer.OrdinalIgnoreCase))
        {
            return await RejectAsync($"Device '{request.DeviceId}' (server '{request.ServerId}') is not in AllowedWriteDeviceIds policy.").ConfigureAwait(false);
        }

        // 4. Tag-level permission & blocked node patterns
        if (request.IsReadOnlyTag)
            return await RejectAsync($"Tag '{request.TagName}' is marked read-only.").ConfigureAwait(false);

        if (MatchesAnyPattern(request.NodeId, opts.BlockedWriteNodePatterns) ||
            MatchesAnyPattern(request.TagName, opts.BlockedWriteNodePatterns))
        {
            return await RejectAsync($"Tag/Node '{request.TagName}' ({request.NodeId}) is blocked by write-protection policy.").ConfigureAwait(false);
        }

        // 5. Data type compatibility
        if (!IsCompatibleDataType(request.Value, request.DataType))
            return await RejectAsync($"Write value '{request.Value ?? "null"}' is incompatible with declared type {request.DataType}.").ConfigureAwait(false);

        // 6. Engineering range check
        if ((request.MinEngineeringValue.HasValue || request.MaxEngineeringValue.HasValue) &&
            TryToDouble(request.Value, out double numVal))
        {
            if (request.MinEngineeringValue.HasValue && numVal < request.MinEngineeringValue.Value)
                return await RejectAsync($"Value {numVal} is below engineering minimum {request.MinEngineeringValue.Value}.").ConfigureAwait(false);

            if (request.MaxEngineeringValue.HasValue && numVal > request.MaxEngineeringValue.Value)
                return await RejectAsync($"Value {numVal} exceeds engineering maximum {request.MaxEngineeringValue.Value}.").ConfigureAwait(false);
        }

        // 7. Device operational state check
        if (request.DeviceStatus is DeviceStatus.Offline or DeviceStatus.Faulted or DeviceStatus.Unknown)
        {
            return await RejectAsync($"Device '{request.ServerId}' is in operational state '{request.DeviceStatus}' and cannot accept writes.").ConfigureAwait(false);
        }

        // 8. Simulation vs production strict separation
        if (request.IsSimulationMode &&
            opts.EnvironmentName.Equals("Production", StringComparison.OrdinalIgnoreCase) &&
            !opts.AllowSimulationModeInProduction &&
            !request.Principal.IsSystemService)
        {
            return await RejectAsync("Simulation writes are blocked in Production environment policy.").ConfigureAwait(false);
        }

        // 9. Dual operator confirmation (4-eyes principle) for critical tags (checked BEFORE consuming write rate quota)
        if (!request.Principal.IsSystemService &&
            (MatchesAnyPattern(request.TagName, opts.RequireDualSignOffTags) ||
             MatchesAnyPattern(request.NodeId, opts.RequireDualSignOffTags)))
        {
            if (string.IsNullOrWhiteSpace(request.SecondaryApproverUserName))
                return await RejectAsync($"Tag '{request.TagName}' requires secondary operator confirmation.", dual: true).ConfigureAwait(false);

            if (string.Equals(request.SecondaryApproverUserName.Trim(), request.Principal.UserName.Trim(), StringComparison.OrdinalIgnoreCase))
                return await RejectAsync("Secondary approver cannot be the same user as the initiating operator.", dual: true).ConfigureAwait(false);
        }

        // 10. Sliding-window write rate limiting (only consumes quota on valid, authorized requests)
        if (opts.MaxWriteRatePerMinute > 0 && IsRateLimited(request.ServerId, opts.MaxWriteRatePerMinute))
        {
            return await RejectAsync($"Write rate limit ({opts.MaxWriteRatePerMinute}/min) exceeded for '{request.ServerId}'.").ConfigureAwait(false);
        }

        await SafeAuditAsync(new SecurityAuditEvent(
            DateTimeOffset.UtcNow,
            request.Principal.UserName,
            "PLC.Write.Allowed",
            target,
            "Allowed",
            corrId,
            $"DataType={request.DataType}; DualApprover={request.SecondaryApproverUserName ?? "none"}; Reason={request.Reason ?? "N/A"}",
            request.Principal.SourceIp), ct).ConfigureAwait(false);

        return WriteAuthorizationResult.Allow();
    }

    private bool IsRateLimited(string key, int maxPerMinute)
    {
        var now = DateTimeOffset.UtcNow;
        var cutoff = now.AddMinutes(-1);
        var q = _rateWindows.GetOrAdd(key, _ => new Queue<DateTimeOffset>());
        lock (q)
        {
            while (q.Count > 0 && q.Peek() < cutoff)
                q.Dequeue();
            if (q.Count >= maxPerMinute)
                return true;
            q.Enqueue(now);
            return false;
        }
    }

    private async Task SafeAuditAsync(SecurityAuditEvent evt, CancellationToken ct)
    {
        try
        {
            await _audit.RecordAsync(evt, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Security audit write failed for {Action} on {Target}: {Message}",
                evt.Action, evt.TargetResource, ex.Message);
        }
    }

    private static bool MatchesAnyPattern(string candidate, string[] patterns)
    {
        if (patterns is null || patterns.Length == 0 || string.IsNullOrWhiteSpace(candidate))
            return false;

        foreach (var pat in patterns)
        {
            if (string.IsNullOrWhiteSpace(pat)) continue;
            var regexPat = "^" + Regex.Escape(pat.Trim()).Replace("\\*", ".*").Replace("\\?", ".") + "$";
            if (Regex.IsMatch(candidate, regexPat, RegexOptions.IgnoreCase))
                return true;
        }
        return false;
    }

    private static bool IsCompatibleDataType(object? value, TagDataType dt)
    {
        if (value is null) return dt == TagDataType.String;
        return dt switch
        {
            TagDataType.Bool => value is bool || TryToDouble(value, out _),
            TagDataType.Int or TagDataType.Long or TagDataType.Float or TagDataType.Double => TryToDouble(value, out _),
            TagDataType.String => true,
            TagDataType.DateTime => value is DateTime || value is DateTimeOffset || DateTimeOffset.TryParse(value.ToString(), out _),
            _ => true
        };
    }

    private static bool TryToDouble(object? value, out double result)
    {
        result = 0;
        if (value is null) return false;
        if (value is bool b) { result = b ? 1 : 0; return true; }
        if (value is IConvertible c)
        {
            try { result = Convert.ToDouble(c, CultureInfo.InvariantCulture); return !double.IsNaN(result) && !double.IsInfinity(result); }
            catch { return false; }
        }
        return double.TryParse(value.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out result)
            && !double.IsNaN(result) && !double.IsInfinity(result);
    }
}
