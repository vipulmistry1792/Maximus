using System;
using Maximus.Auth.Core.Models;

namespace Maximus.Auth.Core.Services;

public interface IAccountLockoutService
{
    bool IsLocked(UserAccount user, DateTime currentTime, out string reason);
    bool ShouldTriggerLockout(int currentFailedAttempts, int maxAttempts);
    DateTime CalculateLockoutUntil(int durationMinutes, DateTime currentTime);
}

public sealed class AccountLockoutService : IAccountLockoutService
{
    public bool IsLocked(UserAccount user, DateTime currentTime, out string reason)
    {
        if (user == null) throw new ArgumentNullException(nameof(user));

        // Administrator blocked
        if (user.IsBlocked == 1)
        {
            reason = "Account is administratively blocked. Please contact your system administrator.";
            return true;
        }

        // Automatic lockout
        if (user.LockoutUntil.HasValue && user.LockoutUntil.Value > currentTime)
        {
            var remaining = user.LockoutUntil.Value - currentTime;
            int minutes = Math.Max(1, (int)Math.Ceiling(remaining.TotalMinutes));
            reason = $"Account is temporarily locked due to failed login attempts. Try again in {minutes} minute{(minutes == 1 ? "" : "s")}.";
            return true;
        }

        reason = string.Empty;
        return false;
    }

    public bool ShouldTriggerLockout(int currentFailedAttempts, int maxAttempts)
    {
        if (maxAttempts <= 0) return false;
        return currentFailedAttempts >= maxAttempts;
    }

    public DateTime CalculateLockoutUntil(int durationMinutes, DateTime currentTime)
    {
        int mins = durationMinutes > 0 ? durationMinutes : 15;
        return currentTime.AddMinutes(mins);
    }
}

