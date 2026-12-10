using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;
using Maximus.Core.Enums;

namespace Maximus.Core.Security;

/// <summary>Enterprise RBAC role identifiers (deny-by-default).</summary>
public static class CcsRoles
{
    public const string SuperAdmin = "SuperAdmin";
    public const string SystemAdmin = "SystemAdmin";
    public const string SecurityAdmin = "SecurityAdmin";
    public const string Engineer = "Engineer";
    public const string Operator = "Operator";
    public const string Maintenance = "Maintenance";
    public const string Viewer = "Viewer";
    public const string Auditor = "Auditor";
    public const string SystemService = "SystemService";

    public static readonly string[] AllHumanRoles =
    {
        SuperAdmin, SystemAdmin, SecurityAdmin, Engineer, Operator, Maintenance, Viewer, Auditor
    };
}

/// <summary>Granular RBAC permission constants enforced at backend boundaries.</summary>
public static class CcsPermissions
{
    public const string UsersView = "Users.View";
    public const string UsersCreate = "Users.Create";
    public const string UsersUpdate = "Users.Update";
    public const string UsersDisable = "Users.Disable";
    public const string RolesManage = "Roles.Manage";

    public const string DevicesView = "Devices.View";
    public const string DevicesCreate = "Devices.Create";
    public const string DevicesUpdate = "Devices.Update";
    public const string DevicesDelete = "Devices.Delete";

    public const string TagsRead = "Tags.Read";
    public const string TagsWrite = "Tags.Write";
    public const string PlcWrite = "PLC.Write";

    public const string AlarmsView = "Alarms.View";
    public const string AlarmsAcknowledge = "Alarms.Acknowledge";

    public const string ConfigurationView = "Configuration.View";
    public const string ConfigurationUpdate = "Configuration.Update";

    public const string ReportsView = "Reports.View";
    public const string ReportsExport = "Reports.Export";

    public const string AuditView = "Audit.View";
    public const string SecurityManage = "Security.Manage";
    public const string LicensesManage = "Licenses.Manage";

    public static readonly string[] All =
    {
        UsersView, UsersCreate, UsersUpdate, UsersDisable, RolesManage,
        DevicesView, DevicesCreate, DevicesUpdate, DevicesDelete,
        TagsRead, TagsWrite, PlcWrite,
        AlarmsView, AlarmsAcknowledge,
        ConfigurationView, ConfigurationUpdate,
        ReportsView, ReportsExport,
        AuditView, SecurityManage, LicensesManage
    };
}

/// <summary>Trusted boundary classifications for architecture enforcement.</summary>
public enum TrustBoundary
{
    PublicWebUi = 0,
    AuthenticatedConfigUi = 1,
    ServiceControlPlane = 2,
    DatabaseStorage = 3,
    OtFieldNetwork = 4,
    LocalHostStorage = 5
}

/// <summary>Authenticated user or explicit internal service principal.</summary>
public sealed record SecurityPrincipal(
    string UserId,
    string UserName,
    IReadOnlyCollection<string> Roles,
    bool IsAuthenticated,
    bool IsSystemService = false,
    string? SourceIp = null,
    string? CorrelationId = null,
    IReadOnlyCollection<string>? ExplicitPermissions = null,
    IReadOnlyCollection<string>? AllowedDevices = null)
{
    public static SecurityPrincipal Anonymous =>
        new("", "anonymous", Array.Empty<string>(), IsAuthenticated: false);

    public static SecurityPrincipal CreateSystemService(string serviceIdentity, string? correlationId = null, params string[] permissions)
        => new(serviceIdentity, serviceIdentity, new[] { CcsRoles.SystemService }, IsAuthenticated: true, IsSystemService: true,
               CorrelationId: correlationId, ExplicitPermissions: permissions);
}

public sealed record AuthorizationDecision(bool Allowed, string Reason, string? RequiredPermission = null)
{
    public static AuthorizationDecision Allow() => new(true, "Authorized");
    public static AuthorizationDecision Deny(string reason, string? perm = null) => new(false, reason, perm);
}

public sealed record IndustrialWriteRequest(
    SecurityPrincipal Principal,
    string ServerId,
    string DeviceId,
    string TagName,
    string NodeId,
    object? Value,
    TagDataType DataType,
    DeviceStatus DeviceStatus,
    bool IsSimulationMode,
    double? MinEngineeringValue = null,
    double? MaxEngineeringValue = null,
    bool IsReadOnlyTag = false,
    string? SecondaryApproverUserName = null,
    string? Reason = null);

public sealed record WriteAuthorizationResult(bool Allowed, string Reason, bool RequiresDualConfirmation = false)
{
    public static WriteAuthorizationResult Allow() => new(true, "Allowed");
    public static WriteAuthorizationResult Deny(string reason, bool dual = false) => new(false, reason, dual);
}

public sealed record SecurityAuditEvent(
    DateTimeOffset TimestampUtc,
    string UserIdentity,
    string Action,
    string TargetResource,
    string Outcome,
    string CorrelationId,
    string? Details = null,
    string? SourceDetails = null);

public sealed record CertificateCheckRequest(
    X509Certificate2 Certificate,
    X509Chain? Chain,
    SslPolicyErrors SslPolicyErrors,
    string? ExpectedHost = null,
    bool RequireChainValidation = true,
    int ExpiryWarningDays = 30);

public sealed record CertificateCheckResult(bool IsValid, bool IsExpiringSoon, string Reason);

public interface IPermissionService
{
    IReadOnlySet<string> GetEffectivePermissions(SecurityPrincipal principal);
    bool HasPermission(SecurityPrincipal principal, string permission);
}

public interface IAuthorizationService
{
    AuthorizationDecision Authorize(SecurityPrincipal principal, string permission, string? deviceId = null);
    void EnsureAuthorized(SecurityPrincipal principal, string permission, string? deviceId = null);
}

public interface ISecurityService
{
    SecurityPrincipal GetCurrentPrincipal();
    bool VerifyAccess(string permission, string? deviceId = null);
}

public interface ISecretProtectionService
{
    string Protect(string plaintext);
    string Unprotect(string protectedOrPlaintext);
    bool IsProtected(string? value);
    string RedactConnectionString(string? connectionString);
    string RedactSecrets(string? text);
}

public interface ICredentialProvider
{
    string ResolveSecret(string? valueOrReference);
    string ResolveConnectionString(string? connectionString);
}

public interface ISecurityAuditService
{
    Task RecordAsync(SecurityAuditEvent evt, CancellationToken ct = default);
}

public interface ICertificateValidationService
{
    CertificateCheckResult Validate(CertificateCheckRequest request);
}

public interface IIndustrialWriteAuthorizationService
{
    Task<WriteAuthorizationResult> AuthorizeWriteAsync(IndustrialWriteRequest request, CancellationToken ct = default);
}

/// <summary>Domain identifier &amp; path validation helpers.</summary>
public static class DomainValidation
{
    private static readonly Regex SqlIdentifierRe = new(@"^[A-Za-z_][A-Za-z0-9_]{0,127}$", RegexOptions.Compiled);
    private static readonly Regex BusinessKeyRe = new(@"^[A-Za-z0-9_.\-:]{1,128}$", RegexOptions.Compiled);

    public static bool IsSafeSqlIdentifier(string? identifier)
        => !string.IsNullOrWhiteSpace(identifier) && SqlIdentifierRe.IsMatch(identifier);

    public static bool IsSafeBusinessKey(string? key)
        => !string.IsNullOrWhiteSpace(key) && BusinessKeyRe.IsMatch(key);

    public static bool HasDangerousFormulaPrefix(string? value)
    {
        if (string.IsNullOrEmpty(value)) return false;
        char first = value[0];
        if (first is '=' or '+' or '@' or '\t' or '\r') return true;
        if (first == '-' && !double.TryParse(value, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out _))
            return true;
        return false;
    }

    public static string SanitizeSpreadsheetCell(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        return HasDangerousFormulaPrefix(value) ? "'" + value : value;
    }
}
