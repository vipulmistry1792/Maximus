using System.Text;
using Maximus.Application.Diagnostics;
using Maximus.Configuration;
using Maximus.Core.Domain;
using Maximus.Core.Enums;
using Maximus.Infrastructure.Sql.Sinks;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Maximus.IntegrationTests;

public class MultiMachineRecipeOptionsTests
{
    [Fact]
    public void Defaults_are_enabled()
    {
        var multi = new MultiMachineRecipeOptions();
        var machine = new MachineRecipeOptions();

        multi.Enabled.Should().BeTrue();
        machine.Enabled.Should().BeTrue();
        multi.For("CCS720").Enabled.Should().BeTrue();
    }

    [Fact]
    public void Binds_direct_machine_sections_and_enabled_flags()
    {
        const string json = """
        {
          "Ccs": {
            "RecipeMachines": {
              "Enabled": false,
              "CCS720": {
                "Enabled": false,
                "DeviceIds": [ "CCS720_S7", "CCS720_DA" ],
                "StartBit": "EX_SV_Service",
                "EndBit": "EX_EV_Service",
                "BatchIdTag": "PLC_BATCH_NAME",
                "LotNoTag": "Lot_No",
                "StartType": "Start_Value.",
                "EndType": "End_Value."
              }
            }
          }
        }
        """;

        var config = new ConfigurationBuilder()
            .AddJsonStream(new MemoryStream(Encoding.UTF8.GetBytes(json)))
            .Build();

        var services = new ServiceCollection();
        services.AddMultiMachineRecipeOptions(config);
        using var sp = services.BuildServiceProvider();

        var opts = sp.GetRequiredService<IOptionsMonitor<MultiMachineRecipeOptions>>().CurrentValue;

        opts.Enabled.Should().BeFalse();
        opts.Machines.Should().ContainKey("CCS720");
        opts.Canonicalize("CCS720_S7").Should().Be("CCS720");
        opts.Canonicalize("CCS720_DA").Should().Be("CCS720");

        var machine = opts.For("CCS720");
        machine.Enabled.Should().BeFalse();
        machine.DeviceIds.Should().BeEquivalentTo(new[] { "CCS720_S7", "CCS720_DA" });
    }

    [Fact]
    public async Task WriteBatchAsync_skips_all_machines_when_globally_disabled()
    {
        var scopeFactory = new CountingScopeFactory();
        var options = new TestOptionsMonitor<MultiMachineRecipeOptions>(new MultiMachineRecipeOptions
        {
            Enabled = false,
            Machines = new(StringComparer.OrdinalIgnoreCase)
            {
                ["CCS720"] = new MachineRecipeOptions
                {
                    Enabled = true,
                    DeviceIds = new() { "CCS720_S7" }
                }
            }
        });

        var sut = CreateService(scopeFactory, options);

        await sut.WriteBatchAsync(CreateTriggerBatch("CCS720_S7"), CancellationToken.None);

        scopeFactory.ScopeCount.Should().Be(0);
    }

    [Fact]
    public async Task WriteBatchAsync_skips_only_disabled_machine()
    {
        var scopeFactory = new CountingScopeFactory();
        var options = new TestOptionsMonitor<MultiMachineRecipeOptions>(new MultiMachineRecipeOptions
        {
            Enabled = true,
            Machines = new(StringComparer.OrdinalIgnoreCase)
            {
                ["CCS720"] = new MachineRecipeOptions
                {
                    Enabled = false,
                    DeviceIds = new() { "CCS720_S7" }
                },
                ["CCS320"] = new MachineRecipeOptions
                {
                    Enabled = true,
                    DeviceIds = new() { "CCS320_S7" }
                }
            }
        });

        var sut = CreateService(scopeFactory, options);

        await sut.WriteBatchAsync(CreateTriggerBatch("CCS720_S7"), CancellationToken.None);
        scopeFactory.ScopeCount.Should().Be(0);

        await sut.WriteBatchAsync(CreateTriggerBatch("CCS320_S7"), CancellationToken.None);
        scopeFactory.ScopeCount.Should().BeGreaterThan(0);
    }

    private static CommonRecipeService CreateService(
        CountingScopeFactory scopeFactory,
        IOptionsMonitor<MultiMachineRecipeOptions> options)
    {
        var diag = new TestOptionsMonitor<RecipeDiagnosticsOptions>(new RecipeDiagnosticsOptions());
        var sqlLogger = new SqlLogger(NullLoggerFactory.Instance, 250);
        return new CommonRecipeService(
            scopeFactory,
            options,
            diag,
            sqlLogger,
            NullLogger<CommonRecipeService>.Instance);
    }

    private static IReadOnlyList<TagReading> CreateTriggerBatch(string deviceId)
    {
        var now = DateTimeOffset.UtcNow;
        return new[]
        {
            new TagReading
            {
                Machine = deviceId,
                ServerId = "S",
                DeviceId = deviceId,
                TagName = "PLC_BATCH_NAME",
                Value = "BATCH-001",
                Quality = Quality.Good,
                SourceTimestamp = now
            },
            new TagReading
            {
                Machine = deviceId,
                ServerId = "S",
                DeviceId = deviceId,
                TagName = "EX_SV_Service",
                Value = true,
                Quality = Quality.Good,
                SourceTimestamp = now
            }
        };
    }

    private sealed class CountingScopeFactory : IServiceScopeFactory
    {
        public int ScopeCount { get; private set; }

        public IServiceScope CreateScope()
        {
            ScopeCount++;
            return new DummyScope();
        }

        private sealed class DummyScope : IServiceScope
        {
            public IServiceProvider ServiceProvider { get; } = new ServiceCollection().BuildServiceProvider();
            public void Dispose() { }
        }
    }

    private sealed class TestOptionsMonitor<T> : IOptionsMonitor<T>
    {
        public TestOptionsMonitor(T currentValue) => CurrentValue = currentValue;
        public T CurrentValue { get; }
        public T Get(string? name) => CurrentValue;
        public IDisposable? OnChange(Action<T, string?> listener) => null;
    }
}
