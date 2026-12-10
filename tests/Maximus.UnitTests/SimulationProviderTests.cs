using FluentAssertions;
using Maximus.Core.Abstractions;
using Maximus.Core.Domain;
using Maximus.Core.Enums;
using Maximus.Infrastructure.Opc.Simulation;
using Xunit;

namespace Maximus.UnitTests;

public class SimulationProviderTests
{
    private static MonitoredTag Tag(string node) =>
        new("CCS", "PT01", node, AcquisitionMode.Subscription, 100, 100, 0, 10, TagDataType.Double);

    [Fact]
    public async Task Subscription_emits_readings()
    {
        await using var p = new SimulationOpcProvider("SIM");
        var received = new List<TagReading>();
        p.ValueChanged += (_, r) => { lock (received) received.Add(r); };

        await p.ConnectAsync(default);
        await p.SubscribeAsync(new[] { Tag("Sine:offset=50,amp=10,period=10") }, default);
        for (int i = 0; i < 30; i++)
        {
            lock (received) { if (received.Count > 0) break; }
            await Task.Delay(50);
        }

        lock (received) received.Should().NotBeEmpty();
        received[0].Quality.Should().Be(Quality.Good);
        received[0].TagName.Should().Be("PT01");
    }

    [Fact]
    public async Task Constant_signal_reads_expected_value()
    {
        await using var p = new SimulationOpcProvider("SIM");
        await p.ConnectAsync(default);
        var reads = await p.ReadAsync(new[] { Tag("Constant:value=42") }, default);
        reads.Single().AsDouble().Should().Be(42);
    }

    [Fact]
    public async Task Ping_reflects_connection_state()
    {
        await using var p = new SimulationOpcProvider("SIM");
        (await p.PingAsync(default)).Should().BeFalse();
        await p.ConnectAsync(default);
        (await p.PingAsync(default)).Should().BeTrue();
    }
}
