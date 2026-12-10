using System;

namespace Maximus.Auth.Core.Models;

public sealed class PasswordHistoryRecord
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string PasswordHash { get; set; } = string.Empty;
    public string? PasswordSalt { get; set; }
    public DateTime ChangedDate { get; set; } = DateTime.Now;
}

public sealed class AuditLogEntry
{
    public int Id { get; set; }
    public string? Username { get; set; }
    public string Action { get; set; } = string.Empty;
    public string? Details { get; set; }
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public string? Reason { get; set; }
    public string? Result { get; set; }
    public string? Screen { get; set; }
    public string? Station { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.Now;
}

public sealed class AuthenticationResult
{
    /// <summary>
    /// Status codes:
    /// 1 = Successful login
    /// 2 = Password expired or password change required
    /// 3 = Account blocked or locked
    /// 4 = Invalid credentials or inactive account
    /// </summary>
    public int StatusCode { get; set; }

    public bool IsSuccess => StatusCode == 1;
    public bool RequiresPasswordChange => StatusCode == 2;
    public bool IsLocked => StatusCode == 3;
    public bool IsInvalid => StatusCode == 4;

    public string Message { get; set; } = string.Empty;
    public UserAccount? User { get; set; }
    public PasswordExpiryStatus? ExpiryStatus { get; set; }
    public string? Station { get; set; }

    public static AuthenticationResult Success(UserAccount user, PasswordExpiryStatus? expiry = null) =>
        new() { StatusCode = 1, User = user, Message = "Authentication successful", ExpiryStatus = expiry };

    public static AuthenticationResult PasswordChangeRequired(UserAccount user, string message = "Password change required") =>
        new() { StatusCode = 2, User = user, Message = message };

    public static AuthenticationResult AccountLocked(string message = "Account is locked or blocked. Contact your administrator.") =>
        new() { StatusCode = 3, Message = message };

    public static AuthenticationResult InvalidCredentials(string message = "Invalid username or password.") =>
        new() { StatusCode = 4, Message = message };
}

public sealed class PasswordValidationResult
{
    public bool IsValid => Errors.Count == 0;
    public System.Collections.Generic.List<string> Errors { get; set; } = new();
    public int StrengthScore { get; set; }
    public string StrengthLabel { get; set; } = "Weak";
}

public sealed class PasswordExpiryStatus
{
    public int? RemainingDays { get; set; }
    public bool IsNeverExpires { get; set; }
    public bool IsExpired { get; set; }
    public bool ShouldWarn { get; set; }
    public string NotificationMessage { get; set; } = string.Empty;
}

public sealed class WinCcAuditOptions
{
    public bool Enabled { get; set; } = true;
    public string ConnectionString { get; set; } = string.Empty;
    public string Provider { get; set; } = "SqlServer";
    public string TableName { get; set; } = "CL_TRAILDATA";
    public string ProjectId { get; set; } = "CF88CFB9-B13F-47E7-84AE-79BA0ACA02C1";
    public string ProjectName { get; set; } = "CCS720";
    public string StationName { get; set; } = "CCS720";
    public float TimeZoneOffset { get; set; } = 5.5f;
    public int TimeZoneOffsetMinutes { get; set; } = 330;
}

public sealed class ActiveSessionEntry
{
    public int LogId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string GroupName { get; set; } = string.Empty;
    public DateTime? LoginTime { get; set; }
    public string? IpAddress { get; set; }
}

public sealed class SpLoginResult
{
    public int Status { get; set; }
    public string Message { get; set; } = string.Empty;
    public int GroupId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string? DisplayName { get; set; }
    public int? UserId { get; set; }
    public int DaysToExpire { get; set; }
    public bool ShowExpiryWarning { get; set; }
}
