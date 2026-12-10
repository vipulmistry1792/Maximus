using System;

namespace Maximus.Auth.Core.Models;

/// <summary>
/// Domain model for dynamic password and lockout policies from dbo.SecuritySettings.
/// Loaded dynamically from the database.
/// </summary>
public sealed class SecuritySettings
{
    public int Id { get; set; }
    public int MinPasswordLength { get; set; } = 8;
    public int MaxPasswordLength { get; set; } = 32;
    public int MinAlphaChars { get; set; } = 1;
    public int MinNumericChars { get; set; } = 1;
    public int MinSymbolChars { get; set; } = 1;
    public bool RequireUppercase { get; set; } = true;
    public bool RequireLowercase { get; set; } = true;
    public int MinUppercaseChars { get; set; } = 1;
    public int MinLowercaseChars { get; set; } = 1;

    /// <summary>
    /// Expiry policy:
    /// 0 = Password never expires
    /// > 0 = Password expires after this number of days
    /// </summary>
    public int PasswordExpiryDays { get; set; } = 90;

    /// <summary>Days before expiration to begin displaying warning.</summary>
    public int ExpiryNotificationDays { get; set; } = 10;

    /// <summary>Failed login attempts before account lockout.</summary>
    public int FailedLoginAttempts { get; set; } = 3;

    /// <summary>Duration of automatic lockout in minutes.</summary>
    public int LockoutDurationMinutes { get; set; } = 15;

    /// <summary>Number of previous passwords that cannot be reused.</summary>
    public int PasswordHistoryCount { get; set; } = 5;

    /// <summary>Inactivity timeout in minutes for automatic logout.</summary>
    public int AutoLogoutMinutes { get; set; } = 15;

    public DateTime LastUpdated { get; set; } = DateTime.Now;

    public static SecuritySettings Default() => new();
}
