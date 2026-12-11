using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Maximus.Reporting.Engine.Abstractions;
using Maximus.Reporting.Engine.Configuration;

namespace Maximus.Reporting.Engine.Security
{
    /// <summary>
    /// Enforces multi-organization, multi-site, and RBAC isolation across APIs,
    /// DataSource queries, caches, and document storage directories.
    /// </summary>
    public sealed class TenantIsolationService
    {
        private static readonly Regex SafeSiteCodeRegex = new(@"[^A-Za-z0-9_-]", RegexOptions.Compiled);

        public TenantAccessDecision AuthorizeDataSourceAccess(TenantContext ctx, DataSourceDefinition ds)
        {
            if (ctx == null) throw new ArgumentNullException(nameof(ctx));
            if (ds == null) throw new ArgumentNullException(nameof(ds));

            if (!ctx.IsAuthenticated)
                return TenantAccessDecision.Deny("Unauthenticated principal cannot access datasources.");

            if (ctx.IsSuperAdmin)
                return TenantAccessDecision.Allow();

            if (ds.OrganizationId.HasValue && ctx.OrganizationId.HasValue && ds.OrganizationId.Value != ctx.OrganizationId.Value)
                return TenantAccessDecision.Deny($"Cross-organization access denied for DataSource '{ds.DataSourceKey}'.");

            if (ds.SiteConfigurationId.HasValue)
            {
                if (!ctx.AllowedSiteIds.Contains(ds.SiteConfigurationId.Value))
                    return TenantAccessDecision.Deny($"Site access denied for DataSource '{ds.DataSourceKey}' (Site {ds.SiteConfigurationId}).");

                if (ctx.ActiveSiteId.HasValue && ctx.ActiveSiteId.Value != ds.SiteConfigurationId.Value)
                    return TenantAccessDecision.Deny($"Active site mismatch for DataSource '{ds.DataSourceKey}'.");
            }

            return TenantAccessDecision.Allow();
        }

        public TenantAccessDecision AuthorizeReportAccess(
            TenantContext ctx,
            ReportCatalogEntry report,
            ReportActionPermission action)
        {
            if (ctx == null) throw new ArgumentNullException(nameof(ctx));
            if (report == null) throw new ArgumentNullException(nameof(report));

            if (!ctx.IsAuthenticated)
                return TenantAccessDecision.Deny("Unauthenticated principal cannot access reports.");

            if (ctx.IsSuperAdmin)
                return TenantAccessDecision.Allow();

            if (report.SiteConfigurationId.HasValue && !ctx.AllowedSiteIds.Contains(report.SiteConfigurationId.Value))
                return TenantAccessDecision.Deny($"Site access denied for report '{report.ReportKey}'.");

            if (!string.IsNullOrWhiteSpace(report.AllowedRolesCsv))
            {
                var allowedRoles = report.AllowedRolesCsv!
                    .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(r => r.Trim());
                if (!allowedRoles.Any(r => ctx.Roles.Contains(r)))
                    return TenantAccessDecision.Deny($"Role not authorized for report '{report.ReportKey}'.");
            }

            bool hasCap = action switch
            {
                ReportActionPermission.View => ctx.CanView || HasAnyRole(ctx, "Viewer", "Operator", "Engineer", "Auditor", "QA", "QAManager", "Supervisor"),
                ReportActionPermission.Export => ctx.CanExport || HasAnyRole(ctx, "Operator", "Engineer", "Auditor", "QA", "QAManager", "Supervisor"),
                ReportActionPermission.Sign => ctx.CanSign || HasAnyRole(ctx, "Supervisor", "QA", "QAManager", "Engineer"),
                ReportActionPermission.Configure => ctx.CanConfigure || HasAnyRole(ctx, "Engineer", "SecurityAdmin"),
                _ => false
            };

            return hasCap
                ? TenantAccessDecision.Allow()
                : TenantAccessDecision.Deny($"Permission '{action}' denied for user '{ctx.UserName}'.");
        }

        public string GetSiteScopedCacheKey(TenantContext ctx, string baseKey)
        {
            var org = ctx.OrganizationId?.ToString() ?? "global";
            var site = ctx.ActiveSiteId?.ToString() ?? "all";
            return $"org:{org}:site:{site}:{baseKey}";
        }

        public string ResolveSiteStoragePath(TenantContext ctx, string rootDirectory, string relativeFileName)
        {
            if (string.IsNullOrWhiteSpace(rootDirectory))
                throw new ArgumentException("Root directory is required.", nameof(rootDirectory));
            if (string.IsNullOrWhiteSpace(relativeFileName))
                throw new ArgumentException("File name is required.", nameof(relativeFileName));

            var cleanSite = SafeSiteCodeRegex.Replace(
                string.IsNullOrWhiteSpace(ctx.ActiveSiteCode) ? "DEFAULT" : ctx.ActiveSiteCode.Trim(),
                "_");

            var siteRoot = Path.GetFullPath(Path.Combine(rootDirectory, "Sites", cleanSite));
            var normalizedSiteRoot = siteRoot.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var candidate = Path.GetFullPath(Path.Combine(siteRoot, Path.GetFileName(relativeFileName)));

            if (!candidate.StartsWith(normalizedSiteRoot, StringComparison.OrdinalIgnoreCase))
                throw new UnauthorizedAccessException("Storage path escapes isolated site folder.");

            return candidate;
        }

        public void BindTenantParameters(TenantContext ctx, IDictionary<string, object?> parameters)
        {
            if (ctx == null || parameters == null) return;
            parameters["orgId"] = ctx.OrganizationId;
            parameters["siteId"] = ctx.ActiveSiteId;
            parameters["deptId"] = ctx.DepartmentId;
            parameters["currentUser"] = ctx.UserName;
        }

        private static bool HasAnyRole(TenantContext ctx, params string[] roles) =>
            roles.Any(r => ctx.Roles.Contains(r));
    }
}
