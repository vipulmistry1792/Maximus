using Maximus.Core.Security;

namespace Maximus.Infrastructure.Security;

/// <summary>
/// Deny-by-default Role-Based Access Control (RBAC) engine enforcing granular permissions
/// and optional device-level boundaries across all application operations.
/// </summary>
public sealed class RbacAuthorizationService : IAuthorizationService, IPermissionService
{
    private static readonly IReadOnlyDictionary<string, IReadOnlySet<string>> RolePermissions =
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
                CcsPermissions.AuditView, CcsPermissions.LicensesManage,
                CcsPermissions.UsersView
            },

            [CcsRoles.SecurityAdmin] = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                CcsPermissions.UsersView, CcsPermissions.UsersCreate, CcsPermissions.UsersUpdate, CcsPermissions.UsersDisable,
                CcsPermissions.RolesManage, CcsPermissions.SecurityManage, CcsPermissions.AuditView,
                CcsPermissions.ConfigurationView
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
                CcsPermissions.ConfigurationView,
                CcsPermissions.ReportsView, CcsPermissions.ReportsExport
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
                CcsPermissions.ConfigurationView, CcsPermissions.DevicesView, CcsPermissions.AlarmsView,
                CcsPermissions.UsersView
            }
        };

    public IReadOnlySet<string> GetEffectivePermissions(SecurityPrincipal principal)
    {
        if (!principal.IsAuthenticated)
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var role in principal.Roles)
        {
            if (RolePermissions.TryGetValue(role, out var perms))
            {
                foreach (var p in perms) set.Add(p);
            }
        }

        if (principal.ExplicitPermissions is not null)
        {
            foreach (var p in principal.ExplicitPermissions) set.Add(p);
        }

        return set;
    }

    public bool HasPermission(SecurityPrincipal principal, string permission)
    {
        if (!principal.IsAuthenticated || string.IsNullOrWhiteSpace(permission))
            return false;
        return GetEffectivePermissions(principal).Contains(permission);
    }

    public AuthorizationDecision Authorize(SecurityPrincipal principal, string permission, string? deviceId = null)
    {
        if (!principal.IsAuthenticated)
            return AuthorizationDecision.Deny("Authentication is required (deny-by-default).", permission);

        if (!HasPermission(principal, permission))
            return AuthorizationDecision.Deny(
                $"Principal '{principal.UserName}' lacks required permission '{permission}'.", permission);

        if (!string.IsNullOrWhiteSpace(deviceId) &&
            principal.AllowedDevices is { Count: > 0 } &&
            !principal.AllowedDevices.Contains(deviceId, StringComparer.OrdinalIgnoreCase) &&
            !principal.Roles.Contains(CcsRoles.SuperAdmin, StringComparer.OrdinalIgnoreCase))
        {
            return AuthorizationDecision.Deny(
                $"Principal '{principal.UserName}' is not authorized for device '{deviceId}'.", permission);
        }

        return AuthorizationDecision.Allow();
    }

    public void EnsureAuthorized(SecurityPrincipal principal, string permission, string? deviceId = null)
    {
        var decision = Authorize(principal, permission, deviceId);
        if (!decision.Allowed)
            throw new UnauthorizedAccessException(decision.Reason);
    }
}
