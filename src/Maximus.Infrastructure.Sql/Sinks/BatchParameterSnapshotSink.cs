using Maximus.Configuration;
using Maximus.Core.Abstractions;
using Maximus.Core.Domain;
using Maximus.Infrastructure.Sql.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Collections.Concurrent;
using System.Data;
using System.Data.Common;

namespace Maximus.Infrastructure.Sql.Sinks;

/// <summary>
/// Config-free equivalent of the WinCC <c>DataDump</c> procedure: on the batch-start bit
/// (<c>EX_SV</c> 0→1) it writes a <c>Start_Value.</c> row per recipe parameter into
/// <c>EquipmentSettings</c>; on the batch-end bit (<c>EX_EV</c> 0→1) it writes an <c>End_Value.</c>
/// row. This is the report's "Recipe Parameters | START VALUE | END VALUE" source.
///
/// <para>Rows match the WinCC UA shape exactly:
/// <c>(DateAndTime, BatchName, ParameterID, Value, ValueType)</c>, where <c>ValueType</c> is
/// <c>'Start_Value.'</c> or <c>'End_Value.'</c> and <c>ParameterID</c> is looked up from the
/// <c>Parameters</c> table by name — mirroring the script's <c>getParameterID</c>. The parameter
/// value comes from the <c>&lt;ValueType&gt;&lt;ParameterName&gt;</c> tag
/// (e.g. <c>Start_Value.HFS_Speed_Setpoint_(RPM)</c>).</para>
///
/// A sink, not a mapping: the dump is a loop over ~100 parameters keyed by
/// (BatchName, ParameterID, ValueType) — a composite the generic tag-keyed upsert cannot address.
/// Raw SQL like the DynamicMappingSink; no EF entity required.
/// </summary>
public sealed class BatchParameterSnapshotSink : ITagDataSink, IReplayExcludedSink
{
    //private const string StartType = "Start_Value.";
    //private const string EndType = "End_Value.";
    //private const string StartBit = "EX_SV_Service";
    //private const string EndBit = "EX_EV_Service";
    //private const string BatchIdTag = "PLC_BATCH_NAME";
    //private const string BatchLot = "Lot_No";
    //private readonly IServiceScopeFactory _scopeFactory;
    //private readonly ILogger<BatchParameterSnapshotSink> _log;
    private readonly BatchSnapshotOptions _options;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<BatchParameterSnapshotSink> _log;

    public BatchParameterSnapshotSink(
        IServiceScopeFactory scopeFactory,
        IOptions<BatchSnapshotOptions> options,
        ILogger<BatchParameterSnapshotSink> log)
    {
        _scopeFactory = scopeFactory;
        _log = log;
        _options = options.Value;
    }
    private sealed class MachineState
    {
        public readonly ConcurrentDictionary<string, object?> Values = new(StringComparer.OrdinalIgnoreCase);
        public string? BatchName;
        public string? LotNo;
        public bool StartHigh;
        public bool EndHigh;
    }

    private readonly ConcurrentDictionary<string, MachineState> _state = new(StringComparer.OrdinalIgnoreCase);

    //public BatchParameterSnapshotSink(IServiceScopeFactory scopeFactory, ILogger<BatchParameterSnapshotSink> log)
    //{
    //    _scopeFactory = scopeFactory;
    //    _log = log;
    //}

    public string Name => "BatchParameterSnapshot";

    public async Task WriteBatchAsync(IReadOnlyList<TagReading> batch, CancellationToken ct)
    {
        foreach (var r in batch)
        {
            var st = _state.GetOrAdd(r.Machine, _ => new MachineState());
            var leaf = LeafName(r.TagName);

            if (leaf.StartsWith(_options.StartType, StringComparison.OrdinalIgnoreCase) ||
                leaf.StartsWith(_options.EndType, StringComparison.OrdinalIgnoreCase))
                st.Values[leaf] = r.Value;                       // cache Start_Value.* / End_Value.*
            else if (leaf.Equals(_options.BatchIdTag, StringComparison.OrdinalIgnoreCase))
                st.BatchName = r.Value?.ToString();
            else if (leaf.Equals(_options.LotNoTag, StringComparison.OrdinalIgnoreCase))
            {
            st.LotNo = r.Value?.ToString();
            }
            else if (leaf.Equals(_options.StartBit, StringComparison.OrdinalIgnoreCase))
            {
                bool now = ToBool(r.Value);
                if (now && !st.StartHigh)
                    await DataDumpAsync(r.Machine, st, _options.StartType, ct);

                st.StartHigh = now;
            }
            else if (leaf.Equals(_options.EndBit, StringComparison.OrdinalIgnoreCase))
            {
                bool now = ToBool(r.Value);
                if (now && !st.EndHigh)
                    await DataDumpAsync(r.Machine, st, _options.EndType, ct);

                st.EndHigh = now;
            }
        }
    }

    private async Task DataDumpAsync(string machine, MachineState st, string valueType, CancellationToken ct)
    {
        var batchName = st.BatchName;
        if (string.IsNullOrWhiteSpace(batchName))
        {
            _log.LogWarning("EquipmentSettings {Type} dump skipped for {Machine}: no batch name yet.", valueType, machine);
            return;
        }

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CcsDbContext>();
        var conn = db.Database.GetDbConnection();
        if (conn.State != ConnectionState.Open) await conn.OpenAsync(ct);
        using var tx = await conn.BeginTransactionAsync(ct);

        var parameters = await ReadParametersAsync(conn, tx, machine, ct); // (id, name) from Parameters
        var now = DateTimeOffset.UtcNow;
        int written = 0;

        foreach (var (pid, name) in parameters)
        {
            st.Values.TryGetValue(valueType + name, out var raw);     // e.g. "Start_Value.HFS_..."
            string value = raw?.ToString() ?? "0";                    // script defaults null -> 0
            await UpsertAsync(conn, tx, now, batchName!,st.LotNo, machine, pid, value, valueType, ct);
            written++;
        }

        await tx.CommitAsync(ct);
        _log.LogInformation("EquipmentSettings {Type} dump: {Count} parameters for {Machine} batch {Batch}.",
            valueType, written, machine, batchName);
    }

    private static async Task<List<(int Id, string Name)>> ReadParametersAsync(
        DbConnection conn, DbTransaction tx, string machine, CancellationToken ct)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT ParameterId, ParameterName FROM Parameters WHERE Machine = @m ORDER BY ParameterId";
        AddParam(cmd, "@m", machine);
        var list = new List<(int, string)>();
        using var rd = await cmd.ExecuteReaderAsync(ct);
        while (await rd.ReadAsync(ct)) list.Add((rd.GetInt32(0), rd.GetString(1)));
        return list;
    }

    private static async Task UpsertAsync(DbConnection conn, DbTransaction tx, DateTimeOffset dt,
        string batchName, string? lotNo, string machine, int pid, string value, string valueType, CancellationToken ct)
    {
        // MERGE keyed on (BatchName, ParameterID, ValueType) — idempotent if the bit re-fires.
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = @"
MERGE EquipmentSettings AS tgt
USING (SELECT @b AS BatchName, @p AS ParameterID, @vt AS ValueType) AS src
   ON tgt.BatchName = src.BatchName AND tgt.ParameterID = src.ParameterID AND tgt.ValueType = src.ValueType
WHEN MATCHED THEN UPDATE SET Value = @v, DateAndTime = @dt,LotNo = @lot
WHEN NOT MATCHED THEN
   INSERT (DateAndTime,Batch_ID, BatchName,LotNo, Machine, ParameterID, Value, ValueType, CreatedAtUtc, CreatedBy)
   VALUES (@dt,@b1, @b,@lot, @m, @p, @v, @vt, @dt, 'snapshot');";
        AddParam(cmd, "@dt", dt);
        AddParam(cmd, "@b1", batchName);
        AddParam(cmd, "@b", batchName);
        AddParam(cmd, "@lot", (object?)lotNo ?? DBNull.Value);
        AddParam(cmd, "@m", machine);
        AddParam(cmd, "@p", pid);
        AddParam(cmd, "@v", (object?)value ?? DBNull.Value);
        AddParam(cmd, "@vt", valueType);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static void AddParam(DbCommand cmd, string name, object value)
    {
        var p = cmd.CreateParameter();
        p.ParameterName = name;
        p.Value = value ?? DBNull.Value;
        cmd.Parameters.Add(p);
    }

    private static string LeafName(string tagName)
    {
        int dot = tagName.IndexOf('.');
        return dot >= 0 ? tagName[(dot + 1)..] : tagName;
    }

    private static bool ToBool(object? v) => v switch
    {
        bool b => b,
        null => false,
        _ => v.ToString() is "1" or "true" or "True"
    };
}
