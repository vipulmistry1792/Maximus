using System.Collections.Concurrent;
using System.Security.Claims;
using System.Text.Json;
using Maximus.Auth.Core.Models;
using Maximus.Auth.Core.Services;
using Maximus.Auth.Infrastructure;
using Maximus.Configuration;
using Maximus.Core.Security;

namespace Maximus.ConfigUI.Services;

public static class CcsAuthPolicies
{
    public const string View = "RequireView";
    public const string Engineering = "RequireEngineering";
    public const string DeviceWrite = "RequireDeviceWrite";
    public const string LicenseAdmin = "RequireLicenseAdmin";
    public const string SecurityAdmin = "RequireSecurityAdmin";
    public const string AuditView = "RequireAuditView";
}

/// <summary>
/// Tracks revoked session IDs and user-level invalidation watermarks so admins can
/// immediately terminate active ConfigUI cookie sessions.
/// </summary>
public sealed class SessionRevocationRegistry
{
    private readonly ConcurrentDictionary<string, DateTimeOffset> _revokedSessions = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, DateTimeOffset> _userRevokedBefore = new(StringComparer.OrdinalIgnoreCase);

    public void RevokeSession(string sessionId)
    {
        if (!string.IsNullOrWhiteSpace(sessionId))
            _revokedSessions[sessionId] = DateTimeOffset.UtcNow;
    }

    public void RevokeAllForUser(string username)
    {
        if (!string.IsNullOrWhiteSpace(username))
            _userRevokedBefore[username.Trim()] = DateTimeOffset.UtcNow;
    }

    public bool IsRevoked(ClaimsPrincipal principal)
    {
        var sid = principal.FindFirst("ccs:sid")?.Value;
        if (!string.IsNullOrWhiteSpace(sid) && _revokedSessions.ContainsKey(sid))
            return true;

        var name = principal.Identity?.Name;
        var issuedStr = principal.FindFirst("ccs:iat")?.Value;
        if (!string.IsNullOrWhiteSpace(name) &&
            _userRevokedBefore.TryGetValue(name, out var revokedAt) &&
            long.TryParse(issuedStr, out long issuedTicks) &&
            new DateTimeOffset(issuedTicks, TimeSpan.Zero) <= revokedAt)
        {
            return true;
        }
        return false;
    }
}

public sealed record ConfigUiAuthResult(bool Succeeded, ClaimsPrincipal? Principal, string ErrorMessage, bool RequiresSetup = false);

/// <summary>
/// Authenticates ConfigUI users against the 21 CFR Part 11 SQL authentication database
/// (<see cref="AuthenticationService"/>) when provisioned, or against a DPAPI-protected
/// local PBKDF2-HMAC-SHA256 administrator store when Auth tables are not present.
/// Zero hardcoded plaintext credentials exist anywhere.
/// </summary>
public sealed class ConfigUiAuthService
{
    private sealed class LocalAdminRecord
    {
        public string Username { get; set; } = "";
        public string Role { get; set; } = CcsRoles.SuperAdmin;
        public string Hash { get; set; } = "";
        public string Salt { get; set; } = "";
        public DateTimeOffset CreatedAtUtc { get; set; }
    }

    private readonly string _connStr;
    private readonly ISecretProtectionService _secrets;
    private readonly ISecurityAuditService _audit;
    private readonly ILogger<ConfigUiAuthService> _log;
    private readonly PasswordHasher _hasher = new(useCapicomSha1: false) { AllowPlaintextLegacyPasswords = false };
    private readonly string _localStorePath;
    private readonly object _fileLock = new();

    public ConfigUiAuthService(
        CcsOptions options,
        ISecretProtectionService secrets,
        ICredentialProvider credentials,
        ISecurityAuditService audit,
        ILogger<ConfigUiAuthService> log,
        string? localStoreOverride = null)
    {
        _connStr = credentials.ResolveConnectionString(options.Database.ConnectionString);
        _secrets = secrets;
        _audit = audit;
        _log = log;
        _localStorePath = localStoreOverride ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "Velox", "CCS", "configui_admins.dpapi.json");
    }

    public async Task<bool> RequiresFirstTimeSetupAsync(CancellationToken ct = default)
    {
        if (await HasSqlUsersAsync(ct).ConfigureAwait(false))
            return false;
        return ReadLocalAdmins().Count == 0;
    }

    public async Task<PasswordValidationResult> InitializeFirstAdminAsync(
        string username, string password, string confirmPassword, string? sourceIp, CancellationToken ct = default)
    {
        var result = new PasswordValidationResult();
        if (!await RequiresFirstTimeSetupAsync(ct).ConfigureAwait(false))
        {
            result.Errors.Add("Administrator bootstrap is already complete.");
            return result;
        }
        if (!DomainValidation.IsSafeBusinessKey(username))
        {
            result.Errors.Add("Username contains invalid characters.");
            return result;
        }

        var policy = new PasswordPolicyValidator();
        var settings = new SecuritySettings
        {
            MinPasswordLength = 10,
            MaxPasswordLength = 64,
            RequireUppercase = true,
            RequireLowercase = true,
            MinNumericChars = 1,
            MinSymbolChars = 1
        };
        var validation = policy.Validate(password, confirmPassword, null, settings, Array.Empty<PasswordHistoryRecord>(), _hasher);
        if (!validation.IsValid)
            return validation;

        string hash = _hasher.HashPassword(password, out string salt);
        SaveLocalAdmin(new LocalAdminRecord
        {
            Username = username.Trim(),
            Role = CcsRoles.SuperAdmin,
            Hash = hash,
            Salt = salt,
            CreatedAtUtc = DateTimeOffset.UtcNow
        });

        await _audit.RecordAsync(new SecurityAuditEvent(
            DateTimeOffset.UtcNow, username.Trim(), "ConfigUI.BootstrapAdminCreated", "ConfigUI",
            "Allowed", Guid.NewGuid().ToString("N")[..12], "Initial SuperAdmin created via setup", sourceIp), ct).ConfigureAwait(false);

        return result;
    }

    public async Task<ConfigUiAuthResult> AuthenticateAsync(string username, string password, string? sourceIp, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
            return new ConfigUiAuthResult(false, null, "Username and password are required.");

        string corrId = Guid.NewGuid().ToString("N")[..12];

        // 1. Try 21 CFR Part 11 SQL Auth database if Auth schema exists
        if (await HasSqlUsersAsync(ct).ConfigureAwait(false))
        {
            try
            {
                var repo = new SqlAuthRepository(_connStr);
                var authSvc = new AuthenticationService(
                    repo,
                    _hasher,
                    new PasswordPolicyValidator(),
                    new PasswordExpiryService(),
                    new AccountLockoutService());

                var res = await authSvc.AuthenticateAsync(username.Trim(), password, sourceIp ?? "ConfigUI", ct).ConfigureAwait(false);
                if (res.IsSuccess && res.User != null)
                {
                    var role = MapGroupToRole(res.User.GroupName, res.User.GroupId);
                    var principal = BuildPrincipal(res.User.UserId.ToString(), res.User.Username, res.User.DisplayName, role);
                    await _audit.RecordAsync(new SecurityAuditEvent(
                        DateTimeOffset.UtcNow, res.User.Username, "ConfigUI.Login", "ConfigUI",
                        "Allowed", corrId, $"Role={role}; Source=SqlAuth", sourceIp), ct).ConfigureAwait(false);
                    return new ConfigUiAuthResult(true, principal, string.Empty);
                }

                await _audit.RecordAsync(new SecurityAuditEvent(
                    DateTimeOffset.UtcNow, username.Trim(), "ConfigUI.Login", "ConfigUI",
                    "Denied", corrId, res.Message, sourceIp), ct).ConfigureAwait(false);
                return new ConfigUiAuthResult(false, null, res.Message);
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "SQL Auth lookup failed; falling back to protected local store if configured.");
            }
        }

        // 2. Protected local DPAPI/PBKDF2 admin store
        var locals = ReadLocalAdmins();
        if (locals.Count == 0)
            return new ConfigUiAuthResult(false, null, "No administrator configured. Complete initial setup first.", RequiresSetup: true);

        var match = locals.FirstOrDefault(u => u.Username.Equals(username.Trim(), StringComparison.OrdinalIgnoreCase));
        if (match == null || !_hasher.VerifyPassword(password, match.Hash, match.Salt))
        {
            await _audit.RecordAsync(new SecurityAuditEvent(
                DateTimeOffset.UtcNow, username.Trim(), "ConfigUI.Login", "ConfigUI",
                "Denied", corrId, "Invalid credentials (LocalStore)", sourceIp), ct).ConfigureAwait(false);
            return new ConfigUiAuthResult(false, null, "Invalid username or password.");
        }

        var localPrincipal = BuildPrincipal(match.Username, match.Username, match.Username, match.Role);
        await _audit.RecordAsync(new SecurityAuditEvent(
            DateTimeOffset.UtcNow, match.Username, "ConfigUI.Login", "ConfigUI",
            "Allowed", corrId, $"Role={match.Role}; Source=LocalProtectedStore", sourceIp), ct).ConfigureAwait(false);
        return new ConfigUiAuthResult(true, localPrincipal, string.Empty);
    }

    public static SecurityPrincipal ToSecurityPrincipal(ClaimsPrincipal? user, string? sourceIp = null)
    {
        if (user?.Identity is null || !user.Identity.IsAuthenticated)
            return SecurityPrincipal.Anonymous;

        var roles = user.FindAll(ClaimTypes.Role).Select(c => c.Value).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var uid = user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? user.Identity.Name ?? "";
        return new SecurityPrincipal(uid, user.Identity.Name ?? uid, roles, IsAuthenticated: true, SourceIp: sourceIp);
    }

    private static ClaimsPrincipal BuildPrincipal(string userId, string username, string? displayName, string role)
    {
        var sid = Guid.NewGuid().ToString("N");
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId),
            new(ClaimTypes.Name, username),
            new("display_name", string.IsNullOrWhiteSpace(displayName) ? username : displayName),
            new(ClaimTypes.Role, role),
            new("ccs:sid", sid),
            new("ccs:iat", DateTimeOffset.UtcNow.Ticks.ToString())
        };
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "ConfigUiCookie"));
    }

    public static string MapGroupToRole(string? groupName, int groupId)
    {
        var g = (groupName ?? "").Trim();
        if (g.Contains("Super", StringComparison.OrdinalIgnoreCase)) return CcsRoles.SuperAdmin;
        if (g.Contains("Security", StringComparison.OrdinalIgnoreCase)) return CcsRoles.SecurityAdmin;
        if (g.Contains("Admin", StringComparison.OrdinalIgnoreCase)) return CcsRoles.SystemAdmin;
        if (g.Contains("Eng", StringComparison.OrdinalIgnoreCase)) return CcsRoles.Engineer;
        if (g.Contains("Maint", StringComparison.OrdinalIgnoreCase)) return CcsRoles.Maintenance;
        if (g.Contains("Audit", StringComparison.OrdinalIgnoreCase) || g.Contains("QA", StringComparison.OrdinalIgnoreCase)) return CcsRoles.Auditor;
        if (g.Contains("Oper", StringComparison.OrdinalIgnoreCase)) return CcsRoles.Operator;
        if (g.Contains("View", StringComparison.OrdinalIgnoreCase)) return CcsRoles.Viewer;

        return groupId switch
        {
            1 => CcsRoles.SuperAdmin,
            2 => CcsRoles.Engineer,
            3 => CcsRoles.Operator,
            4 => CcsRoles.Auditor,
            _ => CcsRoles.Viewer
        };
    }

    private async Task<bool> HasSqlUsersAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_connStr) || !_connStr.Contains("Server=", StringComparison.OrdinalIgnoreCase))
            return false;
        try
        {
            using var conn = new Microsoft.Data.SqlClient.SqlConnection(_connStr);
            await conn.OpenAsync(ct).ConfigureAwait(false);
            using var cmd = new Microsoft.Data.SqlClient.SqlCommand(
                "SELECT CASE WHEN OBJECT_ID('dbo.Users','U') IS NOT NULL AND OBJECT_ID('dbo.usp_GetUserForAuthentication','P') IS NOT NULL THEN COUNT(1) ELSE -1 END FROM dbo.Users", conn);
            // Safe check: avoid invalid object error if Users doesn't exist
            cmd.CommandText = "IF OBJECT_ID('dbo.Users','U') IS NOT NULL AND OBJECT_ID('dbo.usp_GetUserForAuthentication','P') IS NOT NULL SELECT COUNT(1) FROM dbo.Users ELSE SELECT -1";
            var res = Convert.ToInt32(await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false));
            return res > 0;
        }
        catch { return false; }
    }

    private List<LocalAdminRecord> ReadLocalAdmins()
    {
        lock (_fileLock)
        {
            if (!File.Exists(_localStorePath)) return new List<LocalAdminRecord>();
            try
            {
                var content = File.ReadAllText(_localStorePath);
                var json = _secrets.IsProtected(content) ? _secrets.Unprotect(content) : content;
                return JsonSerializer.Deserialize<List<LocalAdminRecord>>(json) ?? new List<LocalAdminRecord>();
            }
            catch { return new List<LocalAdminRecord>(); }
        }
    }

    private void SaveLocalAdmin(LocalAdminRecord rec)
    {
        lock (_fileLock)
        {
            var dir = Path.GetDirectoryName(_localStorePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var list = ReadLocalAdmins();
            list.RemoveAll(x => x.Username.Equals(rec.Username, StringComparison.OrdinalIgnoreCase));
            list.Add(rec);
            var json = JsonSerializer.Serialize(list);
            string payload = OperatingSystem.IsWindows() ? _secrets.Protect(json) : json;
            File.WriteAllText(_localStorePath, payload);
        }
    }
}
