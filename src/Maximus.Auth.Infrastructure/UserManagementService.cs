using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Maximus.Auth.Core.Models;
using Maximus.Auth.Core.Services;

namespace Maximus.Auth.Infrastructure;

public interface IUserManagementService
{
    Task<IReadOnlyList<UserAccount>> GetUsersAsync(string? search = null, CancellationToken ct = default);
    Task<OperationResult> CreateUserAsync(string username, string displayName, string initialPassword, int groupId, bool forceChangeOnFirstLogin, string createdBy, string? station = null, CancellationToken ct = default);
    Task<OperationResult> UpdateUserAsync(int userId, string displayName, int groupId, bool isActive, bool isBlocked, bool forceChange, string modifiedBy, string? station = null, CancellationToken ct = default);
    Task<OperationResult> DeleteUserAsync(int userId, string username, string deletedBy, string? station = null, CancellationToken ct = default);
    Task<OperationResult> ResetPasswordAsync(int userId, string username, string newPassword, string confirmPassword, string resetBy, string? station = null, CancellationToken ct = default);
    Task<OperationResult> ToggleBlockUserAsync(int userId, string username, bool isBlocked, string modifiedBy, string? station = null, CancellationToken ct = default);
    Task<OperationResult> ToggleActiveUserAsync(int userId, string username, bool isActive, string modifiedBy, string? station = null, CancellationToken ct = default);

    Task<IReadOnlyList<GroupPermission>> GetGroupsAsync(CancellationToken ct = default);
    Task<OperationResult> CreateGroupAsync(GroupPermission group, string createdBy, string? station = null, CancellationToken ct = default);
    Task<OperationResult> UpdateGroupAsync(GroupPermission group, string modifiedBy, string? station = null, CancellationToken ct = default);
    Task<OperationResult> DeleteGroupAsync(int groupId, string groupName, string deletedBy, string? station = null, CancellationToken ct = default);
}

public sealed class OperationResult
{
    public bool Success { get; }
    public string Message { get; }

    public OperationResult(bool success, string message)
    {
        Success = success;
        Message = message;
    }

    public static OperationResult Ok(string message = "Operation completed successfully.") => new(true, message);
    public static OperationResult Fail(string message) => new(false, message);
}

public sealed class UserManagementService : IUserManagementService
{
    private readonly IAuthRepository _repository;
    private readonly IPasswordHasher _hasher;
    private readonly IPasswordPolicyValidator _policyValidator;

    public UserManagementService(
        IAuthRepository repository,
        IPasswordHasher hasher,
        IPasswordPolicyValidator policyValidator)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));
        _policyValidator = policyValidator ?? throw new ArgumentNullException(nameof(policyValidator));
    }

    public async Task<IReadOnlyList<UserAccount>> GetUsersAsync(string? search = null, CancellationToken ct = default)
    {
        return await _repository.GetUsersAsync(search, ct).ConfigureAwait(false);
    }

    public async Task<OperationResult> CreateUserAsync(
        string username,
        string displayName,
        string initialPassword,
        int groupId,
        bool forceChangeOnFirstLogin,
        string createdBy,
        string? station = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(username))
            return OperationResult.Fail("Username is required.");
        if (string.IsNullOrWhiteSpace(initialPassword))
            return OperationResult.Fail("Initial password is required.");

        var settings = await _repository.GetSecuritySettingsAsync(ct).ConfigureAwait(false);
        var validation = _policyValidator.Validate(initialPassword, initialPassword, null, settings, null, _hasher);
        if (!validation.IsValid)
            return OperationResult.Fail(string.Join(Environment.NewLine, validation.Errors));

        var hash = _hasher.HashPassword(initialPassword, out var salt);

        await _repository.CreateUserAsync(
            username.Trim(),
            displayName?.Trim() ?? username.Trim(),
            hash,
            salt,
            groupId,
            forceChangeOnFirstLogin,
            createdBy,
            ct).ConfigureAwait(false);

        await _repository.LogAuditAsync(
            createdBy,
            "UserCreated",
            $"Created user '{username}' (Group={groupId}, ForceChange={forceChangeOnFirstLogin})",
            null,
            null,
            "User Administration",
            "SUCCESS",
            "UserManagement",
            station,
            ct).ConfigureAwait(false);

        return OperationResult.Ok($"User '{username}' created successfully.");
    }

    public async Task<OperationResult> UpdateUserAsync(
        int userId,
        string displayName,
        int groupId,
        bool isActive,
        bool isBlocked,
        bool forceChange,
        string modifiedBy,
        string? station = null,
        CancellationToken ct = default)
    {
        int activeVal = isActive ? 0 : 1; // 0 = active, 1 = inactive
        int blockedVal = isBlocked ? 1 : 0;

        await _repository.UpdateUserAsync(
            userId,
            displayName?.Trim(),
            groupId,
            activeVal,
            blockedVal,
            forceChange,
            modifiedBy,
            ct).ConfigureAwait(false);

        await _repository.LogAuditAsync(
            modifiedBy,
            "UserUpdated",
            $"Updated user Id={userId}: Group={groupId}, Active={isActive}, Blocked={isBlocked}, ForceChange={forceChange}",
            null,
            null,
            "User Administration",
            "SUCCESS",
            "UserManagement",
            station,
            ct).ConfigureAwait(false);

        return OperationResult.Ok("User updated successfully.");
    }

    public async Task<OperationResult> ResetPasswordAsync(
        int userId,
        string username,
        string newPassword,
        string confirmPassword,
        string resetBy,
        string? station = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(newPassword))
            return OperationResult.Fail("New password is required.");

        var settings = await _repository.GetSecuritySettingsAsync(ct).ConfigureAwait(false);
        var validation = _policyValidator.Validate(newPassword, confirmPassword, null, settings, null, _hasher);
        if (!validation.IsValid)
            return OperationResult.Fail(string.Join(Environment.NewLine, validation.Errors));

        var hash = _hasher.HashPassword(newPassword, out var salt);
        await _repository.ResetUserPasswordAsync(userId, hash, salt, resetBy, ct).ConfigureAwait(false);

        await _repository.LogAuditAsync(
            resetBy,
            "PasswordReset",
            $"Administrator reset password for user '{username}' (Id={userId})",
            null,
            null,
            "User Administration",
            "SUCCESS",
            "UserManagement",
            station,
            ct).ConfigureAwait(false);

        return OperationResult.Ok($"Password reset successfully for user '{username}'.");
    }

    public async Task<OperationResult> ToggleBlockUserAsync(
        int userId,
        string username,
        bool isBlocked,
        string modifiedBy,
        string? station = null,
        CancellationToken ct = default)
    {
        // Update user blocked state
        var users = await _repository.GetUsersAsync(username, ct).ConfigureAwait(false);
        var existing = users.FirstOrDefault(u => u.UserId == userId);
        if (existing == null)
            return OperationResult.Fail("User not found.");

        if (existing.IsBlocked == 3)
            return OperationResult.Fail("Special system accounts (IsBlocked=3) cannot be modified.");

        if (isBlocked && string.Equals(existing.Username, modifiedBy, StringComparison.OrdinalIgnoreCase))
            return OperationResult.Fail("Users cannot block their own account.");

        int blockedVal = isBlocked ? 1 : 0;
        await _repository.UpdateUserAsync(
            userId,
            existing.DisplayName,
            existing.GroupId,
            existing.Is_Active,
            blockedVal,
            existing.IsNew == 1 || existing.IsNew == 3,
            modifiedBy,
            ct).ConfigureAwait(false);

        await _repository.LogAuditAsync(
            modifiedBy,
            isBlocked ? "UserBlocked" : "UserUnblocked",
            $"User '{username}' was {(isBlocked ? "blocked" : "unlocked/unblocked")}",
            null,
            null,
            "User Administration",
            "SUCCESS",
            "UserManagement",
            station,
            ct).ConfigureAwait(false);

        return OperationResult.Ok($"User '{username}' was {(isBlocked ? "blocked" : "unlocked/unblocked")}.");
    }

    public async Task<OperationResult> ToggleActiveUserAsync(
        int userId,
        string username,
        bool isActive,
        string modifiedBy,
        string? station = null,
        CancellationToken ct = default)
    {
        var users = await _repository.GetUsersAsync(username, ct).ConfigureAwait(false);
        var existing = users.FirstOrDefault(u => u.UserId == userId);
        if (existing == null)
            return OperationResult.Fail("User not found.");

        if (existing.IsBlocked == 3)
            return OperationResult.Fail("Special system accounts cannot be deactivated.");

        if (!isActive && string.Equals(existing.Username, modifiedBy, StringComparison.OrdinalIgnoreCase))
            return OperationResult.Fail("Users cannot deactivate their own account.");

        int activeVal = isActive ? 0 : 1;
        await _repository.UpdateUserAsync(
            userId,
            existing.DisplayName,
            existing.GroupId,
            activeVal,
            existing.IsBlocked,
            existing.IsNew == 1 || existing.IsNew == 3,
            modifiedBy,
            ct).ConfigureAwait(false);

        await _repository.LogAuditAsync(
            modifiedBy,
            isActive ? "UserActivated" : "UserDeactivated",
            $"User '{username}' was {(isActive ? "activated" : "deactivated")}",
            null,
            null,
            "User Administration",
            "SUCCESS",
            "UserManagement",
            station,
            ct).ConfigureAwait(false);

        return OperationResult.Ok($"User '{username}' was {(isActive ? "activated" : "deactivated")}.");
    }

    public async Task<OperationResult> DeleteUserAsync(
        int userId,
        string username,
        string deletedBy,
        string? station = null,
        CancellationToken ct = default)
    {
        try
        {
            var users = await _repository.GetUsersAsync(username, ct).ConfigureAwait(false);
            var existing = users.FirstOrDefault(u => u.UserId == userId);
            if (existing != null && existing.IsBlocked == 3)
                return OperationResult.Fail("Special system accounts cannot be deleted.");

            if (string.Equals(existing?.Username ?? username, deletedBy, StringComparison.OrdinalIgnoreCase))
                return OperationResult.Fail("Users cannot delete their own account.");

            await _repository.DeleteUserAsync(userId, deletedBy, ct).ConfigureAwait(false);

            await _repository.LogAuditAsync(
                deletedBy,
                "USER_DELETED",
                $"User '{username}' (Id={userId}) soft-deleted by {deletedBy}",
                username,
                "Deleted",
                "User Administration",
                "SUCCESS",
                "UserManagement",
                station,
                ct).ConfigureAwait(false);

            return OperationResult.Ok($"User '{username}' was deleted successfully.");
        }
        catch (Exception ex)
        {
            return OperationResult.Fail(ex.Message);
        }
    }

    public async Task<IReadOnlyList<GroupPermission>> GetGroupsAsync(CancellationToken ct = default)
    {
        return await _repository.GetGroupPermissionsAsync(ct).ConfigureAwait(false);
    }

    public async Task<OperationResult> CreateGroupAsync(
        GroupPermission group,
        string createdBy,
        string? station = null,
        CancellationToken ct = default)
    {
        if (group == null || string.IsNullOrWhiteSpace(group.GroupName))
            return OperationResult.Fail("Group name is required.");

        try
        {
            await _repository.CreateGroupPermissionAsync(group, createdBy, ct).ConfigureAwait(false);

            await _repository.LogAuditAsync(
                createdBy,
                "ROLE_CREATED",
                $"Group '{group.GroupName}' created: L1={group.Permission1}, L2={group.Permission2}, L3={group.Permission3}, L4={group.Permission4}, L5={group.Permission5}, L6={group.Permission6}, Timeout={group.LoginTimeout}m",
                null,
                group.GroupName,
                "Group Administration",
                "SUCCESS",
                "GroupManagement",
                station,
                ct).ConfigureAwait(false);

            return OperationResult.Ok($"Group '{group.GroupName}' created successfully.");
        }
        catch (Exception ex)
        {
            return OperationResult.Fail(ex.Message);
        }
    }

    public async Task<OperationResult> UpdateGroupAsync(
        GroupPermission group,
        string modifiedBy,
        string? station = null,
        CancellationToken ct = default)
    {
        if (group == null || string.IsNullOrWhiteSpace(group.GroupName))
            return OperationResult.Fail("Group name is required.");

        try
        {
            await _repository.UpdateGroupPermissionAsync(group, modifiedBy, ct).ConfigureAwait(false);

            await _repository.LogAuditAsync(
                modifiedBy,
                "ROLE_UPDATED",
                $"Group '{group.GroupName}' (Id={group.GroupId}) updated: L1={group.Permission1}, L2={group.Permission2}, L3={group.Permission3}, L4={group.Permission4}, L5={group.Permission5}, L6={group.Permission6}, Timeout={group.LoginTimeout}m, Active={group.IsActive}",
                null,
                group.GroupName,
                "Group Administration",
                "SUCCESS",
                "GroupManagement",
                station,
                ct).ConfigureAwait(false);

            return OperationResult.Ok($"Group '{group.GroupName}' updated successfully.");
        }
        catch (Exception ex)
        {
            return OperationResult.Fail(ex.Message);
        }
    }

    public async Task<OperationResult> DeleteGroupAsync(
        int groupId,
        string groupName,
        string deletedBy,
        string? station = null,
        CancellationToken ct = default)
    {
        try
        {
            await _repository.DeleteGroupPermissionAsync(groupId, deletedBy, ct).ConfigureAwait(false);

            await _repository.LogAuditAsync(
                deletedBy,
                "ROLE_DELETED",
                $"Group '{groupName}' (Id={groupId}) deactivated/deleted by {deletedBy}",
                groupName,
                "Inactive",
                "Group Administration",
                "SUCCESS",
                "GroupManagement",
                station,
                ct).ConfigureAwait(false);

            return OperationResult.Ok($"Group '{groupName}' deleted successfully.");
        }
        catch (Exception ex)
        {
            return OperationResult.Fail(ex.Message);
        }
    }
}
