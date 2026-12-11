using System;
using System.Collections.Generic;

namespace Maximus.Reporting.Engine.Security
{
    public enum ReportActionPermission
    {
        View,
        Export,
        Sign,
        Configure
    }

    public sealed class OrganizationModel
    {
        public long Id { get; set; }
        public string OrgCode { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
    }

    public sealed class CompanyModel
    {
        public long Id { get; set; }
        public long OrganizationId { get; set; }
        public string CompanyCode { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
    }

    public sealed class DepartmentModel
    {
        public long Id { get; set; }
        public long SiteConfigurationId { get; set; }
        public string DepartmentCode { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? AreaType { get; set; }
        public bool IsActive { get; set; } = true;
    }

    public sealed class UserSiteAccessRule
    {
        public string UserName { get; set; } = string.Empty;
        public long? OrganizationId { get; set; }
        public long? SiteConfigurationId { get; set; }
        public long? DepartmentId { get; set; }
        public string RoleName { get; set; } = "Viewer";
        public bool CanView { get; set; } = true;
        public bool CanExport { get; set; }
        public bool CanSign { get; set; }
        public bool CanConfigure { get; set; }
        public bool IsActive { get; set; } = true;
    }

    public sealed class TenantContext
    {
        public string UserName { get; set; } = "anonymous";
        public long? OrganizationId { get; set; }
        public long? ActiveSiteId { get; set; }
        public string ActiveSiteCode { get; set; } = "DEFAULT";
        public long? DepartmentId { get; set; }
        public bool IsAuthenticated { get; set; }
        public HashSet<string> Roles { get; set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public HashSet<long> AllowedSiteIds { get; set; } = new HashSet<long>();
        public bool CanView { get; set; } = true;
        public bool CanExport { get; set; } = true;
        public bool CanSign { get; set; }
        public bool CanConfigure { get; set; }

        public bool IsSuperAdmin =>
            Roles.Contains("SuperAdmin") || Roles.Contains("SystemAdmin");

        public static TenantContext SystemAdmin(string userName = "admin") => new()
        {
            UserName = userName,
            IsAuthenticated = true,
            Roles = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "SuperAdmin" },
            CanView = true,
            CanExport = true,
            CanSign = true,
            CanConfigure = true
        };
    }

    public sealed class TenantAccessDecision
    {
        public bool Allowed { get; set; }
        public string Reason { get; set; } = string.Empty;

        public static TenantAccessDecision Allow() => new() { Allowed = true, Reason = "Authorized" };
        public static TenantAccessDecision Deny(string reason) => new() { Allowed = false, Reason = reason };
    }
}
