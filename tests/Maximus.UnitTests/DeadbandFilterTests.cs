using FluentAssertions;
using Maximus.Application.Pipeline;
using Maximus.Core.Domain;
using Maximus.Core.Enums;
using Xunit;

namespace Maximus.UnitTests;

public class DeadbandFilterTests
{
    private static TagReading R(double v) => new()
    {
        Machine = "CCS", ServerId = "S", DeviceId = "CCS", TagName = "PT01",
        Value = v, Quality = Quality.Good, SourceTimestamp = DateTimeOffset.UtcNow
    };

    [Fact]
    public void First_value_always_forwarded()
    {
        var f = new DeadbandFilter();
        f.ShouldForward(R(10), 0.5).Should().BeTrue();
    }

    [Fact]
    public void Change_within_deadband_suppressed()
    {
        var f = new DeadbandFilter();
        f.ShouldForward(R(10.0), 0.5).Should().BeTrue();
        f.ShouldForward(R(10.2), 0.5).Should().BeFalse();   // delta 0.2 < 0.5
    }

    [Fact]
    public void Change_beyond_deadband_forwarded()
    {
        var f = new DeadbandFilter();
        f.ShouldForward(R(10.0), 0.5).Should().BeTrue();
        f.ShouldForward(R(10.6), 0.5).Should().BeTrue();    // delta 0.6 >= 0.5
    }

    [Fact]
    public void Zero_deadband_forwards_everything()
    {
        var f = new DeadbandFilter();
        f.ShouldForward(R(1), 0).Should().BeTrue();
        f.ShouldForward(R(1), 0).Should().BeTrue();
    }
}
