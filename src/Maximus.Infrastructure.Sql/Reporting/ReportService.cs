using System.Data;
using Dapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Maximus.Core.Abstractions;
using Maximus.Core.Enums;
using Maximus.Infrastructure.Sql.Context;

namespace Maximus.Infrastructure.Sql.Reporting;

/// <summary>
/// Generates batch reports directly from SQL — no WinCC, no VBScript. Reads
/// BatchHistory (header + e-signature attribution) and aggregates BatchSummary
/// (per-device min/max/avg) into a flat field dictionary the report renderer or an
/// API can consume. Dapper is used for the read path so the queries are explicit
/// and provider-portable (parameterised, no string interpolation of values).
/// </summary>
public sealed class ReportService : IReportService
{
    private readonly IServiceScopeFactory _scopeFactory;
    public ReportService(IServiceScopeFactory scopeFactory) => _scopeFactory = scopeFactory;

    private static string RecipeTypeName(BatchReportType t) => t switch
    {
        BatchReportType.Production => "Production",
        BatchReportType.Cip => "CIP",
        BatchReportType.Sip => "SIP",
        BatchReportType.Drain => "Drain",
        _ => "Unknown"
    };

    public async Task<BatchReportResult> GenerateAsync(BatchReportType type, string batchId, CancellationToken ct)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<CcsDbContext>();
        IDbConnection conn = ctx.Database.GetDbConnection();

        var recipeType = RecipeTypeName(type);

        // Header: one BatchHistory row per batch+recipe type.
        const string headerSql = @"
            SELECT BatchId, RecipeType, RecipeName, StartTimeUtc, EndTimeUtc,
                   CheckedBy, ApprovedBy, LotNo, ChargeNo, ExecStatus, AlarmStatus
            FROM BatchHistory
            WHERE BatchId = @batchId AND RecipeType = @recipeType";

        var header = await conn.QueryFirstOrDefaultAsync(
            new CommandDefinition(headerSql, new { batchId, recipeType }, cancellationToken: ct));

        if (header is null)
            return new BatchReportResult(type, batchId, new Dictionary<string, object?>(), Found: false);

        var fields = new Dictionary<string, object?>
        {
            ["BatchId"] = header.BatchId,
            ["RecipeType"] = header.RecipeType,
            ["RecipeName"] = header.RecipeName,
            ["StartTime"] = header.StartTimeUtc,
            ["EndTime"] = header.EndTimeUtc,
            ["CheckedBy"] = header.CheckedBy,
            ["ApprovedBy"] = header.ApprovedBy,
            ["LotNo"] = header.LotNo,
            ["ChargeNo"] = header.ChargeNo,
            ["ExecStatus"] = header.ExecStatus,
            ["AlarmStatus"] = header.AlarmStatus
        };

        // Summary rows: per device+mode min/max/avg for the batch.
        const string summarySql = @"
            SELECT Device, RunningMode, LotNo, ChargeNo, Minimum, Maximum, Average, Units
            FROM BatchSummary
            WHERE BatchId = @batchId
            ORDER BY Device, RunningMode";

        var summaries = await conn.QueryAsync(
            new CommandDefinition(summarySql, new { batchId }, cancellationToken: ct));

        var summaryList = summaries.Select(s => (IDictionary<string, object?>)new Dictionary<string, object?>
        {
            ["Device"] = s.Device, ["Mode"] = s.RunningMode,
            ["LotNo"] = s.LotNo, ["ChargeNo"] = s.ChargeNo,
            ["Min"] = s.Minimum, ["Max"] = s.Maximum, ["Avg"] = s.Average, ["Units"] = s.Units
        }).ToList();

        fields["Summaries"] = summaryList;
        fields["SummaryCount"] = summaryList.Count;

        return new BatchReportResult(type, batchId, fields, Found: true);
    }
}
