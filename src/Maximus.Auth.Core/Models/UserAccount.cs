using System;

namespace Maximus.Auth.Core.Models;

/// <summary>
/// Domain model for user accounts representing dbo.UserAccounts in CCS_720.
/// Preserves existing schema and flags:
/// - Is_Active: 0 = Active, 1 = Inactive
/// - IsDeleted: 0 = Existing, 1 = Deleted
/// - IsBlocked: 0 = Normal, 1 = Blocked/Locked, 3 = Special System User
/// - IsNew: 0 = Normal, 1 or 3 = Must change password
/// </summary>
public sealed class UserAccount
{
    public int UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string? PasswordSalt { get; set; }
    public string? DisplayName { get; set; }
    public int GroupId { get; set; } = 1;
    public string GroupName { get; set; } = string.Empty;

    /// <summary>0 = Active, 1 = Inactive.</summary>
    public int Is_Active { get; set; }

    /// <summary>0 = Not deleted, 1 = Deleted.</summary>
    public bool IsDeleted { get; set; }

    /// <summary>0 = Normal, 1 = Blocked/Locked, 3 = Special System User.</summary>
    public int IsBlocked { get; set; }

    /// <summary>0 = Normal, 1 or 3 = Must change password.</summary>
    public int IsNew { get; set; }

    public int FailedAttempts { get; set; }
    public int FailedLoginCount { get; set; }
    public DateTime? LockoutUntil { get; set; }

    public DateTime? LastLogin { get; set; }
    public DateTime? LastLoginDate { get; set; }

    public DateTime? PasswordChangedDate { get; set; }

    /// <summary>Canonical datetime of password expiration.</summary>
    public DateTime? PasswordExpiryDate { get; set; }

    /// <summary>Synchronized date-only representation of PasswordExpiryDate.</summary>
    public DateTime? PasswordExpiry { get; set; }

    public int? DaysToExpire { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime CreatedDate { get; set; } = DateTime.Now;
    public string? CreatedBy { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ModifiedDate { get; set; } = DateTime.Now;
    public string? ModifiedBy { get; set; }

    // Helpers
    public bool IsActive => Is_Active == 0 && !IsDeleted;

    public bool IsLocked
    {
        get
        {
            if (IsBlocked == 1) return true;
            if (LockoutUntil.HasValue && LockoutUntil.Value > DateTime.Now) return true;
            return false;
        }
    }

    public bool IsPasswordExpired
    {
        get
        {
            if (!PasswordExpiryDate.HasValue) return false;
            return PasswordExpiryDate.Value.Date < DateTime.Today;
        }
    }

    public bool RequiresPasswordChange => IsNew == 1 || IsNew == 3 || IsPasswordExpired;
}

