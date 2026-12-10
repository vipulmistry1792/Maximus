using System;
using System.Collections.Generic;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using Maximus.Auth.Core.Models;

#if NETFRAMEWORK
using System.Data.SqlClient;
#else
using Microsoft.Data.SqlClient;
#endif

namespace Maximus.Auth.Infrastructure;

public sealed class SqlAuthRepository : IAuthRepository
{
    private readonly string _connectionString;
    private readonly IWinCcAuditTrailRepository? _auditTrailRepository;

    public SqlAuthRepository(string connectionString, IWinCcAuditTrailRepository? auditTrailRepository = null)
    {
        _connectionString = connectionString ?? throw new ArgumentNullException(nameof(connectionString));
        _auditTrailRepository = auditTrailRepository;
    }

    private SqlConnection CreateConnection() => new SqlConnection(_connectionString);

    public async Task<SecuritySettings> GetSecuritySettingsAsync(CancellationToken ct = default)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync(ct).ConfigureAwait(false);

        using var cmd = new SqlCommand("dbo.usp_GetSecuritySettings", conn)
        {
            CommandType = CommandType.StoredProcedure
        };

        using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        if (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            return new SecuritySettings
            {
                Id = reader.GetInt32(reader.GetOrdinal("Id")),
                MinPasswordLength = reader.GetInt32(reader.GetOrdinal("MinPasswordLength")),
                MaxPasswordLength = reader.GetInt32(reader.GetOrdinal("MaxPasswordLength")),
                MinAlphaChars = reader.GetInt32(reader.GetOrdinal("MinAlphaChars")),
                MinNumericChars = reader.GetInt32(reader.GetOrdinal("MinNumericChars")),
                MinSymbolChars = reader.GetInt32(reader.GetOrdinal("MinSymbolChars")),
                RequireUppercase = reader.GetBoolean(reader.GetOrdinal("RequireUppercase")),
                RequireLowercase = reader.GetBoolean(reader.GetOrdinal("RequireLowercase")),
                MinUppercaseChars = GetOptionalInt(reader, "MinUppercaseChars", 1),
                MinLowercaseChars = GetOptionalInt(reader, "MinLowercaseChars", 1),
                PasswordExpiryDays = reader.GetInt32(reader.GetOrdinal("PasswordExpiryDays")),
                ExpiryNotificationDays = reader.GetInt32(reader.GetOrdinal("ExpiryNotificationDays")),
                FailedLoginAttempts = reader.GetInt32(reader.GetOrdinal("FailedLoginAttempts")),
                LockoutDurationMinutes = reader.GetInt32(reader.GetOrdinal("LockoutDurationMinutes")),
                PasswordHistoryCount = reader.GetInt32(reader.GetOrdinal("PasswordHistoryCount")),
                AutoLogoutMinutes = reader.GetInt32(reader.GetOrdinal("AutoLogoutMinutes")),
                LastUpdated = reader.GetDateTime(reader.GetOrdinal("LastUpdated"))
            };
        }

        return new SecuritySettings();
    }

    public async Task UpdateSecuritySettingsAsync(SecuritySettings settings, string? modifiedBy, CancellationToken ct = default)
    {
        if (settings == null) throw new ArgumentNullException(nameof(settings));

        using var conn = CreateConnection();
        await conn.OpenAsync(ct).ConfigureAwait(false);

        using var cmd = new SqlCommand("dbo.usp_UpdateSecuritySettings", conn)
        {
            CommandType = CommandType.StoredProcedure
        };

        cmd.Parameters.AddWithValue("@MinPasswordLength", settings.MinPasswordLength);
        cmd.Parameters.AddWithValue("@MaxPasswordLength", settings.MaxPasswordLength);
        cmd.Parameters.AddWithValue("@MinAlphaChars", settings.MinAlphaChars);
        cmd.Parameters.AddWithValue("@MinNumericChars", settings.MinNumericChars);
        cmd.Parameters.AddWithValue("@MinSymbolChars", settings.MinSymbolChars);
        cmd.Parameters.AddWithValue("@RequireUppercase", settings.RequireUppercase);
        cmd.Parameters.AddWithValue("@RequireLowercase", settings.RequireLowercase);
        cmd.Parameters.AddWithValue("@MinUppercaseChars", settings.MinUppercaseChars);
        cmd.Parameters.AddWithValue("@MinLowercaseChars", settings.MinLowercaseChars);
        cmd.Parameters.AddWithValue("@PasswordExpiryDays", settings.PasswordExpiryDays);
        cmd.Parameters.AddWithValue("@ExpiryNotificationDays", settings.ExpiryNotificationDays);
        cmd.Parameters.AddWithValue("@FailedLoginAttempts", settings.FailedLoginAttempts);
        cmd.Parameters.AddWithValue("@LockoutDurationMinutes", settings.LockoutDurationMinutes);
        cmd.Parameters.AddWithValue("@PasswordHistoryCount", settings.PasswordHistoryCount);
        cmd.Parameters.AddWithValue("@AutoLogoutMinutes", settings.AutoLogoutMinutes);
        cmd.Parameters.AddWithValue("@ModifiedBy", (object?)modifiedBy ?? DBNull.Value);

        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task<UserAccount?> GetUserForAuthAsync(string username, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(username)) return null;

        using var conn = CreateConnection();
        await conn.OpenAsync(ct).ConfigureAwait(false);

        using var cmd = new SqlCommand("dbo.usp_GetUserForAuthentication", conn)
        {
            CommandType = CommandType.StoredProcedure
        };
        cmd.Parameters.AddWithValue("@Username", username.Trim());

        using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        if (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            return MapUserAccount(reader);
        }

        return null;
    }

    public async Task RecordLoginSuccessAsync(int userId, string? station, string? username = null, CancellationToken ct = default)
    {
        string? resolvedUsername = username;

        using var conn = CreateConnection();
        await conn.OpenAsync(ct).ConfigureAwait(false);

        using var cmd = new SqlCommand("dbo.usp_RecordLoginSuccess", conn)
        {
            CommandType = CommandType.StoredProcedure
        };
        cmd.Parameters.AddWithValue("@UserId", userId);
        cmd.Parameters.AddWithValue("@Station", (object?)station ?? DBNull.Value);

        var pUsername = new SqlParameter("@ResolvedUsername", SqlDbType.NVarChar, 50)
        {
            Direction = ParameterDirection.Output
        };
        cmd.Parameters.Add(pUsername);

        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);

        if (string.IsNullOrWhiteSpace(resolvedUsername))
        {
            resolvedUsername = pUsername.Value as string;
        }

        // Dual audit logging to external Siemens WinCC Audit table (CL_TRAILDATA)
        if (_auditTrailRepository != null && !string.IsNullOrWhiteSpace(resolvedUsername))
        {
            try
            {
                await _auditTrailRepository.WriteAuditTrailEntryAsync(
                    resolvedUsername!,
                    "UserLoginSuccess",
                    $"User '{resolvedUsername}' logged in successfully",
                    null,
                    null,
                    "Login",
                    "Success",
                    "Login",
                    station,
                    ct).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.WriteLine($"[SqlAuthRepository] Dual audit logging to WinCC CL_TRAILDATA failed: {ex.Message}");
            }
        }
    }

    public async Task RecordLoginFailureAsync(string username, string? station, CancellationToken ct = default)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync(ct).ConfigureAwait(false);

        using var cmd = new SqlCommand("dbo.usp_RecordLoginFailure", conn)
        {
            CommandType = CommandType.StoredProcedure
        };
        cmd.Parameters.AddWithValue("@Username", username);
        cmd.Parameters.AddWithValue("@Station", (object?)station ?? DBNull.Value);

        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);

        // Dual audit logging to external Siemens WinCC Audit table (CL_TRAILDATA)
        if (_auditTrailRepository != null && !string.IsNullOrWhiteSpace(username))
        {
            try
            {
                await _auditTrailRepository.WriteAuditTrailEntryAsync(
                    username,
                    "UserLoginFailed",
                    $"User '{username}' login failed: Invalid credentials entered",
                    null,
                    null,
                    "Login",
                    "Failed",
                    "Login",
                    station,
                    ct).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.WriteLine($"[SqlAuthRepository] Dual audit failure logging to WinCC CL_TRAILDATA failed: {ex.Message}");
            }
        }
    }

    public async Task UpgradePasswordHashAsync(int userId, string newHash, string newSalt, CancellationToken ct = default)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync(ct).ConfigureAwait(false);

        using var cmd = new SqlCommand("dbo.usp_UpgradePasswordHash", conn)
        {
            CommandType = CommandType.StoredProcedure
        };
        cmd.Parameters.AddWithValue("@UserId", userId);
        cmd.Parameters.AddWithValue("@NewHash", newHash);
        cmd.Parameters.AddWithValue("@NewSalt", newSalt);

        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task ChangePasswordAsync(string username, string newHash, string newSalt, string? modifiedBy, string? station, CancellationToken ct = default)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync(ct).ConfigureAwait(false);

        using var cmd = new SqlCommand("dbo.usp_ChangePassword", conn)
        {
            CommandType = CommandType.StoredProcedure
        };
        cmd.Parameters.AddWithValue("@Username", username);
        cmd.Parameters.AddWithValue("@NewHash", newHash);
        cmd.Parameters.AddWithValue("@NewSalt", newSalt);
        cmd.Parameters.AddWithValue("@ModifiedBy", (object?)modifiedBy ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Station", (object?)station ?? DBNull.Value);

        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);

        // Dual audit logging to external Siemens WinCC Audit table (CL_TRAILDATA)
        if (_auditTrailRepository != null)
        {
            try
            {
                string operatorUser = !string.IsNullOrWhiteSpace(modifiedBy) ? modifiedBy! : username;
                await _auditTrailRepository.WriteAuditTrailEntryAsync(
                    operatorUser,
                    "PasswordChanged",
                    $"User '{username}' password changed successfully",
                    null,
                    null,
                    "Password Change",
                    "Success",
                    "ChangePassword",
                    station,
                    ct).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.WriteLine($"[SqlAuthRepository] Dual audit logging for password change failed: {ex.Message}");
            }
        }
    }

    public async Task<IReadOnlyList<PasswordHistoryRecord>> GetPasswordHistoryAsync(int userId, int topCount, CancellationToken ct = default)
    {
        var list = new List<PasswordHistoryRecord>();

        using var conn = CreateConnection();
        await conn.OpenAsync(ct).ConfigureAwait(false);

        using var cmd = new SqlCommand("dbo.usp_GetPasswordHistory", conn)
        {
            CommandType = CommandType.StoredProcedure
        };
        cmd.Parameters.AddWithValue("@UserId", userId);
        cmd.Parameters.AddWithValue("@TopCount", topCount);

        using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            list.Add(new PasswordHistoryRecord
            {
                UserId = userId,
                PasswordHash = reader.GetString(reader.GetOrdinal("PasswordHash")),
                PasswordSalt = reader.IsDBNull(reader.GetOrdinal("PasswordSalt")) ? null : reader.GetString(reader.GetOrdinal("PasswordSalt")),
                ChangedDate = reader.GetDateTime(reader.GetOrdinal("ChangedDate"))
            });
        }

        return list;
    }



    public async Task<IReadOnlyList<UserAccount>> GetUsersAsync(string? search = null, CancellationToken ct = default)
    {
        var list = new List<UserAccount>();

        using var conn = CreateConnection();
        await conn.OpenAsync(ct).ConfigureAwait(false);

        using var cmd = new SqlCommand("dbo.usp_GetUsers", conn)
        {
            CommandType = CommandType.StoredProcedure
        };
        cmd.Parameters.AddWithValue("@Search", (object?)search ?? DBNull.Value);

        using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            list.Add(MapUserAccountSummary(reader));
        }

        return list;
    }



    public async Task CreateUserAsync(string username, string? displayName, string passwordHash, string passwordSalt, int groupId, bool forceChange, string? createdBy, CancellationToken ct = default)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync(ct).ConfigureAwait(false);

        using var cmd = new SqlCommand("dbo.usp_CreateUser", conn)
        {
            CommandType = CommandType.StoredProcedure
        };
        cmd.Parameters.AddWithValue("@Username", username.Trim());
        cmd.Parameters.AddWithValue("@DisplayName", (object?)displayName ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@PasswordHash", passwordHash);
        cmd.Parameters.AddWithValue("@PasswordSalt", passwordSalt);
        cmd.Parameters.AddWithValue("@GroupId", groupId);
        cmd.Parameters.AddWithValue("@ForceChange", forceChange ? 1 : 0);
        cmd.Parameters.AddWithValue("@CreatedBy", (object?)createdBy ?? DBNull.Value);

        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task UpdateUserAsync(int userId, string? displayName, int groupId, int isActive, int isBlocked, bool forceChange, string? modifiedBy, CancellationToken ct = default)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync(ct).ConfigureAwait(false);

        using var cmd = new SqlCommand("dbo.usp_UpdateUser", conn)
        {
            CommandType = CommandType.StoredProcedure
        };
        cmd.Parameters.AddWithValue("@UserId", userId);
        cmd.Parameters.AddWithValue("@DisplayName", (object?)displayName ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@GroupId", groupId);
        cmd.Parameters.AddWithValue("@Is_Active", isActive);
        cmd.Parameters.AddWithValue("@IsBlocked", isBlocked);
        cmd.Parameters.AddWithValue("@ForceChange", forceChange ? 1 : 0);
        cmd.Parameters.AddWithValue("@ModifiedBy", (object?)modifiedBy ?? DBNull.Value);

        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task ResetUserPasswordAsync(int userId, string newHash, string newSalt, string? resetBy, CancellationToken ct = default)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync(ct).ConfigureAwait(false);

        using var cmd = new SqlCommand("dbo.usp_ResetUserPassword", conn)
        {
            CommandType = CommandType.StoredProcedure
        };
        cmd.Parameters.AddWithValue("@UserId", userId);
        cmd.Parameters.AddWithValue("@NewHash", newHash);
        cmd.Parameters.AddWithValue("@NewSalt", newSalt);
        cmd.Parameters.AddWithValue("@ResetBy", (object?)resetBy ?? DBNull.Value);

        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task LogAuditAsync(string? username, string action, string? details = null, string? oldValue = null, string? newValue = null, string? reason = null, string? result = null, string? screen = null, string? station = null, CancellationToken ct = default)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync(ct).ConfigureAwait(false);

        using var cmd = new SqlCommand("dbo.usp_LogAudit", conn)
        {
            CommandType = CommandType.StoredProcedure
        };
        cmd.Parameters.AddWithValue("@Username", (object?)username ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Action", action);
        cmd.Parameters.AddWithValue("@Details", (object?)details ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@OldValue", (object?)oldValue ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@NewValue", (object?)newValue ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Reason", (object?)reason ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Result", (object?)result ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Screen", (object?)screen ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Station", (object?)station ?? DBNull.Value);

        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);

        if (_auditTrailRepository != null)
        {
            try
            {
                await _auditTrailRepository.WriteAuditTrailEntryAsync(
                    username ?? string.Empty,
                    action,
                    details,
                    oldValue,
                    newValue,
                    reason,
                    result,
                    screen,
                    station,
                    ct).ConfigureAwait(false);
            }
            catch
            {
                // Secondary audit trail write failure must never fail the primary authentication workflow
            }
        }
    }

    public async Task<IReadOnlyList<AuditLogEntry>> GetAuditLogsAsync(DateTime? fromDate = null, DateTime? toDate = null, string? username = null, string? action = null, CancellationToken ct = default)
    {
        var list = new List<AuditLogEntry>();

        using var conn = CreateConnection();
        await conn.OpenAsync(ct).ConfigureAwait(false);

        using var cmd = new SqlCommand("dbo.usp_GetAuditLogs", conn)
        {
            CommandType = CommandType.StoredProcedure
        };
        cmd.Parameters.AddWithValue("@FromDate", (object?)fromDate ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@ToDate", (object?)toDate ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Username", (object?)username ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@Action", (object?)action ?? DBNull.Value);

        using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            list.Add(new AuditLogEntry
            {
                Id = reader.GetInt32(reader.GetOrdinal("Id")),
                Username = reader.IsDBNull(reader.GetOrdinal("Username")) ? null : reader.GetString(reader.GetOrdinal("Username")),
                Action = reader.GetString(reader.GetOrdinal("Action")),
                Details = reader.IsDBNull(reader.GetOrdinal("Details")) ? null : reader.GetString(reader.GetOrdinal("Details")),
                OldValue = reader.IsDBNull(reader.GetOrdinal("OldValue")) ? null : reader.GetString(reader.GetOrdinal("OldValue")),
                NewValue = reader.IsDBNull(reader.GetOrdinal("NewValue")) ? null : reader.GetString(reader.GetOrdinal("NewValue")),
                Reason = reader.IsDBNull(reader.GetOrdinal("Reason")) ? null : reader.GetString(reader.GetOrdinal("Reason")),
                Result = reader.IsDBNull(reader.GetOrdinal("Result")) ? null : reader.GetString(reader.GetOrdinal("Result")),
                Screen = reader.IsDBNull(reader.GetOrdinal("Screen")) ? null : reader.GetString(reader.GetOrdinal("Screen")),
                Station = reader.IsDBNull(reader.GetOrdinal("Station")) ? null : reader.GetString(reader.GetOrdinal("Station")),
                Timestamp = reader.GetDateTime(reader.GetOrdinal("Timestamp"))
            });
        }

        return list;
    }

    public async Task DeleteUserAsync(int userId, string? deletedBy, CancellationToken ct = default)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync(ct).ConfigureAwait(false);

        using var cmd = new SqlCommand("dbo.usp_DeleteUser", conn)
        {
            CommandType = CommandType.StoredProcedure
        };
        cmd.Parameters.AddWithValue("@UserId", userId);
        cmd.Parameters.AddWithValue("@DeletedBy", (object?)deletedBy ?? DBNull.Value);

        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<GroupPermission>> GetGroupPermissionsAsync(CancellationToken ct = default)
    {
        var list = new List<GroupPermission>();
        using var conn = CreateConnection();
        await conn.OpenAsync(ct).ConfigureAwait(false);

        using var cmd = new SqlCommand("dbo.usp_GetGroupPermissions", conn)
        {
            CommandType = CommandType.StoredProcedure
        };

        using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            list.Add(new GroupPermission
            {
                GroupId = GetSafeInt(reader, "GroupId", 0),
                GroupName = GetSafeString(reader, "GroupName", "Group"),
                Purpose = GetSafeStringOrNull(reader, "Purpose"),
                LoginTimeout = GetSafeInt(reader, "LoginTimeout", 15),
                LoginType = GetSafeInt(reader, "LoginType", 1),
                Permission1 = GetSafeBool(reader, "Permission1", false),
                Permission2 = GetSafeBool(reader, "Permission2", false),
                Permission3 = GetSafeBool(reader, "Permission3", false),
                Permission4 = GetSafeBool(reader, "Permission4", false),
                Permission5 = GetSafeBool(reader, "Permission5", false),
                Permission6 = GetSafeBool(reader, "Permission6", false),
                Is_Active = GetSafeInt(reader, "Is_Active", 0),
                CreatedAt = GetSafeDateTime(reader, "CreatedAt") ?? DateTime.Now,
                UpdatedAt = GetSafeDateTime(reader, "UpdatedAt") ?? DateTime.Now
            });
        }
        return list;
    }

    public async Task CreateGroupPermissionAsync(GroupPermission group, string? createdBy, CancellationToken ct = default)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync(ct).ConfigureAwait(false);

        using var cmd = new SqlCommand("dbo.usp_CreateGroup", conn)
        {
            CommandType = CommandType.StoredProcedure
        };
        cmd.Parameters.AddWithValue("@GroupName", group.GroupName.Trim());
        cmd.Parameters.AddWithValue("@Purpose", (object?)group.Purpose ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@LoginTimeout", group.LoginTimeout);
        cmd.Parameters.AddWithValue("@LoginType", group.LoginType);
        cmd.Parameters.AddWithValue("@Permission1", group.Permission1);
        cmd.Parameters.AddWithValue("@Permission2", group.Permission2);
        cmd.Parameters.AddWithValue("@Permission3", group.Permission3);
        cmd.Parameters.AddWithValue("@Permission4", group.Permission4);
        cmd.Parameters.AddWithValue("@Permission5", group.Permission5);
        cmd.Parameters.AddWithValue("@Permission6", group.Permission6);
        cmd.Parameters.AddWithValue("@CreatedBy", (object?)createdBy ?? DBNull.Value);

        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task UpdateGroupPermissionAsync(GroupPermission group, string? modifiedBy, CancellationToken ct = default)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync(ct).ConfigureAwait(false);

        using var cmd = new SqlCommand("dbo.usp_UpdateGroup", conn)
        {
            CommandType = CommandType.StoredProcedure
        };
        cmd.Parameters.AddWithValue("@GroupId", group.GroupId);
        cmd.Parameters.AddWithValue("@GroupName", group.GroupName.Trim());
        cmd.Parameters.AddWithValue("@Purpose", (object?)group.Purpose ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@LoginTimeout", group.LoginTimeout);
        cmd.Parameters.AddWithValue("@LoginType", group.LoginType);
        cmd.Parameters.AddWithValue("@Permission1", group.Permission1);
        cmd.Parameters.AddWithValue("@Permission2", group.Permission2);
        cmd.Parameters.AddWithValue("@Permission3", group.Permission3);
        cmd.Parameters.AddWithValue("@Permission4", group.Permission4);
        cmd.Parameters.AddWithValue("@Permission5", group.Permission5);
        cmd.Parameters.AddWithValue("@Permission6", group.Permission6);
        cmd.Parameters.AddWithValue("@Is_Active", group.Is_Active);
        cmd.Parameters.AddWithValue("@ModifiedBy", (object?)modifiedBy ?? DBNull.Value);

        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task DeleteGroupPermissionAsync(int groupId, string? deletedBy, CancellationToken ct = default)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync(ct).ConfigureAwait(false);

        using var cmd = new SqlCommand("dbo.usp_DeleteGroup", conn)
        {
            CommandType = CommandType.StoredProcedure
        };
        cmd.Parameters.AddWithValue("@GroupId", groupId);
        cmd.Parameters.AddWithValue("@DeletedBy", (object?)deletedBy ?? DBNull.Value);

        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task<SpLoginResult> ExecuteLoginCheckSpAsync(string username, string password, string? ipAddress = null, CancellationToken ct = default)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync(ct).ConfigureAwait(false);

        using var cmd = new SqlCommand("dbo.LOGIN_CHECK", conn)
        {
            CommandType = CommandType.StoredProcedure
        };
        cmd.Parameters.AddWithValue("@USERNAME", username ?? string.Empty);
        cmd.Parameters.AddWithValue("@PASSWORD", password ?? string.Empty);
        cmd.Parameters.AddWithValue("@IP_ADDRESS", (object?)ipAddress ?? DBNull.Value);

        using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        var result = new SpLoginResult();
        if (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            result.Status = reader.GetInt32(reader.GetOrdinal("Status"));
            result.Message = reader.IsDBNull(reader.GetOrdinal("Message")) ? string.Empty : reader.GetString(reader.GetOrdinal("Message"));
            result.GroupId = reader.GetInt32(reader.GetOrdinal("GroupId"));
            result.Username = reader.IsDBNull(reader.GetOrdinal("Username")) ? string.Empty : reader.GetString(reader.GetOrdinal("Username"));

            try
            {
                var dispIdx = reader.GetOrdinal("DisplayName");
                if (!reader.IsDBNull(dispIdx)) result.DisplayName = reader.GetString(dispIdx);
            }
            catch { }

            try
            {
                var uidIdx = reader.GetOrdinal("UserId");
                if (!reader.IsDBNull(uidIdx)) result.UserId = reader.GetInt32(uidIdx);
            }
            catch { }
        }

        return result;
    }

    public async Task<SpLoginResult> ExecuteLoginUserSpAsync(string username, string passwordHash, string? ipAddress = null, string updatedBy = "SYSTEM", CancellationToken ct = default)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync(ct).ConfigureAwait(false);

        using var cmd = new SqlCommand("dbo.usp_LoginUser", conn)
        {
            CommandType = CommandType.StoredProcedure
        };
        cmd.Parameters.AddWithValue("@Username", username ?? string.Empty);
        cmd.Parameters.AddWithValue("@PasswordHash", passwordHash ?? string.Empty);
        cmd.Parameters.AddWithValue("@IpAddress", (object?)ipAddress ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@UpdatedBy", updatedBy ?? "SYSTEM");

        var pGroupId = new SqlParameter("@GroupId", SqlDbType.Int) { Direction = ParameterDirection.Output };
        var pLoginStatus = new SqlParameter("@LoginStatus", SqlDbType.Int) { Direction = ParameterDirection.Output };
        var pDaysToExpire = new SqlParameter("@DaysToExpire", SqlDbType.Int) { Direction = ParameterDirection.Output };
        var pShowExpiry = new SqlParameter("@ShowExpiryWarning", SqlDbType.Bit) { Direction = ParameterDirection.Output };

        cmd.Parameters.Add(pGroupId);
        cmd.Parameters.Add(pLoginStatus);
        cmd.Parameters.Add(pDaysToExpire);
        cmd.Parameters.Add(pShowExpiry);

        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);

        return new SpLoginResult
        {
            Status = pLoginStatus.Value is int s ? s : 4,
            GroupId = pGroupId.Value is int g ? g : 0,
            DaysToExpire = pDaysToExpire.Value is int d ? d : 0,
            ShowExpiryWarning = pShowExpiry.Value is bool w && w,
            Username = username ?? string.Empty,
            Message = (pLoginStatus.Value is int st && st == 1) ? "Success" : "Login result " + pLoginStatus.Value
        };
    }

    public async Task BlockUserAsync(int userId, string updatedBy, CancellationToken ct = default)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync(ct).ConfigureAwait(false);

        using var cmd = new SqlCommand("dbo.usp_BlockUser", conn)
        {
            CommandType = CommandType.StoredProcedure
        };
        cmd.Parameters.AddWithValue("@UserId", userId);
        cmd.Parameters.AddWithValue("@UpdatedBy", updatedBy ?? "SYSTEM");

        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task UnblockUserAsync(int userId, string updatedBy, CancellationToken ct = default)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync(ct).ConfigureAwait(false);

        using var cmd = new SqlCommand("dbo.usp_UnblockUser", conn)
        {
            CommandType = CommandType.StoredProcedure
        };
        cmd.Parameters.AddWithValue("@UserId", userId);
        cmd.Parameters.AddWithValue("@UpdatedBy", updatedBy ?? "SYSTEM");

        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task ReenableUserAsync(int userId, string updatedBy = "SYSTEM", CancellationToken ct = default)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync(ct).ConfigureAwait(false);

        using var cmd = new SqlCommand("dbo.usp_ReenableUser", conn)
        {
            CommandType = CommandType.StoredProcedure
        };
        cmd.Parameters.AddWithValue("@UserId", userId);
        cmd.Parameters.AddWithValue("@UpdatedBy", updatedBy ?? "SYSTEM");

        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task ResetPasswordByAdminAsync(string username, string tempPasswordHash, string updatedBy = "SYSTEM", string? reason = null, CancellationToken ct = default)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync(ct).ConfigureAwait(false);

        using var cmd = new SqlCommand("dbo.usp_ResetPasswordByAdmin", conn)
        {
            CommandType = CommandType.StoredProcedure
        };
        cmd.Parameters.AddWithValue("@Username", username);
        cmd.Parameters.AddWithValue("@TempPasswordHash", tempPasswordHash);
        cmd.Parameters.AddWithValue("@UpdatedBy", updatedBy ?? "SYSTEM");
        cmd.Parameters.AddWithValue("@Reason", (object?)reason ?? "Admin reset password");

        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task SetPasswordNewLoginAsync(string username, string newPasswordHash, int? passwordExpiryDays, string updatedBy = "SYSTEM", string? reason = null, CancellationToken ct = default)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync(ct).ConfigureAwait(false);

        using var cmd = new SqlCommand("dbo.usp_SetPasswordNewLogin", conn)
        {
            CommandType = CommandType.StoredProcedure
        };
        cmd.Parameters.AddWithValue("@Username", username);
        cmd.Parameters.AddWithValue("@NewPasswordHash", newPasswordHash);
        cmd.Parameters.AddWithValue("@PasswordExpiryDays", (object?)passwordExpiryDays ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@UpdatedBy", updatedBy ?? "SYSTEM");
        cmd.Parameters.AddWithValue("@Reason", (object?)reason ?? "User set password on first login");

        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task EditGroupAsync(int groupId, string groupName, string? groupDesc, int loginTimeout, int loginType, int l1, int l2, int l3, int l4, int l5, int l6, string updatedBy, CancellationToken ct = default)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync(ct).ConfigureAwait(false);

        using var cmd = new SqlCommand("dbo.usp_EditGroup", conn)
        {
            CommandType = CommandType.StoredProcedure
        };
        cmd.Parameters.AddWithValue("@GroupId", groupId);
        cmd.Parameters.AddWithValue("@GroupName", groupName);
        cmd.Parameters.AddWithValue("@GroupDesc", (object?)groupDesc ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@LoginTimeout", loginTimeout);
        cmd.Parameters.AddWithValue("@LoginType", loginType);
        cmd.Parameters.AddWithValue("@L1", l1);
        cmd.Parameters.AddWithValue("@L2", l2);
        cmd.Parameters.AddWithValue("@L3", l3);
        cmd.Parameters.AddWithValue("@L4", l4);
        cmd.Parameters.AddWithValue("@L5", l5);
        cmd.Parameters.AddWithValue("@L6", l6);
        cmd.Parameters.AddWithValue("@UpdatedBy", updatedBy ?? "SYSTEM");

        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task UpdateUserGroupAsync(int userId, int groupId, string updatedBy, CancellationToken ct = default)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync(ct).ConfigureAwait(false);

        using var cmd = new SqlCommand("dbo.usp_UpdateUserGroup", conn)
        {
            CommandType = CommandType.StoredProcedure
        };
        cmd.Parameters.AddWithValue("@UserId", userId);
        cmd.Parameters.AddWithValue("@GroupId", groupId);
        cmd.Parameters.AddWithValue("@UpdatedBy", updatedBy ?? "SYSTEM");

        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task<GroupPermission?> GetUserPermissionsAsync(string username, string? updatedBy = null, CancellationToken ct = default)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync(ct).ConfigureAwait(false);

        using var cmd = new SqlCommand("dbo.usp_GetUserPermissions", conn)
        {
            CommandType = CommandType.StoredProcedure
        };
        cmd.Parameters.AddWithValue("@Username", username);
        cmd.Parameters.AddWithValue("@UpdatedBy", (object?)updatedBy ?? DBNull.Value);

        using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        if (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            return new GroupPermission
            {
                GroupName = reader.GetString(reader.GetOrdinal("GroupName")),
                LoginTimeout = reader.GetInt32(reader.GetOrdinal("LoginTimeout")),
                LoginType = reader.GetInt32(reader.GetOrdinal("LoginType")),
                Permission1 = reader.GetBoolean(reader.GetOrdinal("Permission1")),
                Permission2 = reader.GetBoolean(reader.GetOrdinal("Permission2")),
                Permission3 = reader.GetBoolean(reader.GetOrdinal("Permission3")),
                Permission4 = reader.GetBoolean(reader.GetOrdinal("Permission4")),
                Permission5 = reader.GetBoolean(reader.GetOrdinal("Permission5")),
                Permission6 = reader.GetBoolean(reader.GetOrdinal("Permission6"))
            };
        }

        return null;
    }

    public async Task<IReadOnlyList<ActiveSessionEntry>> GetActiveSessionsAsync(CancellationToken ct = default)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync(ct).ConfigureAwait(false);

        using var cmd = new SqlCommand("dbo.usp_GetActiveSessions", conn)
        {
            CommandType = CommandType.StoredProcedure
        };

        var list = new List<ActiveSessionEntry>();
        using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            list.Add(new ActiveSessionEntry
            {
                LogId = reader.GetInt32(reader.GetOrdinal("LogId")),
                Username = reader.GetString(reader.GetOrdinal("Username")),
                GroupName = reader.IsDBNull(reader.GetOrdinal("GroupName")) ? string.Empty : reader.GetString(reader.GetOrdinal("GroupName")),
                LoginTime = reader.IsDBNull(reader.GetOrdinal("LoginTime")) ? null : reader.GetDateTime(reader.GetOrdinal("LoginTime")),
                IpAddress = reader.IsDBNull(reader.GetOrdinal("IpAddress")) ? null : reader.GetString(reader.GetOrdinal("IpAddress"))
            });
        }

        return list;
    }

    public async Task ForceLogoutUserAsync(string username, string updatedBy, CancellationToken ct = default)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync(ct).ConfigureAwait(false);

        using var cmd = new SqlCommand("dbo.usp_ForceLogoutUser", conn)
        {
            CommandType = CommandType.StoredProcedure
        };
        cmd.Parameters.AddWithValue("@Username", username);
        cmd.Parameters.AddWithValue("@UpdatedBy", updatedBy ?? "SYSTEM");

        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    public async Task LogUnauthorizedAccessAsync(string username, string screen, string permission, string? station = null, CancellationToken ct = default)
    {
        using var conn = CreateConnection();
        await conn.OpenAsync(ct).ConfigureAwait(false);

        using var cmd = new SqlCommand("dbo.usp_LogUnauthorizedAccess", conn)
        {
            CommandType = CommandType.StoredProcedure
        };
        cmd.Parameters.AddWithValue("@Username", username);
        cmd.Parameters.AddWithValue("@Screen", screen);
        cmd.Parameters.AddWithValue("@Permission", permission);
        cmd.Parameters.AddWithValue("@Station", (object?)station ?? DBNull.Value);

        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    private static UserAccount MapUserAccount(SqlDataReader reader)
    {
        return new UserAccount
        {
            UserId = GetSafeInt(reader, "UserId", 0),
            Username = GetSafeString(reader, "Username", string.Empty),
            PasswordHash = GetSafeString(reader, "PasswordHash", string.Empty),
            PasswordSalt = GetSafeStringOrNull(reader, "PasswordSalt"),
            DisplayName = GetSafeStringOrNull(reader, "DisplayName"),
            GroupId = GetSafeInt(reader, "GroupId", 1),
            Is_Active = GetSafeInt(reader, "Is_Active", 0),
            IsDeleted = GetSafeBool(reader, "IsDeleted", false),
            IsBlocked = GetSafeInt(reader, "IsBlocked", 0),
            IsNew = GetSafeInt(reader, "IsNew", 0),
            FailedAttempts = GetSafeInt(reader, "FailedAttempts", 0),
            FailedLoginCount = GetSafeInt(reader, "FailedLoginCount", 0),
            LockoutUntil = GetSafeDateTime(reader, "LockoutUntil"),
            LastLoginDate = GetSafeDateTime(reader, "LastLoginDate"),
            PasswordChangedDate = GetSafeDateTime(reader, "PasswordChangedDate"),
            PasswordExpiryDate = GetSafeDateTime(reader, "PasswordExpiryDate"),
            PasswordExpiry = GetSafeDateTime(reader, "PasswordExpiry")
        };
    }

    private static UserAccount MapUserAccountSummary(SqlDataReader reader)
    {
        var account = new UserAccount
        {
            UserId = GetSafeInt(reader, "UserId", 0),
            Username = GetSafeString(reader, "Username", string.Empty),
            DisplayName = GetSafeStringOrNull(reader, "DisplayName"),
            GroupId = GetSafeInt(reader, "GroupId", 1),
            Is_Active = GetSafeInt(reader, "Is_Active", 0),
            IsBlocked = GetSafeInt(reader, "IsBlocked", 0),
            IsNew = GetSafeInt(reader, "IsNew", 0),
            FailedAttempts = GetSafeInt(reader, "FailedAttempts", 0),
            FailedLoginCount = GetSafeInt(reader, "FailedLoginCount", 0),
            LockoutUntil = GetSafeDateTime(reader, "LockoutUntil"),
            LastLoginDate = GetSafeDateTime(reader, "LastLoginDate"),
            PasswordChangedDate = GetSafeDateTime(reader, "PasswordChangedDate"),
            PasswordExpiryDate = GetSafeDateTime(reader, "PasswordExpiryDate"),
            DaysToExpire = GetSafeNullableInt(reader, "DaysToExpire"),
            CreatedDate = GetSafeDateTime(reader, "CreatedDate") ?? DateTime.Now,
            CreatedBy = GetSafeStringOrNull(reader, "CreatedBy")
        };

        try
        {
            var grpIdx = reader.GetOrdinal("GroupName");
            if (!reader.IsDBNull(grpIdx))
                account.GroupName = reader.GetString(grpIdx);
        }
        catch
        {
            account.GroupName = $"Group {account.GroupId}";
        }

        return account;
    }

    private static string GetSafeString(SqlDataReader reader, string columnName, string defaultValue = "")
    {
        try
        {
            int idx = reader.GetOrdinal(columnName);
            return idx >= 0 && !reader.IsDBNull(idx) ? reader.GetString(idx) : defaultValue;
        }
        catch { return defaultValue; }
    }

    private static string? GetSafeStringOrNull(SqlDataReader reader, string columnName)
    {
        try
        {
            int idx = reader.GetOrdinal(columnName);
            return idx >= 0 && !reader.IsDBNull(idx) ? reader.GetString(idx) : null;
        }
        catch { return null; }
    }

    private static int GetSafeInt(SqlDataReader reader, string columnName, int defaultValue = 0)
    {
        try
        {
            int idx = reader.GetOrdinal(columnName);
            return idx >= 0 && !reader.IsDBNull(idx) ? Convert.ToInt32(reader.GetValue(idx)) : defaultValue;
        }
        catch { return defaultValue; }
    }

    private static int? GetSafeNullableInt(SqlDataReader reader, string columnName)
    {
        try
        {
            int idx = reader.GetOrdinal(columnName);
            return idx >= 0 && !reader.IsDBNull(idx) ? Convert.ToInt32(reader.GetValue(idx)) : (int?)null;
        }
        catch { return null; }
    }

    private static bool GetSafeBool(SqlDataReader reader, string columnName, bool defaultValue = false)
    {
        try
        {
            int idx = reader.GetOrdinal(columnName);
            return idx >= 0 && !reader.IsDBNull(idx) ? Convert.ToBoolean(reader.GetValue(idx)) : defaultValue;
        }
        catch { return defaultValue; }
    }

    private static DateTime? GetSafeDateTime(SqlDataReader reader, string columnName)
    {
        try
        {
            int idx = reader.GetOrdinal(columnName);
            return idx >= 0 && !reader.IsDBNull(idx) ? reader.GetDateTime(idx) : (DateTime?)null;
        }
        catch { return null; }
    }

    private static int GetOptionalInt(SqlDataReader reader, string columnName, int defaultValue = 0)
    {
        return GetSafeInt(reader, columnName, defaultValue);
    }
}
