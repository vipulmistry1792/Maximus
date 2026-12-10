using System;
using System.Collections.Generic;
using System.Linq;
using Maximus.Auth.Core.Models;

namespace Maximus.Auth.Core.Services;

public interface IPasswordPolicyValidator
{
    PasswordValidationResult Validate(
        string newPassword,
        string confirmPassword,
        string? currentPassword,
        SecuritySettings settings,
        IEnumerable<PasswordHistoryRecord>? history = null,
        IPasswordHasher? hasher = null);

    int CalculateStrengthScore(string password, out string label);
}

public sealed class PasswordPolicyValidator : IPasswordPolicyValidator
{
    public PasswordValidationResult Validate(
        string newPassword,
        string confirmPassword,
        string? currentPassword,
        SecuritySettings settings,
        IEnumerable<PasswordHistoryRecord>? history = null,
        IPasswordHasher? hasher = null)
    {
        var result = new PasswordValidationResult();

        if (settings == null) throw new ArgumentNullException(nameof(settings));

        if (string.IsNullOrEmpty(newPassword))
        {
            result.Errors.Add("New password cannot be empty.");
            result.StrengthScore = 0;
            result.StrengthLabel = "Empty";
            return result;
        }

        // Length validation
        if (newPassword.Length < settings.MinPasswordLength)
        {
            result.Errors.Add($"Password must be at least {settings.MinPasswordLength} characters long.");
        }

        if (settings.MaxPasswordLength > 0 && newPassword.Length > settings.MaxPasswordLength)
        {
            result.Errors.Add($"Password must not exceed {settings.MaxPasswordLength} characters.");
        }

        // Character counts
        int upperCount = newPassword.Count(char.IsUpper);
        int lowerCount = newPassword.Count(char.IsLower);
        int alphaCount = newPassword.Count(char.IsLetter);
        int numericCount = newPassword.Count(char.IsDigit);
        int symbolCount = newPassword.Count(c => !char.IsLetterOrDigit(c));

        int upperRequired = settings.MinUppercaseChars > 0 ? settings.MinUppercaseChars : (settings.RequireUppercase ? 1 : 0);
        if (upperRequired > 0 && upperCount < upperRequired)
        {
            result.Errors.Add(upperRequired == 1
                ? "Password must contain at least one uppercase letter (A-Z)."
                : $"Password must contain at least {upperRequired} uppercase letters (A-Z).");
        }

        int lowerRequired = settings.MinLowercaseChars > 0 ? settings.MinLowercaseChars : (settings.RequireLowercase ? 1 : 0);
        if (lowerRequired > 0 && lowerCount < lowerRequired)
        {
            result.Errors.Add(lowerRequired == 1
                ? "Password must contain at least one lowercase letter (a-z)."
                : $"Password must contain at least {lowerRequired} lowercase letters (a-z).");
        }

        if (settings.MinAlphaChars > 0 && alphaCount < settings.MinAlphaChars)
        {
            result.Errors.Add($"Password must contain at least {settings.MinAlphaChars} alphabetic character(s).");
        }

        if (settings.MinNumericChars > 0 && numericCount < settings.MinNumericChars)
        {
            result.Errors.Add($"Password must contain at least {settings.MinNumericChars} numeric digit(s) (0-9).");
        }

        if (settings.MinSymbolChars > 0 && symbolCount < settings.MinSymbolChars)
        {
            result.Errors.Add($"Password must contain at least {settings.MinSymbolChars} special character(s) (e.g. !@#$%^&*).");
        }

        // Match confirmation
        if (!string.Equals(newPassword, confirmPassword, StringComparison.Ordinal))
        {
            result.Errors.Add("The new password and confirmation password do not match.");
        }

        // Different from current password
        if (!string.IsNullOrEmpty(currentPassword) && string.Equals(newPassword, currentPassword, StringComparison.Ordinal))
        {
            result.Errors.Add("New password must be different from the current password.");
        }

        // History check
        if (history != null && hasher != null && settings.PasswordHistoryCount > 0)
        {
            var recentHistory = history.Take(settings.PasswordHistoryCount);
            foreach (var h in recentHistory)
            {
                if (hasher.VerifyPassword(newPassword, h.PasswordHash, h.PasswordSalt))
                {
                    result.Errors.Add($"Password has been used recently. You cannot reuse your last {settings.PasswordHistoryCount} password(s).");
                    break;
                }
            }
        }

        result.StrengthScore = CalculateStrengthScore(newPassword, out string label);
        result.StrengthLabel = label;

        return result;
    }

    public int CalculateStrengthScore(string password, out string label)
    {
        if (string.IsNullOrEmpty(password))
        {
            label = "Empty";
            return 0;
        }

        int score = 0;

        // Length contribution
        if (password.Length >= 8) score += 25;
        if (password.Length >= 12) score += 15;
        if (password.Length >= 16) score += 10;

        // Variety
        if (password.Any(char.IsUpper)) score += 15;
        if (password.Any(char.IsLower)) score += 10;
        if (password.Any(char.IsDigit)) score += 15;
        if (password.Any(c => !char.IsLetterOrDigit(c))) score += 10;

        score = Math.Min(100, score);

        if (score < 40) label = "Weak";
        else if (score < 65) label = "Fair";
        else if (score < 85) label = "Good";
        else label = "Strong";

        return score;
    }
}

