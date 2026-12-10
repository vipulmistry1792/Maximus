using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Maximus.Core.Abstractions;
using Maximus.Core.Domain;
using Maximus.Core.Domain.Entities;
using Maximus.Core.Enums;
using Maximus.Infrastructure.Sql.Context;
using Maximus.Infrastructure.Sql.Sinks;
using Xunit;

namespace Maximus.IntegrationTests;

public class DynamicMappingSinkOnChangeTests : IDisposable
{
    private readonly SqliteConnection _conn;
    private readonly ServiceProvider _sp;
    private readonly StubConfigStore _config = new();
    private readonly DynamicMappingSink _sink;

    public DynamicMappingSinkOnChangeTests()
    {
        _conn = new SqliteConnection("Filename=:memory:");
        _conn.Open();

        using (var cmd = _conn.CreateCommand())
        {
            cmd.CommandText = @"
                CREATE TABLE TestChangeLog (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Step INTEGER NULL,
                    Temp REAL NULL,
                    Speed REAL NULL,
                    LoggedAt TEXT NULL
                );";
            cmd.ExecuteNonQuery();
        }

        var services = new ServiceCollection();
        services.AddLogging(b => b.AddProvider(NullLoggerProvider.Instance));
        services.AddDbContext<CcsDbContext>(o => o.UseSqlite(_conn), ServiceLifetime.Scoped);
        _sp = services.BuildServiceProvider();

        using (var scope = _sp.CreateScope())
            scope.ServiceProvider.GetRequiredService<CcsDbContext>().Database.EnsureCreated();

        _sink = new DynamicMappingSink(
            _sp.GetRequiredService<IServiceScopeFactory>(),
            _config,
            NullLogger<DynamicMappingSink>.Instance);
    }

    private static TagReading R(string tag, object value, DateTimeOffset ts, Quality quality = Quality.Good) => new()
    {
        Machine = "M1",
        ServerId = "S1",
        DeviceId = "PLC",
        TagName = tag,
        Value = value,
        Quality = quality,
        SourceTimestamp = ts
    };

    private List<(int? Step, double? Temp, double? Speed)> ReadRows()
    {
        var list = new List<(int?, double?, double?)>();
        using var cmd = _conn.CreateCommand();
        cmd.CommandText = "SELECT Step, Temp, Speed FROM TestChangeLog ORDER BY Id;";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add((
                reader.IsDBNull(0) ? null : reader.GetInt32(0),
                reader.IsDBNull(1) ? null : reader.GetDouble(1),
                reader.IsDBNull(2) ? null : reader.GetDouble(2)));
        }
        return list;
    }

    [Fact]
    public async Task OnChange_AnyChange_replays_intra_batch_changes_and_skips_unchanged()
    {
        _config.Mappings = new List<TagWriteMapping>
        {
            new()
            {
                Id = 1, Name = "Temp log", TagKey = "PLC.Temp", SourceType = "Tag",
                TargetTable = "TestChangeLog", TargetColumn = "Temp",
                Operation = "Insert", Trigger = "OnChange", TriggerEdgeMode = "AnyChange",
                GoodQualityOnly = true, Enabled = true
            }
        };

        var t0 = DateTimeOffset.UtcNow;
        await _sink.WriteBatchAsync(new[]
        {
            R("Temp", 10.0, t0),
            R("Temp", 20.0, t0.AddMilliseconds(100)),
            R("Temp", 20.0, t0.AddMilliseconds(200)),
            R("Temp", 30.0, t0.AddMilliseconds(300))
        }, default);

        // Next batch repeats 30.0 -> should not insert a duplicate row
        await _sink.WriteBatchAsync(new[]
        {
            R("Temp", 30.0, t0.AddSeconds(1))
        }, default);

        var rows = ReadRows();
        rows.Select(r => r.Temp).Should().Equal(10.0, 20.0, 30.0);
    }

    [Theory]
    [InlineData("Rising", new[] { 0, 1, 0, 1 }, new[] { 1.0, 1.0 })]
    [InlineData("Falling", new[] { 1, 0, 1, 0 }, new[] { 0.0, 0.0 })]
    [InlineData("RisingAndFalling", new[] { 0, 1, 1, 0 }, new[] { 1.0, 0.0 })]
    public async Task OnChange_respects_TriggerEdgeMode(string edgeMode, int[] sequence, double[] expectedTemps)
    {
        _config.Mappings = new List<TagWriteMapping>
        {
            new()
            {
                Id = 2, Name = "Edge test", TagKey = "PLC.Bit", SourceType = "Tag",
                TargetTable = "TestChangeLog", TargetColumn = "Temp",
                Operation = "Insert", Trigger = "OnChange", TriggerEdgeMode = edgeMode,
                GoodQualityOnly = true, Enabled = true
            }
        };

        var t0 = DateTimeOffset.UtcNow;
        var readings = sequence
            .Select((v, idx) => R("Bit", v, t0.AddMilliseconds(idx * 50)))
            .ToArray();

        await _sink.WriteBatchAsync(readings, default);

        var rows = ReadRows();
        rows.Select(r => r.Temp).Should().Equal(expectedTemps.Cast<double?>());
    }

    [Fact]
    public async Task OnChange_RowGroup_fires_when_any_member_changes_and_coalesces_same_timestamp()
    {
        _config.Mappings = new List<TagWriteMapping>
        {
            new()
            {
                Id = 10, Name = "Group Temp", TagKey = "PLC.Temp", SourceType = "Tag",
                TargetTable = "TestChangeLog", TargetColumn = "Temp", RowGroup = "G1",
                Operation = "Insert", Trigger = "OnChange", TriggerEdgeMode = "AnyChange",
                GoodQualityOnly = true, Enabled = true
            },
            new()
            {
                Id = 11, Name = "Group Speed", TagKey = "PLC.Speed", SourceType = "Tag",
                TargetTable = "TestChangeLog", TargetColumn = "Speed", RowGroup = "G1",
                Operation = "Insert", Trigger = "OnChange", TriggerEdgeMode = "AnyChange",
                GoodQualityOnly = true, Enabled = true
            }
        };

        var t0 = DateTimeOffset.UtcNow;
        // Same timestamp initial poll -> should coalesce into 1 complete row (60, 100)
        await _sink.WriteBatchAsync(new[]
        {
            R("Temp", 60.0, t0),
            R("Speed", 100.0, t0)
        }, default);

        // Only the 2nd member tag ("Speed") changes -> must still fire using carried-forward Temp=60
        await _sink.WriteBatchAsync(new[]
        {
            R("Speed", 120.0, t0.AddSeconds(1))
        }, default);

        var rows = ReadRows();
        rows.Should().HaveCount(2);
        rows[0].Temp.Should().Be(60.0);
        rows[0].Speed.Should().Be(100.0);
        rows[1].Temp.Should().Be(60.0);
        rows[1].Speed.Should().Be(120.0);
    }

    [Fact]
    public async Task OnChange_GoodQualityOnly_ignores_bad_readings()
    {
        _config.Mappings = new List<TagWriteMapping>
        {
            new()
            {
                Id = 20, Name = "Quality check", TagKey = "PLC.Temp", SourceType = "Tag",
                TargetTable = "TestChangeLog", TargetColumn = "Temp",
                Operation = "Insert", Trigger = "OnChange", TriggerEdgeMode = "AnyChange",
                GoodQualityOnly = true, Enabled = true
            }
        };

        var t0 = DateTimeOffset.UtcNow;
        await _sink.WriteBatchAsync(new[]
        {
            R("Temp", 10.0, t0, Quality.Good),
            R("Temp", 99.0, t0.AddMilliseconds(100), Quality.Bad),
            R("Temp", 15.0, t0.AddMilliseconds(200), Quality.Good)
        }, default);

        ReadRows().Select(r => r.Temp).Should().Equal(10.0, 15.0);
    }

    [Fact]
    public async Task OnChange_with_TriggerTagKey_watches_specified_tag_with_row_aggregates()
    {
        _config.Mappings = new List<TagWriteMapping>
        {
            new()
            {
                Id = 30, Name = "Cycle Step", TagKey = "PLC.Step", SourceType = "Tag",
                TargetTable = "TestChangeLog", TargetColumn = "Step", RowGroup = "Cycle",
                Operation = "Insert", Trigger = "OnChange",
                TriggerTagKey = "PLC.Step", TriggerEdgeMode = "AnyChange",
                GoodQualityOnly = true, Enabled = true
            },
            new()
            {
                Id = 31, Name = "Cycle Max Temp", TagKey = "PLC.Temp", SourceType = "Tag",
                TargetTable = "TestChangeLog", TargetColumn = "Temp", RowGroup = "Cycle",
                Operation = "Insert", Trigger = "OnChange", Aggregate = "Max",
                TriggerTagKey = "PLC.Step", TriggerEdgeMode = "AnyChange",
                GoodQualityOnly = true, Enabled = true
            }
        };

        var t0 = DateTimeOffset.UtcNow;
        await _sink.WriteBatchAsync(new[]
        {
            R("Temp", 50.0, t0),
            R("Step", 1, t0.AddMilliseconds(50)),
            R("Temp", 70.0, t0.AddMilliseconds(100)),
            R("Temp", 60.0, t0.AddMilliseconds(150)),
            R("Step", 2, t0.AddMilliseconds(200))
        }, default);

        var rows = ReadRows();
        rows.Should().HaveCount(2);
        rows[0].Step.Should().Be(1);
        rows[0].Temp.Should().Be(50.0);
        rows[1].Step.Should().Be(2);
        rows[1].Temp.Should().Be(70.0);
    }

    [Fact]
    public async Task OnChange_EnableGate_numeric_state_logs_only_when_state_equals_EnableTagValue()
    {
        _config.Mappings = new List<TagWriteMapping>
        {
            new()
            {
                Id = 40, Name = "State Gated Temp", TagKey = "PLC.Temp", SourceType = "Tag",
                TargetTable = "TestChangeLog", TargetColumn = "Temp",
                Operation = "Insert", Trigger = "OnChange", TriggerEdgeMode = "AnyChange",
                EnableTagKey = "PLC.Current_State", EnableTagValue = 5,
                GoodQualityOnly = true, Enabled = true
            }
        };

        var t0 = DateTimeOffset.UtcNow;

        // State = 2 -> gate closed, changes ignored
        await _sink.WriteBatchAsync(new[]
        {
            R("Current_State", 2, t0),
            R("Temp", 20.0, t0.AddMilliseconds(50)),
            R("Temp", 25.0, t0.AddMilliseconds(100))
        }, default);

        // State = 5 -> gate open, both changes recorded
        await _sink.WriteBatchAsync(new[]
        {
            R("Current_State", 5, t0.AddMilliseconds(200)),
            R("Temp", 30.0, t0.AddMilliseconds(250)),
            R("Temp", 35.0, t0.AddMilliseconds(300))
        }, default);

        // State = 6 -> gate closed again, ignored
        await _sink.WriteBatchAsync(new[]
        {
            R("Current_State", 6, t0.AddMilliseconds(400)),
            R("Temp", 40.0, t0.AddMilliseconds(450))
        }, default);

        ReadRows().Select(r => r.Temp).Should().Equal(30.0, 35.0);
    }

    [Fact]
    public async Task OnChange_EnableGate_boolean_mode_logs_only_while_true()
    {
        _config.Mappings = new List<TagWriteMapping>
        {
            new()
            {
                Id = 41, Name = "Bool Gated Temp", TagKey = "PLC.Temp", SourceType = "Tag",
                TargetTable = "TestChangeLog", TargetColumn = "Temp",
                Operation = "Insert", Trigger = "OnChange", TriggerEdgeMode = "AnyChange",
                EnableTagKey = "PLC.Batch_Active", EnableTagValue = null,
                GoodQualityOnly = true, Enabled = true
            }
        };

        var t0 = DateTimeOffset.UtcNow;
        await _sink.WriteBatchAsync(new[]
        {
            R("Batch_Active", 0, t0),
            R("Temp", 10.0, t0.AddMilliseconds(50)),
            R("Batch_Active", 1, t0.AddMilliseconds(100)),
            R("Temp", 20.0, t0.AddMilliseconds(150)),
            R("Temp", 25.0, t0.AddMilliseconds(200)),
            R("Batch_Active", 0, t0.AddMilliseconds(250)),
            R("Temp", 30.0, t0.AddMilliseconds(300))
        }, default);

        ReadRows().Select(r => r.Temp).Should().Equal(20.0, 25.0);
    }

    public void Dispose()
    {
        _sp.Dispose();
        _conn.Dispose();
    }

    private sealed class StubConfigStore : IConfigurationStore
    {
        public List<TagWriteMapping> Mappings { get; set; } = new();

        public Task<IReadOnlyList<ServerConfiguration>> GetServersAsync(CancellationToken ct)
            => Task.FromResult<IReadOnlyList<ServerConfiguration>>(Array.Empty<ServerConfiguration>());
        public Task<IReadOnlyList<TagMaster>> GetTagsAsync(CancellationToken ct)
            => Task.FromResult<IReadOnlyList<TagMaster>>(Array.Empty<TagMaster>());
        public Task<IReadOnlyList<TagConfiguration>> GetTagConfigsAsync(CancellationToken ct)
            => Task.FromResult<IReadOnlyList<TagConfiguration>>(Array.Empty<TagConfiguration>());
        public Task<IReadOnlyList<AlarmConfiguration>> GetAlarmConfigsAsync(CancellationToken ct)
            => Task.FromResult<IReadOnlyList<AlarmConfiguration>>(Array.Empty<AlarmConfiguration>());
        public Task<IReadOnlyList<TagWriteMapping>> GetWriteMappingsAsync(CancellationToken ct)
            => Task.FromResult<IReadOnlyList<TagWriteMapping>>(Mappings);
        public Task<IReadOnlyList<MappingPostAction>> GetPostActionsAsync(CancellationToken ct)
            => Task.FromResult<IReadOnlyList<MappingPostAction>>(Array.Empty<MappingPostAction>());
        public Task<IReadOnlyList<WriteFailureAction>> GetWriteFailureActionsAsync(CancellationToken ct)
            => Task.FromResult<IReadOnlyList<WriteFailureAction>>(Array.Empty<WriteFailureAction>());
        public Task<LoggingConfiguration?> GetActiveLoggingConfigAsync(CancellationToken ct)
            => Task.FromResult<LoggingConfiguration?>(null);
        public Task<DateTimeOffset> GetLastChangedUtcAsync(CancellationToken ct)
            => Task.FromResult(DateTimeOffset.MinValue);
    }
}
