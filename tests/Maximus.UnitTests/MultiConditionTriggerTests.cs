using System.Text.Json;
using Maximus.Core.Abstractions;
using Maximus.Core.Domain;
using Maximus.Core.Domain.Entities;
using Maximus.Core.Enums;
using Maximus.Infrastructure.Sql.Context;
using Maximus.Infrastructure.Sql.Sinks;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Maximus.UnitTests;

public sealed class MultiConditionTriggerTests
{
    private sealed class StubConfigStore : IConfigurationStore
    {
        public List<TagWriteMapping> Mappings { get; } = new();

        public Task<IReadOnlyList<ServerConfiguration>> GetServersAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<ServerConfiguration>>(Array.Empty<ServerConfiguration>());
        public Task<IReadOnlyList<DeviceConfiguration>> GetDeviceConfigsAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<DeviceConfiguration>>(Array.Empty<DeviceConfiguration>());
        public Task<IReadOnlyList<TagConfiguration>> GetTagConfigsAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<TagConfiguration>>(Array.Empty<TagConfiguration>());
        public Task<IReadOnlyList<AlarmConfiguration>> GetAlarmConfigsAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<AlarmConfiguration>>(Array.Empty<AlarmConfiguration>());
        public Task<IReadOnlyList<TagWriteMapping>> GetWriteMappingsAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<TagWriteMapping>>(Mappings);
        public Task<IReadOnlyList<MappingPostAction>> GetPostActionsAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<MappingPostAction>>(Array.Empty<MappingPostAction>());
        public Task<IReadOnlyList<WriteFailureAction>> GetWriteFailureActionsAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<WriteFailureAction>>(Array.Empty<WriteFailureAction>());
        public Task<IReadOnlyList<DeviceMaster>> GetDevicesAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<DeviceMaster>>(Array.Empty<DeviceMaster>());
        public Task<IReadOnlyList<TagMaster>> GetTagsAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<TagMaster>>(Array.Empty<TagMaster>());
        public Task<LoggingConfiguration?> GetActiveLoggingConfigAsync(CancellationToken ct = default)
            => Task.FromResult<LoggingConfiguration?>(null);
        public Task<DateTimeOffset> GetLastChangedUtcAsync(CancellationToken ct = default)
            => Task.FromResult(DateTimeOffset.UtcNow);
    }

    private static (ServiceProvider sp, SqliteConnection conn) BuildEnv()
    {
        var conn = new SqliteConnection("Filename=:memory:");
        conn.Open();

        using (var init = conn.CreateCommand())
        {
            init.CommandText = @"
                CREATE TABLE TestLog (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Temp REAL NULL
                );";
            init.ExecuteNonQuery();
        }

        var sc = new ServiceCollection();
        sc.AddDbContext<CcsDbContext>(o => o.UseSqlite(conn));
        var sp = sc.BuildServiceProvider();
        using (var scope = sp.CreateScope())
        {
            scope.ServiceProvider.GetRequiredService<CcsDbContext>().Database.EnsureCreated();
        }
        return (sp, conn);
    }

    private static TagReading R(string tag, object val, DateTimeOffset ts)
        => new()
        {
            Machine = "S1",
            ServerId = "S1",
            DeviceId = "D1",
            TagName = tag,
            Value = val,
            Quality = Quality.Good,
            SourceTimestamp = ts,
            ServerTimestamp = ts,
            Status = "Good",
            DataType = TagDataType.Double
        };

    [Fact]
    public async Task OnChange_MultiCondition_And_In_GreaterThan_GatesCorrectly()
    {
        var (sp, conn) = BuildEnv();
        using var _ = conn;
        await using var __ = sp;

        var store = new StubConfigStore();
        store.Mappings.Add(new TagWriteMapping
        {
            Id = 1,
            Name = "TempOnRun",
            TagKey = "S1.Temp",
            SourceType = "Tag",
            TargetTable = "TestLog",
            TargetColumn = "Temp",
            Operation = "Insert",
            RowGroup = "Grp1",
            Trigger = "OnChange",
            ConditionLogic = "AND",
            ConditionsJson = JsonSerializer.Serialize(new[]
            {
                new MappingCondition { TagKey = "S1.State", Operator = "In", Value = "2,5" },
                new MappingCondition { TagKey = "S1.Temp", Operator = ">", Value = "100" }
            }),
            Enabled = true
        });

        var sink = new DynamicMappingSink(
            sp.GetRequiredService<IServiceScopeFactory>(),
            store,
            NullLogger<DynamicMappingSink>.Instance);

        var t0 = DateTimeOffset.UtcNow;
        // 1) State = 1 (not in 2,5) -> should skip
        await sink.WriteBatchAsync(new[] { R("State", 1.0, t0), R("Temp", 120.0, t0) }, CancellationToken.None);
        Assert.Equal(0L, CountRows(conn));

        // 2) State = 2, Temp = 90 (<= 100) -> should skip
        await sink.WriteBatchAsync(new[] { R("State", 2.0, t0.AddSeconds(1)), R("Temp", 90.0, t0.AddSeconds(1)) }, CancellationToken.None);
        Assert.Equal(0L, CountRows(conn));

        // 3) State = 2, Temp = 115 (> 100) -> should fire!
        await sink.WriteBatchAsync(new[] { R("State", 2.0, t0.AddSeconds(2)), R("Temp", 115.0, t0.AddSeconds(2)) }, CancellationToken.None);
        Assert.Equal(1L, CountRows(conn));

        var diag = Assert.Single(sink.GetTriggerDiagnostics());
        Assert.Equal(1, diag.FireCount);
        Assert.Equal("fired", diag.LastSkipReason);
    }

    [Fact]
    public async Task OnTrigger_SuppressStartupEdge_And_Cooldown_Work()
    {
        var (sp, conn) = BuildEnv();
        using var _ = conn;
        await using var __ = sp;

        var store = new StubConfigStore();
        store.Mappings.Add(new TagWriteMapping
        {
            Id = 2,
            Name = "BatchEndTemp",
            TagKey = "S1.Temp",
            SourceType = "Tag",
            TargetTable = "TestLog",
            TargetColumn = "Temp",
            Operation = "Insert",
            RowGroup = "Grp2",
            Trigger = "OnTrigger",
            TriggerTagKey = "S1.DoneBit",
            TriggerEdgeMode = "Rising",
            SuppressStartupEdge = true,
            CooldownMs = 60_000,
            Enabled = true
        });

        var sink = new DynamicMappingSink(
            sp.GetRequiredService<IServiceScopeFactory>(),
            store,
            NullLogger<DynamicMappingSink>.Instance);

        var t0 = DateTimeOffset.UtcNow;
        // 1) Startup sees DoneBit already 1 -> suppressed
        await sink.WriteBatchAsync(new[] { R("DoneBit", true, t0), R("Temp", 55.0, t0) }, CancellationToken.None);
        Assert.Equal(0L, CountRows(conn));

        // 2) DoneBit drops to 0 then rises to 1 -> fires 1 row
        await sink.WriteBatchAsync(new[] { R("DoneBit", false, t0.AddSeconds(1)), R("DoneBit", true, t0.AddSeconds(2)), R("Temp", 65.0, t0.AddSeconds(2)) }, CancellationToken.None);
        Assert.Equal(1L, CountRows(conn));

        // 3) Immediate second rising edge inside CooldownMs (60s) -> skipped as cooldown
        await sink.WriteBatchAsync(new[] { R("DoneBit", false, t0.AddSeconds(3)), R("DoneBit", true, t0.AddSeconds(4)), R("Temp", 75.0, t0.AddSeconds(4)) }, CancellationToken.None);
        Assert.Equal(1L, CountRows(conn));

        var diag = Assert.Single(sink.GetTriggerDiagnostics());
        Assert.Equal(1, diag.FireCount);
        Assert.Equal("cooldown", diag.LastSkipReason);
    }

    [Fact]
    public async Task OnChange_DwellMs_HoldsUntilElapsed()
    {
        var (sp, conn) = BuildEnv();
        using var _ = conn;
        await using var __ = sp;

        var store = new StubConfigStore();
        store.Mappings.Add(new TagWriteMapping
        {
            Id = 3,
            Name = "DwellTemp",
            TagKey = "S1.Temp",
            SourceType = "Tag",
            TargetTable = "TestLog",
            TargetColumn = "Temp",
            Operation = "Insert",
            RowGroup = "Grp3",
            Trigger = "OnChange",
            DwellMs = 5000,
            Enabled = true
        });

        var sink = new DynamicMappingSink(
            sp.GetRequiredService<IServiceScopeFactory>(),
            store,
            NullLogger<DynamicMappingSink>.Instance);

        var t0 = DateTimeOffset.UtcNow;
        await sink.WriteBatchAsync(new[] { R("Temp", 101.0, t0) }, CancellationToken.None);
        Assert.Equal(0L, CountRows(conn));

        var diag = Assert.Single(sink.GetTriggerDiagnostics());
        Assert.Equal("dwell-waiting", diag.LastSkipReason);
    }

    private static long CountRows(SqliteConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM TestLog;";
        return (long)(cmd.ExecuteScalar() ?? 0L);
    }
}
