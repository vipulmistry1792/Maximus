using System;
using Maximus.Auth.Core.Services;
using FluentAssertions;
using Xunit;

namespace Maximus.Auth.Tests;

public class PasswordExpiryServiceTests
{
    private readonly PasswordExpiryService _service = new();

    [Fact]
    public void CalculateExpiryDate_DaysZero_ReturnsNull_MeaningNeverExpires()
    {
        var result = _service.CalculateExpiryDate(0, DateTime.Now);

        result.Should().BeNull();
    }

    [Fact]
    public void CalculateExpiryDate_DaysNegative_ThrowsArgumentException()
    {
        var act = () => _service.CalculateExpiryDate(-5, DateTime.Now);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void CalculateExpiryDate_PositiveDays_ReturnsExactDateOnly()
    {
        var baseDate = new DateTime(2026, 11, 1, 14, 30, 0);
        var result = _service.CalculateExpiryDate(90, baseDate);

        result.Should().Be(baseDate.AddDays(90));
    }

    [Fact]
    public void EvaluateExpiry_NeverExpires_ReturnsIsNeverExpiresTrue()
    {
        var status = _service.EvaluateExpiry(null, 10, DateTime.Now);

        status.IsNeverExpires.Should().BeTrue();
        status.IsExpired.Should().BeFalse();
        status.ShouldWarn.Should().BeFalse();
    }

    [Fact]
    public void EvaluateExpiry_ExpiredInPast_ReturnsIsExpiredTrue()
    {
        var now = new DateTime(2026, 11, 19);
        var expiry = new DateTime(2026, 11, 15);

        var status = _service.EvaluateExpiry(expiry, 10, now);

        status.IsExpired.Should().BeTrue();
    }

    [Fact]
    public void EvaluateExpiry_ExpiringIn5Days_ReturnsShouldWarnTrue()
    {
        var now = new DateTime(2026, 11, 19);
        var expiry = new DateTime(2026, 11, 24);

        var status = _service.EvaluateExpiry(expiry, 10, now);

        status.IsExpired.Should().BeFalse();
        status.ShouldWarn.Should().BeTrue();
        status.RemainingDays.Should().Be(5);
    }
}
