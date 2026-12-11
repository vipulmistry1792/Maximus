using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Maximus.Core.Security;

namespace Maximus.AI.Agent;

public sealed record AgentValidationResult(
    bool IsValid,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> MissingRequiredParameters,
    Dictionary<string, object?> NormalizedArguments);

/// <summary>
/// Evaluates RBAC permissions against a <see cref="SecurityPrincipal"/>, delegating to an
/// injected <see cref="IAuthorizationService"/> when available or falling back to a deny-by-default evaluator.
/// </summary>
public sealed class AgentPermissionEvaluator
{
    private static readonly IReadOnlyDictionary<string, IReadOnlySet<string>> DefaultRolePermissions =
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.OrdinalIgnoreCase)
        {
            [CcsRoles.SuperAdmin] = new HashSet<string>(CcsPermissions.All, StringComparer.OrdinalIgnoreCase),
            [CcsRoles.SystemAdmin] = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                CcsPermissions.DevicesView, CcsPermissions.DevicesCreate, CcsPermissions.DevicesUpdate, CcsPermissions.DevicesDelete,
                CcsPermissions.TagsRead, CcsPermissions.TagsWrite,
                CcsPermissions.AlarmsView, CcsPermissions.AlarmsAcknowledge,
                CcsPermissions.ConfigurationView, CcsPermissions.ConfigurationUpdate,
                CcsPermissions.ReportsView, CcsPermissions.ReportsExport,
                CcsPermissions.AuditView, CcsPermissions.LicensesManage, CcsPermissions.UsersView
            },
            [CcsRoles.SecurityAdmin] = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                CcsPermissions.UsersView, CcsPermissions.UsersCreate, CcsPermissions.UsersUpdate, CcsPermissions.UsersDisable,
                CcsPermissions.RolesManage, CcsPermissions.SecurityManage, CcsPermissions.AuditView, CcsPermissions.ConfigurationView
            },
            [CcsRoles.Engineer] = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                CcsPermissions.DevicesView, CcsPermissions.DevicesCreate, CcsPermissions.DevicesUpdate,
                CcsPermissions.TagsRead, CcsPermissions.TagsWrite, CcsPermissions.PlcWrite,
                CcsPermissions.AlarmsView, CcsPermissions.AlarmsAcknowledge,
                CcsPermissions.ConfigurationView, CcsPermissions.ConfigurationUpdate,
                CcsPermissions.ReportsView, CcsPermissions.ReportsExport
            },
            [CcsRoles.Operator] = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                CcsPermissions.DevicesView, CcsPermissions.TagsRead, CcsPermissions.TagsWrite, CcsPermissions.PlcWrite,
                CcsPermissions.AlarmsView, CcsPermissions.AlarmsAcknowledge,
                CcsPermissions.ConfigurationView, CcsPermissions.ReportsView, CcsPermissions.ReportsExport
            },
            [CcsRoles.Maintenance] = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                CcsPermissions.DevicesView, CcsPermissions.DevicesUpdate,
                CcsPermissions.TagsRead, CcsPermissions.AlarmsView, CcsPermissions.AlarmsAcknowledge,
                CcsPermissions.ConfigurationView, CcsPermissions.ReportsView
            },
            [CcsRoles.Viewer] = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                CcsPermissions.DevicesView, CcsPermissions.TagsRead, CcsPermissions.AlarmsView,
                CcsPermissions.ConfigurationView, CcsPermissions.ReportsView
            },
            [CcsRoles.Auditor] = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                CcsPermissions.AuditView, CcsPermissions.ReportsView, CcsPermissions.ReportsExport,
                CcsPermissions.ConfigurationView, CcsPermissions.DevicesView, CcsPermissions.AlarmsView, CcsPermissions.UsersView
            }
        };

    private readonly IAuthorizationService? _authz;

    public AgentPermissionEvaluator(IAuthorizationService? authz = null) => _authz = authz;

    public AuthorizationDecision AuthorizeTool(SecurityPrincipal principal, AgentToolDefinition tool, string? deviceId = null)
    {
        if (principal == null || !principal.IsAuthenticated || string.IsNullOrWhiteSpace(principal.UserName))
            return AuthorizationDecision.Deny("Authenticated user identity is required to execute AI tools.");

        if (tool.RequiredPermissions == null || tool.RequiredPermissions.Count == 0)
            return AuthorizationDecision.Allow();

        foreach (var perm in tool.RequiredPermissions)
        {
            var decision = AuthorizeSingle(principal, perm, deviceId);
            if (!decision.Allowed)
                return decision;
        }

        return AuthorizationDecision.Allow();
    }

    private AuthorizationDecision AuthorizeSingle(SecurityPrincipal principal, string permission, string? deviceId)
    {
        if (_authz != null)
            return _authz.Authorize(principal, permission, deviceId);

        if (principal.AllowedDevices is { Count: > 0 } &&
            !string.IsNullOrWhiteSpace(deviceId) &&
            !principal.AllowedDevices.Contains(deviceId, StringComparer.OrdinalIgnoreCase))
        {
            return AuthorizationDecision.Deny($"User '{principal.UserName}' is not authorized for device '{deviceId}'.", permission);
        }

        if (principal.ExplicitPermissions != null && principal.ExplicitPermissions.Contains(permission, StringComparer.OrdinalIgnoreCase))
            return AuthorizationDecision.Allow();

        foreach (var role in principal.Roles)
        {
            if (DefaultRolePermissions.TryGetValue(role, out var perms) && perms.Contains(permission))
                return AuthorizationDecision.Allow();
        }

        return AuthorizationDecision.Deny($"Permission '{permission}' is required for user '{principal.UserName}'.", permission);
    }
}

/// <summary>
/// Dynamic controlled registry of application-backed <see cref="IAgentTool"/> implementations
/// with JSON/type schema validation and permission filtering.
/// </summary>
public sealed class AgentToolRegistry
{
    private readonly ConcurrentDictionary<string, IAgentTool> _tools = new(StringComparer.OrdinalIgnoreCase);

    public AgentToolRegistry(IEnumerable<IAgentTool>? initialTools = null)
    {
        if (initialTools == null) return;
        foreach (var t in initialTools)
            Register(t);
    }

    public void Register(IAgentTool tool)
    {
        if (tool == null) throw new ArgumentNullException(nameof(tool));
        if (string.IsNullOrWhiteSpace(tool.Definition.Name))
            throw new ArgumentException("Tool Definition.Name cannot be empty.", nameof(tool));

        _tools[tool.Definition.Name] = tool;
    }

    public bool TryGetTool(string name, out IAgentTool tool) =>
        _tools.TryGetValue(name, out tool!);

    public IReadOnlyList<AgentToolDefinition> GetAllDefinitions() =>
        _tools.Values.Select(t => t.Definition).OrderBy(d => d.Module).ThenBy(d => d.Name).ToList();

    public IReadOnlyList<AgentToolDefinition> GetAuthorizedDefinitions(
        SecurityPrincipal principal,
        AgentPermissionEvaluator evaluator,
        string? deviceId = null) =>
        _tools.Values
            .Select(t => t.Definition)
            .Where(d => evaluator.AuthorizeTool(principal, d, deviceId).Allowed)
            .OrderBy(d => d.Module)
            .ThenBy(d => d.Name)
            .ToList();

    public AgentValidationResult ValidateArguments(
        AgentToolDefinition definition,
        IReadOnlyDictionary<string, object?>? rawArgs)
    {
        var errors = new List<string>();
        var missing = new List<string>();
        var normalized = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        var input = rawArgs ?? new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

        foreach (var schema in definition.Parameters)
        {
            bool supplied = input.TryGetValue(schema.Name, out var val) && val != null && !string.IsNullOrWhiteSpace(val.ToString());
            if (!supplied)
            {
                if (schema.DefaultValue != null)
                {
                    normalized[schema.Name] = schema.DefaultValue;
                    continue;
                }

                if (schema.Required)
                {
                    missing.Add(schema.Name);
                    errors.Add($"Missing required parameter '{schema.Name}' ({schema.Description}).");
                }
                continue;
            }

            if (!TryCoerce(val!, schema, out var coerced, out var err))
            {
                errors.Add($"Invalid value for '{schema.Name}': {err}");
                continue;
            }

            if (schema.AllowedValues is { Count: > 0 })
            {
                var asStr = coerced?.ToString() ?? string.Empty;
                if (!schema.AllowedValues.Contains(asStr, StringComparer.OrdinalIgnoreCase))
                {
                    errors.Add($"Parameter '{schema.Name}' must be one of: {string.Join(", ", schema.AllowedValues)}.");
                    continue;
                }
            }

            normalized[schema.Name] = coerced;
        }

        // Preserve any extra benign metadata keys not declared strictly as parameters? No: reject unknown keys for strict schema safety,
        // unless tool has zero declared parameters.
        if (definition.Parameters.Count > 0)
        {
            foreach (var k in input.Keys)
            {
                if (!definition.Parameters.Any(p => p.Name.Equals(k, StringComparison.OrdinalIgnoreCase)))
                    errors.Add($"Unexpected parameter '{k}' for tool '{definition.Name}'.");
            }
        }

        return new AgentValidationResult(errors.Count == 0, errors, missing, normalized);
    }

    private static bool TryCoerce(object raw, AgentParameterSchema schema, out object? value, out string error)
    {
        error = string.Empty;
        value = raw;
        if (raw is JsonElement je)
        {
            raw = je.ValueKind switch
            {
                JsonValueKind.String => je.GetString() ?? string.Empty,
                JsonValueKind.Number => je.GetDouble(),
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                JsonValueKind.Null => string.Empty,
                _ => je.GetRawText()
            };
        }

        switch (schema.Type.ToLowerInvariant())
        {
            case "string":
                var s = Convert.ToString(raw, CultureInfo.InvariantCulture) ?? string.Empty;
                value = s;
                return true;

            case "int":
                if (raw is int i) { value = i; return true; }
                if (int.TryParse(Convert.ToString(raw, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedInt))
                {
                    value = parsedInt;
                    return true;
                }
                if (raw is double d && Math.Abs(d - Math.Round(d)) < 1e-9)
                {
                    value = (int)Math.Round(d);
                    return true;
                }
                error = "Expected integer.";
                return false;

            case "double":
                if (raw is double dbl) { value = dbl; return true; }
                if (double.TryParse(Convert.ToString(raw, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedDouble))
                {
                    value = parsedDouble;
                    return true;
                }
                error = "Expected number.";
                return false;

            case "bool":
                if (raw is bool b) { value = b; return true; }
                if (bool.TryParse(Convert.ToString(raw, CultureInfo.InvariantCulture), out var parsedBool))
                {
                    value = parsedBool;
                    return true;
                }
                error = "Expected boolean.";
                return false;

            default:
                value = raw;
                return true;
        }
    }
}
