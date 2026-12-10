using System.Diagnostics;
using Maximus.Application.Pipeline;
using Maximus.Configuration;
using Maximus.Core.Abstractions;
using Maximus.Core.Domain;
using Maximus.Core.Enums;
using Maximus.Infrastructure.Opc;
using Maximus.Infrastructure.Opc.Providers;
using Maximus.Infrastructure.Queue;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Maximus.ProtocolTests;

public sealed class StartupConcurrencyTests
{
    private sealed class StubMetrics : IMetrics
    {
        public void IncReadings(long n) { }
        public void IncPersisted(long n) { }
        public void IncStoreForward(long n) { }
        public void IncDeadLetter(long n) { }
        public void RecordQueueDepth(int depth) { }
        public void RecordBatchLatency(double ms) { }
        public void SetDeviceStatus(string deviceId, DeviceStatus status) { }
    }

    private sealed class FakeProvider : OpcProviderBase
    {
        private readonly OpcProtocol _protocol;
        private readonly Func<CancellationToken, Task> _onConnect;

        public FakeProvider(string serverId, OpcProtocol protocol, Func<CancellationToken, Task> onConnect)
            : base(serverId)
        {
            _protocol = protocol;
            _onConnect = onConnect;
        }

        public override OpcProtocol Protocol => _protocol;

        public override async Task ConnectAsync(CancellationToken ct)
        {
            await _onConnect(ct).ConfigureAwait(false);
            SetStatus(DeviceStatus.Online);
        }

        public override Task DisconnectAsync(CancellationToken ct)
        {
            SetStatus(DeviceStatus.Offline);
            return Task.CompletedTask;
        }

        public override Task SubscribeAsync(IReadOnlyCollection<MonitoredTag> tags, CancellationToken ct)
            => Task.CompletedTask;

        public override Task<IReadOnlyList<TagReading>> ReadAsync(IReadOnlyCollection<MonitoredTag> tags, CancellationToken ct)
            => Task.FromResult<IReadOnlyList<TagReading>>(Array.Empty<TagReading>());

        public override Task WriteAsync(string nodeId, object? value, CancellationToken ct)
            => Task.CompletedTask;

        public override Task<bool> PingAsync(CancellationToken ct)
            => Task.FromResult(Status == DeviceStatus.Online);

        public override ValueTask DisposeAsync()
        {
            SetStatus(DeviceStatus.Offline);
            return ValueTask.CompletedTask;
        }
    }

    private sealed class DelegateFactory : IOpcProviderFactory
    {
        private readonly Func<OpcServerDescriptor, IOpcProvider> _create;
        public DelegateFactory(Func<OpcServerDescriptor, IOpcProvider> create) => _create = create;
        public IOpcProvider Create(OpcServerDescriptor descriptor) => _create(descriptor);
    }

    [Fact]
    public async Task StartAsync_ConnectsHealthyServersConcurrently_AndIsolatesHungOfflineServersByTimeout()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var factory = new DelegateFactory(d =>
        {
            if (d.ServerId.StartsWith("DEAD_", StringComparison.Ordinal))
            {
                // Simulate a non-responding PLC socket that hangs beyond startup timeout
                return new FakeProvider(d.ServerId, d.Protocol, async token =>
                {
                    await Task.Delay(TimeSpan.FromSeconds(30), token);
                });
            }

            return new FakeProvider(d.ServerId, d.Protocol, async token =>
            {
                await Task.Delay(50, token);
            });
        });

        await using var mgr = new OpcConnectionManager(
            factory,
            new BackgroundTaskQueue(1000),
            new StubMetrics(),
            new DeadbandFilter(),
            NullLogger<OpcConnectionManager>.Instance,
            startupConnectTimeout: TimeSpan.FromMilliseconds(250),
            maxStartupConcurrency: 10);

        var opts = new CcsOptions();
        for (int i = 1; i <= 5; i++)
        {
            opts.OpcServers.Add(new OpcServerOptions { ServerId = $"DEAD_{i}", Protocol = OpcProtocol.ModbusTcp, Enabled = true, ReconnectDelayMs = 5000 });
            opts.OpcServers.Add(new OpcServerOptions { ServerId = $"LIVE_{i}", Protocol = OpcProtocol.ModbusTcp, Enabled = true, ReconnectDelayMs = 5000 });
        }

        var sw = Stopwatch.StartNew();
        await mgr.StartAsync(opts, cts.Token);
        sw.Stop();

        // Sequential execution over 5 x 250ms+ or 30s would exceed 1.25s+; parallel completes near the single-server timeout!
        sw.ElapsedMilliseconds.Should().BeLessThan(1200);

        for (int i = 1; i <= 5; i++)
        {
            mgr.DeviceStatuses[$"LIVE_{i}"].Should().Be(DeviceStatus.Online);
            mgr.DeviceStatuses[$"DEAD_{i}"].Should().BeOneOf(DeviceStatus.Faulted, DeviceStatus.Offline, DeviceStatus.Connecting);
        }
    }

    [Fact]
    public async Task StartAsync_RespectsMaxConcurrencyBound_AndSerializesOpcDaStaConnections()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        int activeDa = 0, maxDa = 0;
        int activeNet = 0, maxNet = 0;

        var factory = new DelegateFactory(d =>
        {
            if (d.Protocol == OpcProtocol.Da)
            {
                return new FakeProvider(d.ServerId, d.Protocol, async token =>
                {
                    int cur = Interlocked.Increment(ref activeDa);
                    UpdateMax(ref maxDa, cur);
                    try { await Task.Delay(60, token); }
                    finally { Interlocked.Decrement(ref activeDa); }
                });
            }

            return new FakeProvider(d.ServerId, d.Protocol, async token =>
            {
                int cur = Interlocked.Increment(ref activeNet);
                UpdateMax(ref maxNet, cur);
                try { await Task.Delay(120, token); }
                finally { Interlocked.Decrement(ref activeNet); }
            });
        });

        await using var mgr = new OpcConnectionManager(
            factory,
            new BackgroundTaskQueue(1000),
            new StubMetrics(),
            new DeadbandFilter(),
            NullLogger<OpcConnectionManager>.Instance,
            startupConnectTimeout: TimeSpan.FromSeconds(3),
            maxStartupConcurrency: 4);

        var opts = new CcsOptions();
        for (int i = 1; i <= 3; i++)
            opts.OpcServers.Add(new OpcServerOptions { ServerId = $"DA_{i}", Protocol = OpcProtocol.Da, Enabled = true });
        for (int i = 1; i <= 10; i++)
            opts.OpcServers.Add(new OpcServerOptions { ServerId = $"NET_{i}", Protocol = OpcProtocol.EtherNetIp, Enabled = true });

        await mgr.StartAsync(opts, cts.Token);

        maxDa.Should().Be(1, "OPC DA COM STA initializations must stay serialized");
        maxNet.Should().BeGreaterThan(1, "non-DA protocols must initialize in parallel");
        maxNet.Should().BeLessThanOrEqualTo(4, "maxStartupConcurrency must bound parallel TCP handshakes");
        mgr.DeviceStatuses.Values.Should().OnlyContain(s => s == DeviceStatus.Online);
    }

    private static void UpdateMax(ref int target, int candidate)
    {
        int cur;
        do
        {
            cur = Volatile.Read(ref target);
            if (candidate <= cur) return;
        } while (Interlocked.CompareExchange(ref target, candidate, cur) != cur);
    }
}
