using System;
using Maximus.Auth.Core.Models;

namespace Maximus.Auth.Core.Services;

public interface IPasswordExpiryService
{
    DateTime? CalculateExpiryDate(int? passwordExpiryDays, DateTime fromDate);
    PasswordExpiryStatus EvaluateExpiry(DateTime? passwordExpiryDate, int notificationThresholdDays, DateTime currentDate);
}

public sealed class PasswordExpiryService : IPasswordExpiryService
{
    public DateTime? CalculateExpiryDate(int? passwordExpiryDays, DateTime fromDate)
    {
        if (!passwordExpiryDays.HasValue || passwordExpiryDays.Value == 0)
        {
            // 0 or NULL means password never expires
            return null;
        }

        if (passwordExpiryDays.Value < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(passwordExpiryDays), "PasswordExpiryDays cannot be negative.");
        }

        return fromDate.AddDays(passwordExpiryDays.Value);
    }

    public PasswordExpiryStatus EvaluateExpiry(DateTime? passwordExpiryDate, int notificationThresholdDays, DateTime currentDate)
    {
        var status = new PasswordExpiryStatus();

        if (!passwordExpiryDate.HasValue)
        {
            status.IsNeverExpires = true;
            status.RemainingDays = null;
            status.IsExpired = false;
            status.ShouldWarn = false;
            return status;
        }

        // Date-only comparison: a password remains valid throughout its expiry date
        var expiryDateOnly = passwordExpiryDate.Value.Date;
        var todayOnly = currentDate.Date;
        int remainingDays = (expiryDateOnly - todayOnly).Days;

        status.RemainingDays = remainingDays;

        if (remainingDays < 0)
        {
            status.IsExpired = true;
            status.ShouldWarn = true;
            status.NotificationMessage = "Your password has expired. You must change your password to continue.";
        }
        else if (remainingDays == 0)
        {
            status.IsExpired = false;
            status.ShouldWarn = true;
            status.NotificationMessage = "Your password expires today. Please change your password.";
        }
        else if (notificationThresholdDays > 0 && remainingDays <= notificationThresholdDays)
        {
            status.IsExpired = false;
            status.ShouldWarn = true;
            status.NotificationMessage = $"Your password will expire in {remainingDays} day{(remainingDays == 1 ? "" : "s")}. Please update it soon.";
        }
        else
        {
            status.IsExpired = false;
            status.ShouldWarn = false;
        }

        return status;
    }
}

