using System;
using Maximus.Auth.Core.Models;
using Maximus.Auth.Core.Services;
using FluentAssertions;
using Xunit;

namespace Maximus.Auth.Tests;

public class AccountLockoutServiceTests
{
    private readonly AccountLockoutService _service = new();

    [Fact]
    public void IsLocked_AdministrativeBlock_ReturnsLockedTrue()
    {
        var user = new UserAccount { IsBlocked = 1 };

        var isLocked = _service.IsLocked(user, DateTime.Now, out var reason);

        isLocked.Should().BeTrue();
        reason.Should().Contain("administratively blocked");
    }

    [Fact]
    public void IsLocked_TemporaryLockoutActive_ReturnsLockedTrue()
    {
        var now = DateTime.Now;
        var user = new UserAccount
        {
            IsBlocked = 0,
            LockoutUntil = now.AddMinutes(10),
            FailedAttempts = 3
        };

        var isLocked = _service.IsLocked(user, now, out var reason);

        isLocked.Should().BeTrue();
        reason.Should().Contain("temporarily locked");
    }

    [Fact]
    public void IsLocked_TemporaryLockoutExpired_ReturnsLockedFalse()
    {
        var now = DateTime.Now;
        var user = new UserAccount
        {
            IsBlocked = 0,
            LockoutUntil = now.AddMinutes(-2), // expired 2 minutes ago
            FailedAttempts = 3
        };

        var isLocked = _service.IsLocked(user, now, out var reason);

        isLocked.Should().BeFalse();
    }
}
