using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Maximus.Application.Pipeline;
using Maximus.Configuration;
using Maximus.Core.Abstractions;
using Maximus.Core.Domain;
using Maximus.Core.Domain.Entities;
using Maximus.Core.Enums;
using Maximus.Infrastructure.Sql.Context;
using Maximus.Infrastructure.Sql.Reporting;
using Maximus.Infrastructure.Sql.Repositories;
using Maximus.Infrastructure.Sql.Sinks;
using Xunit;

namespace Maximus.IntegrationTests;

/// <summary>
/// Exercises the real persistence pipeline against an in-memory SQLite database:
/// BatchDispatcher -> SqlTagHistorySink -> TagHistory, plus the SQL ReportService.
/// A no-retry pass-through executor is used so failures surface immediately.
/// </summary>
public class PipelineIntegrationTests : IDisposable
{
    private readonly SqliteConnection _conn;
    private readonly ServiceProvider _sp;

    public PipelineIntegrationTests()
    {
        _conn = new SqliteConnection("Filename=:memory:");
        _conn.Open();

        var services = new ServiceCollection();
        services.AddLogging(b => b.AddProvider(NullLoggerProvider.Instance));
        services.AddDbContext<CcsDbContext>(o => o.UseSqlite(_conn), ServiceLifetime.Scoped);
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        services.AddSingleton<ITagDataSink, SqlTagHistorySink>();
        services.AddScoped<IReportService, ReportService>();
        _sp = services.BuildServiceProvider();

        using var scope = _sp.CreateScope();
        scope.ServiceProvider.GetRequiredService<CcsDbContext>().Database.EnsureCreated();
    }

    // Pass-through executor: run the action once, report success/failure.
    private static BatchDispatcher.ResilientExecutor PassThrough => async (op, action, ct) =>
    {
        try { await action(ct); return true; } catch { return false; }
    };

    private static TagReading Reading(string tag, double v) => new()
    {
        Machine = "CCS", ServerId = "CCS-LINE-1", DeviceId = "CCS", TagName = tag,
        Value = v, Quality = Quality.Good, SourceTimestamp = DateTimeOffset.UtcNow
    };

    [Fact]
    public async Task Dispatch_persists_readings_to_history()
    {
        var sinks = _sp.GetServices<ITagDataSink>();
        var dispatcher = new BatchDispatcher(sinks, new NoopMetrics(), PassThrough,
            NullLogger<BatchDispatcher>.Instance, new PipelineOptions());

        await dispatcher.DispatchAsync(new[]
        {
            Reading("PT01", 2.5), Reading("PT03", 1.8), Reading("RTD02", 65.0)
        }, default);

        using var scope = _sp.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<CcsDbContext>();
        (await ctx.TagHistory.CountAsync()).Should().Be(3);
        (await ctx.TagHistory.FirstAsync(x => x.TagName == "PT01")).Value.Should().Be(2.5);
    }

    [Fact]
    public async Task ReportService_builds_batch_report_from_sql()
    {
        using (var scope = _sp.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<CcsDbContext>();
            ctx.BatchHistory.Add(new BatchHistory
            {
                BatchId = "B001", RecipeType = "Production", RecipeName = "Compaction",
                CheckedBy = "op1", ApprovedBy = "sup1", StartTimeUtc = DateTimeOffset.UtcNow.AddHours(-2),
                EndTimeUtc = DateTimeOffset.UtcNow, ExecStatus = "Completed"
            });
            ctx.BatchSummary.Add(new BatchSummary
            { BatchId = "B001", LotNo = 12001, ChargeNo = 4501, Device = "CCS", RunningMode = "Production", Minimum = 2.0, Maximum = 3.0, Average = 2.5, Units = "bar" });
            await ctx.SaveChangesAsync();
        }

        using var scope2 = _sp.CreateScope();
        var report = scope2.ServiceProvider.GetRequiredService<IReportService>();
        var result = await report.GenerateAsync(BatchReportType.Production, "B001", default);

        result.Found.Should().BeTrue();
        result.Fields["CheckedBy"].Should().Be("op1");
        result.Fields["SummaryCount"].Should().Be(1);
    }

    public void Dispose() { _sp.Dispose(); _conn.Dispose(); }

    private sealed class NoopMetrics : IMetrics
    {
        public void IncReadings(long n) { }
        public void IncPersisted(long n) { }
        public void IncStoreForward(long n) { }
        public void IncDeadLetter(long n) { }
        public void RecordQueueDepth(int depth) { }
        public void RecordBatchLatency(double ms) { }
        public void SetDeviceStatus(string deviceId, DeviceStatus status) { }
    }
}
