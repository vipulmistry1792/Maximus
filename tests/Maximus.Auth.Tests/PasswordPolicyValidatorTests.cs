using System;
using System.Collections.Generic;
using Maximus.Auth.Core.Models;
using Maximus.Auth.Core.Services;
using FluentAssertions;
using Xunit;

namespace Maximus.Auth.Tests;

public class PasswordPolicyValidatorTests
{
    private readonly PasswordPolicyValidator _validator = new();
    private readonly PasswordHasher _hasher = new();

    [Fact]
    public void Validate_ValidPasswordMeetingAllRules_ReturnsValid()
    {
        var settings = new SecuritySettings
        {
            MinPasswordLength = 8,
            MaxPasswordLength = 32,
            RequireUppercase = true,
            RequireLowercase = true,
            MinNumericChars = 1,
            MinSymbolChars = 1
        };

        var result = _validator.Validate("SecureP@ss1", "SecureP@ss1", null, settings);

        result.IsValid.Should().BeTrue();
        result.Errors.Should().BeEmpty();
    }

    [Fact]
    public void Validate_ShortPassword_ReturnsError()
    {
        var settings = new SecuritySettings { MinPasswordLength = 10 };

        var result = _validator.Validate("Short1!", "Short1!", null, settings);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.Contains("at least 10"));
    }

    [Fact]
    public void Validate_MissingUppercase_ReturnsError()
    {
        var settings = new SecuritySettings { RequireUppercase = true };

        var result = _validator.Validate("lowercase123!", "lowercase123!", null, settings);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.Contains("uppercase"));
    }

    [Fact]
    public void Validate_MissingSymbol_ReturnsError()
    {
        var settings = new SecuritySettings { MinSymbolChars = 1 };

        var result = _validator.Validate("Password123", "Password123", null, settings);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.Contains("special character") || e.Contains("symbol"));
    }

    [Fact]
    public void Validate_ConfirmMismatch_ReturnsError()
    {
        var settings = new SecuritySettings();

        var result = _validator.Validate("Password123!", "Password456!", null, settings);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.Contains("match"));
    }

    [Fact]
    public void Validate_SameAsCurrentPassword_ReturnsError()
    {
        var settings = new SecuritySettings();

        var result = _validator.Validate("SamePassword#1", "SamePassword#1", "SamePassword#1", settings);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.Contains("different from the current password"));
    }

    [Fact]
    public void Validate_PasswordReusedFromHistory_ReturnsError()
    {
        var settings = new SecuritySettings { PasswordHistoryCount = 5 };

        var reusedPlain = "PreviousPass#123";
        var hash = _hasher.HashPassword(reusedPlain, out var salt);

        var history = new List<PasswordHistoryRecord>
        {
            new() { PasswordHash = hash, PasswordSalt = salt, ChangedDate = DateTime.Now.AddDays(-10) }
        };

        var result = _validator.Validate(reusedPlain, reusedPlain, "DifferentCurrent#1", settings, history, _hasher);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.Contains("cannot reuse") || e.Contains("used recently"));
    }
}
