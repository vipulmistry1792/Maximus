using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Maximus.Auth.Core.Models;

namespace Maximus.Auth.Infrastructure;

public interface IAuthRepository
{
    Task<SecuritySettings> GetSecuritySettingsAsync(CancellationToken ct = default);
    Task UpdateSecuritySettingsAsync(SecuritySettings settings, string? modifiedBy, CancellationToken ct = default);

    Task<UserAccount?> GetUserForAuthAsync(string username, CancellationToken ct = default);
    Task RecordLoginSuccessAsync(int userId, string? station, string? username = null, CancellationToken ct = default);
    Task RecordLoginFailureAsync(string username, string? station, CancellationToken ct = default);
    Task UpgradePasswordHashAsync(int userId, string newHash, string newSalt, CancellationToken ct = default);

    Task ChangePasswordAsync(string username, string newHash, string newSalt, string? modifiedBy, string? station, CancellationToken ct = default);
    Task<IReadOnlyList<PasswordHistoryRecord>> GetPasswordHistoryAsync(int userId, int topCount, CancellationToken ct = default);

    Task<IReadOnlyList<UserAccount>> GetUsersAsync(string? search = null, CancellationToken ct = default);
    Task CreateUserAsync(string username, string? displayName, string passwordHash, string passwordSalt, int groupId, bool forceChange, string? createdBy, CancellationToken ct = default);
    Task UpdateUserAsync(int userId, string? displayName, int groupId, int isActive, int isBlocked, bool forceChange, string? modifiedBy, CancellationToken ct = default);
    Task DeleteUserAsync(int userId, string? deletedBy, CancellationToken ct = default);
    Task ResetUserPasswordAsync(int userId, string newHash, string newSalt, string? resetBy, CancellationToken ct = default);

    Task<IReadOnlyList<GroupPermission>> GetGroupPermissionsAsync(CancellationToken ct = default);
    Task CreateGroupPermissionAsync(GroupPermission group, string? createdBy, CancellationToken ct = default);
    Task UpdateGroupPermissionAsync(GroupPermission group, string? modifiedBy, CancellationToken ct = default);
    Task DeleteGroupPermissionAsync(int groupId, string? deletedBy, CancellationToken ct = default);

    Task LogAuditAsync(string? username, string action, string? details = null, string? oldValue = null, string? newValue = null, string? reason = null, string? result = null, string? screen = null, string? station = null, CancellationToken ct = default);
    Task<IReadOnlyList<AuditLogEntry>> GetAuditLogsAsync(DateTime? fromDate = null, DateTime? toDate = null, string? username = null, string? action = null, CancellationToken ct = default);

    // Additional Stored Procedures for Direct WinCC Compatibility
    Task<SpLoginResult> ExecuteLoginCheckSpAsync(string username, string password, string? ipAddress = null, CancellationToken ct = default);
    Task<SpLoginResult> ExecuteLoginUserSpAsync(string username, string passwordHash, string? ipAddress = null, string updatedBy = "SYSTEM", CancellationToken ct = default);
    Task BlockUserAsync(int userId, string updatedBy, CancellationToken ct = default);
    Task UnblockUserAsync(int userId, string updatedBy, CancellationToken ct = default);
    Task ReenableUserAsync(int userId, string updatedBy = "SYSTEM", CancellationToken ct = default);
    Task ResetPasswordByAdminAsync(string username, string tempPasswordHash, string updatedBy = "SYSTEM", string? reason = null, CancellationToken ct = default);
    Task SetPasswordNewLoginAsync(string username, string newPasswordHash, int? passwordExpiryDays, string updatedBy = "SYSTEM", string? reason = null, CancellationToken ct = default);
    Task EditGroupAsync(int groupId, string groupName, string? groupDesc, int loginTimeout, int loginType, int l1, int l2, int l3, int l4, int l5, int l6, string updatedBy, CancellationToken ct = default);
    Task UpdateUserGroupAsync(int userId, int groupId, string updatedBy, CancellationToken ct = default);
    Task<GroupPermission?> GetUserPermissionsAsync(string username, string? updatedBy = null, CancellationToken ct = default);
    Task<IReadOnlyList<ActiveSessionEntry>> GetActiveSessionsAsync(CancellationToken ct = default);
    Task ForceLogoutUserAsync(string username, string updatedBy, CancellationToken ct = default);
    Task LogUnauthorizedAccessAsync(string username, string screen, string permission, string? station = null, CancellationToken ct = default);
}

