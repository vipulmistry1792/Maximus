using FluentAssertions;
using Maximus.Core.Domain;
using Maximus.Core.Enums;
using Maximus.Infrastructure.Queue;
using Xunit;

namespace Maximus.UnitTests;

public class BackgroundTaskQueueTests
{
    private static TagReading R(string tag) => new()
    {
        Machine = "CCS", ServerId = "S", DeviceId = "CCS", TagName = tag,
        Value = 1.0, Quality = Quality.Good, SourceTimestamp = DateTimeOffset.UtcNow
    };

    [Fact]
    public async Task Enqueue_then_dequeue_roundtrips()
    {
        var q = new BackgroundTaskQueue(100);
        await q.EnqueueAsync(R("A"), default);
        await q.EnqueueAsync(R("B"), default);

        using var cts = new CancellationTokenSource();
        var seen = new List<string>();
        var reader = Task.Run(async () =>
        {
            await foreach (var r in q.DequeueAllAsync(cts.Token))
            {
                seen.Add(r.TagName);
                if (seen.Count == 2) cts.Cancel();
            }
        });
        try { await reader; } catch (OperationCanceledException) { }

        seen.Should().BeEquivalentTo(new[] { "A", "B" }, o => o.WithStrictOrdering());
    }

    [Fact]
    public void Capacity_is_exposed() => new BackgroundTaskQueue(42).Capacity.Should().Be(42);
}
