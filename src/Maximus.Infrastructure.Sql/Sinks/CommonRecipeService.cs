
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Maximus.Application.Diagnostics;
using Maximus.Configuration;
using Maximus.Core.Abstractions;
using Maximus.Core.Domain;
using Maximus.Infrastructure.Sql.Context;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Maximus.Infrastructure.Sql.Sinks;

public sealed class CommonRecipeService : ITagDataSink, IReplayExcludedSink
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptionsMonitor<MultiMachineRecipeOptions> _options;
    private readonly IOptionsMonitor<RecipeDiagnosticsOptions> _diag;
    private readonly SqlLogger _sqlLog;
    private readonly ILogger<CommonRecipeService> _log;

    private static readonly TimeSpan SnapshotWaitTimeout =
        TimeSpan.FromSeconds(10);

    private sealed record CachedValue(
        object? Value,
        long Sequence,
        DateTimeOffset ReceivedUtc);

    private sealed class MachineState
    {
        public readonly ConcurrentDictionary<string, CachedValue> Values =
            new(StringComparer.OrdinalIgnoreCase);

        public string? BatchName;
        public string? LotNo;

        public bool StartHigh;
        public bool EndHigh;

        public bool StartDumpPending;
        public bool EndDumpPending;

        public long StartDumpRequestedSequence;
        public long EndDumpRequestedSequence;

        public DateTimeOffset? StartDumpRequestedUtc;
        public DateTimeOffset? EndDumpRequestedUtc;

        public string? StartCorrelationId;
        public string? EndCorrelationId;

        public long Sequence;

        // -------------------------------------------------------------------
        // FRESHNESS GATE — Sequence >= LastDumpSequence
        //
        // A cached value is considered fresh (usable in the CURRENT snapshot)
        // if it was received AFTER the previous successful dump on this
        // machine. This is the correct semantic for PLC recipe values:
        //
        //   - Values arrive in earlier OPC poll cycles than the trigger bit
        //     (OPC DA delivers item groups on their own timer). Comparing
        //     against `requestedSequence` (the trigger sequence) throws them
        //     ALL out because none were received in the same batch as the
        //     trigger — the snapshot ends up empty and silently commits
        //     nothing.
        //
        //   - Comparing against `LastDumpSequence` instead lets values
        //     cached at any time between the previous dump and the trigger
        //     count as fresh, which is exactly what "current PLC state at
        //     the moment of the trigger" means.
        //
        // On first dump for a machine LastDumpSequence == 0 so every cached
        // value passes.
        // -------------------------------------------------------------------
        public long LastStartDumpSequence;
        public long LastEndDumpSequence;

        public readonly SemaphoreSlim Gate =
            new(1, 1);

        public bool EverSawStartBitMatch;
        public bool EverSawEndBitMatch;

        public bool WarnedTriggerMisconfigured;

        public readonly HashSet<string> ObservedExLeaves =
            new(StringComparer.OrdinalIgnoreCase);
    }

    private readonly ConcurrentDictionary<string, MachineState> _machines =
        new(StringComparer.OrdinalIgnoreCase);

    public CommonRecipeService(
        IServiceScopeFactory scopeFactory,
        IOptionsMonitor<MultiMachineRecipeOptions> options,
        IOptionsMonitor<RecipeDiagnosticsOptions> diagnostics,
        SqlLogger sqlLog,
        ILogger<CommonRecipeService> log)
    {
        _scopeFactory = scopeFactory;
        _options = options;
        _diag = diagnostics;
        _sqlLog = sqlLog;
        _log = log;
    }

    public string Name => nameof(CommonRecipeService);

    // =========================================================================
    // MAIN ENTRY POINT
    // =========================================================================

    public async Task WriteBatchAsync(
        IReadOnlyList<TagReading> batch,
        CancellationToken ct)
    {
        if (batch is null || batch.Count == 0)
            return;

        var multiOpts = _options.CurrentValue;
        if (!multiOpts.Enabled)
            return;

        var groups = batch
            .Where(r => !string.IsNullOrWhiteSpace(r.Machine))
            .GroupBy(
                r => multiOpts.Canonicalize(r.Machine),
                StringComparer.OrdinalIgnoreCase);

        foreach (var machineGroup in groups)
        {
            ct.ThrowIfCancellationRequested();

            var machine = machineGroup.Key;

            if (string.IsNullOrWhiteSpace(machine))
                continue;

            var opts = multiOpts.For(machine);
            if (!opts.Enabled)
                continue;

            var st = _machines.GetOrAdd(
                machine,
                _ => new MachineState());

            await st.Gate.WaitAsync(ct);

            try
            {
                st.Sequence++;

                var sequence = st.Sequence;

                // =============================================================
                // STEP 1
                // Cache PLC values
                // =============================================================

                foreach (var r in machineGroup)
                {
                    var leaf = LeafName(r.TagName, opts);

                    if (string.IsNullOrWhiteSpace(leaf))
                        continue;

                    if (leaf.StartsWith(
                            "EX_",
                            StringComparison.OrdinalIgnoreCase))
                    {
                        st.ObservedExLeaves.Add(leaf);
                    }

                    if (leaf.StartsWith(
                            opts.StartType,
                            StringComparison.OrdinalIgnoreCase)
                        ||
                        leaf.StartsWith(
                            opts.EndType,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        st.Values[leaf] =
                            new CachedValue(
                                r.Value,
                                sequence,
                                DateTimeOffset.UtcNow);
                    }
                    else if (leaf.Equals(
                                 opts.BatchIdTag,
                                 StringComparison.OrdinalIgnoreCase))
                    {
                        st.BatchName =
                            NormalizeString(r.Value);
                    }
                    else if (leaf.Equals(
                                 opts.LotNoTag,
                                 StringComparison.OrdinalIgnoreCase))
                    {
                        st.LotNo =
                            NormalizeString(r.Value);
                    }
                }

                // =============================================================
                // STEP 2
                // Detect rising edges
                // =============================================================

                foreach (var r in machineGroup)
                {
                    var leaf = LeafName(r.TagName, opts);

                    //if (leaf.Equals(
                    //        opts.StartBit,
                    //        StringComparison.OrdinalIgnoreCase))
                    //{
                    //    st.EverSawStartBitMatch = true;

                    //    var now = ToBool(r.Value);

                    //    if (now && !st.StartHigh)
                    //    {
                    //        st.StartDumpPending = true;
                    //        st.StartDumpRequestedSequence = sequence;
                    //        st.StartDumpRequestedUtc =
                    //            DateTimeOffset.UtcNow;

                    //        st.StartCorrelationId =
                    //            RecipeCorrelation.NewId();

                    //        using var corr =
                    //            RecipeCorrelation.Begin(
                    //                _log,
                    //                st.StartCorrelationId);

                    //        _log.LogInformation(
                    //            "{Event} Machine={Machine} DeviceId={DeviceId} " +
                    //            "TriggerTag={Tag} TriggerValue={Value} " +
                    //            "SourceTimestamp={SourceTs} BatchId={Batch} " +
                    //            "LotNo={Lot} Sequence={Sequence} " +
                    //            "CachedValues={CacheCount}",
                    //            DiagnosticEvents.RecipeTriggerReceived,
                    //            machine,
                    //            r.Machine,
                    //            leaf,
                    //            r.Value,
                    //            r.SourceTimestamp,
                    //            st.BatchName ?? "-",
                    //            st.LotNo ?? "-",
                    //            sequence,
                    //            st.Values.Count);
                    //    }

                    //    st.StartHigh = now;
                    //}
                    if (leaf.Equals(opts.StartBit, StringComparison.OrdinalIgnoreCase))
                    {
                        var now = ToBool(r.Value);

                        // 0 -> 1 : start recipe trigger
                        if (now && !st.StartHigh)
                        {
                            st.StartDumpPending = true;
                            st.StartDumpRequestedSequence = sequence;
                            st.StartDumpRequestedUtc = DateTimeOffset.UtcNow;
                            st.StartCorrelationId = RecipeCorrelation.NewId();

                            //_log.LogInformation(
                            //    "RECIPE_START_TRIGGER Machine={Machine} Sequence={Sequence} Batch={Batch}",
                            //    machine,
                            //    sequence,
                            //    st.BatchName ?? "-");
                        }

                        // 1 -> 0 : cancel only if recipe is still pending
                        if (!now && st.StartHigh && st.StartDumpPending)
                        {
                            st.StartDumpPending = false;
                            st.StartDumpRequestedSequence = 0;

                            _log.LogWarning(
                                "RECIPE_START_CANCELLED Machine={Machine} Reason=TRIGGER_RESET",
                                machine);
                        }

                        st.StartHigh = now;
                    }
                    if (leaf.Equals(opts.EndBit, StringComparison.OrdinalIgnoreCase))
                    {
                        var now = ToBool(r.Value);

                        // 0 -> 1 : end recipe trigger
                        if (now && !st.EndHigh)
                        {
                            st.EndDumpPending = true;
                            st.EndDumpRequestedSequence = sequence;
                            st.EndDumpRequestedUtc = DateTimeOffset.UtcNow;
                            st.EndCorrelationId = RecipeCorrelation.NewId();

                            //_log.LogInformation(
                            //    "RECIPE_END_TRIGGER Machine={Machine} Sequence={Sequence} Batch={Batch}",
                            //    machine,
                            //    sequence,
                            //    st.BatchName ?? "-");
                        }

                        // 1 -> 0 : cancel only if recipe is still pending
                        if (!now && st.EndHigh && st.EndDumpPending)
                        {
                            st.EndDumpPending = false;
                            st.EndDumpRequestedSequence = 0;

                            _log.LogWarning(
                                "RECIPE_END_CANCELLED Machine={Machine} Reason=TRIGGER_RESET",
                                machine);
                        }

                        st.EndHigh = now;
                    }
                }

                MaybeWarnTriggerMisconfigured(
                    machine,
                    st,
                    opts);

                // =============================================================
                // STEP 3
                // Complete Start snapshot
                // =============================================================

                if (st.StartDumpPending)
                {
                    await TryCompletePendingDumpAsync(
                        machine,
                        st,
                        opts.StartType,
                        isStart: true,
                        opts,
                        ct);
                }

                // =============================================================
                // STEP 4
                // Complete End snapshot
                // =============================================================

                if (st.EndDumpPending)
                {
                    await TryCompletePendingDumpAsync(
                        machine,
                        st,
                        opts.EndType,
                        isStart: false,
                        opts,
                        ct);
                }
            }
            finally
            {
                st.Gate.Release();
            }
        }
    }

    // =========================================================================
    // TRIGGER DIAGNOSTICS
    // =========================================================================

    private void MaybeWarnTriggerMisconfigured(
        string machine,
        MachineState st,
        MachineRecipeOptions opts)
    {
        if (st.WarnedTriggerMisconfigured)
            return;

        if (st.EverSawStartBitMatch ||
            st.EverSawEndBitMatch)
            return;

        if (st.ObservedExLeaves.Count < 2)
            return;

        st.WarnedTriggerMisconfigured = true;

        _log.LogWarning(
            "{Event} Machine={Machine} ConfiguredStartBit={StartBit} " +
            "ConfiguredEndBit={EndBit} ObservedExLeaves={Observed}. " +
            "Recipe trigger may be misconfigured.",
            DiagnosticEvents.RecipeTriggerMisconfig,
            machine,
            opts.StartBit,
            opts.EndBit,
            string.Join(",", st.ObservedExLeaves));
    }

    // =========================================================================
    // SNAPSHOT COMPLETION
    // =========================================================================

    private async Task TryCompletePendingDumpAsync(
        string machine,
        MachineState st,
        string valueType,
        bool isStart,
        MachineRecipeOptions opts,
        CancellationToken ct)
    {
        var pending =
            isStart
                ? st.StartDumpPending
                : st.EndDumpPending;

        if (!pending)
            return;

        var requestedSequence =
            isStart
                ? st.StartDumpRequestedSequence
                : st.EndDumpRequestedSequence;

        var requestedUtc =
            isStart
                ? st.StartDumpRequestedUtc
                : st.EndDumpRequestedUtc;

        var correlationId =
            isStart
                ? st.StartCorrelationId
                : st.EndCorrelationId;

        correlationId ??=
            RecipeCorrelation.NewId();

        using var corr =
            RecipeCorrelation.Begin(
                _log,
                correlationId);

        if (string.IsNullOrWhiteSpace(st.BatchName))
        {
            LogPending(
                machine,
                valueType,
                "waiting for BatchIdTag",
                st,
                requestedUtc);

            return;
        }

        // =============================================================
        // LOAD PARAMETERS
        // =============================================================

        List<(int Id, string Name)> parameters;

        try
        {
            parameters =
                await ReadParametersAsync(
                    machine,
                    correlationId,
                    ct);
        }
        catch (Exception ex)
        {
            _log.LogError(
                ex,
                "{Event} Machine={Machine} Reason=SQL_LOOKUP_FAILED",
                DiagnosticEvents.ParameterNotFound,
                machine);

            return;
        }

        if (parameters.Count == 0)
        {
            _log.LogWarning(
                "{Event} Machine={Machine} Reason=NO_PARAMETERS",
                DiagnosticEvents.ParameterNotFound,
                machine);

            return;
        }

        // =============================================================
        // ROBUST PARAMETER → PLC CACHE MATCHING
        // =============================================================

        var missing =
            new List<(int Id, string Name, string ExpectedKey)>();

        var matched =
            new List<(
                int Id,
                string Name,
                string CacheKey,
                CachedValue Cached)>();

        var lastDumpSequence =
            isStart
                ? st.LastStartDumpSequence
                : st.LastEndDumpSequence;

        foreach (var (id, name) in parameters)
        {
            var result =
                FindCachedValue(
                    st.Values,
                    valueType,
                    name,
                    opts);

            if (result is null)
            {
                missing.Add(
                    (
                        id,
                        name,
                        BuildPrimaryCacheKey(
                            valueType,
                            name,
                            opts)
                    ));

                continue;
            }

            var (cacheKey, cached) = result.Value;

            // -------------------------------------------------------------
            // FRESHNESS GATE — see MachineState.LastStartDumpSequence
            // header comment. A value is fresh if it was received AFTER
            // the previous successful dump on this machine (or, on the
            // very first dump, at any time — LastDumpSequence == 0).
            // -------------------------------------------------------------
            if (cached.Sequence <= lastDumpSequence)
            {
                missing.Add(
                    (
                        id,
                        name,
                        cacheKey
                    ));

                continue;
            }

            matched.Add(
                (
                    id,
                    name,
                    cacheKey,
                    cached
                ));
        }

        // =============================================================
        // CACHE STATUS
        // =============================================================

        _log.LogInformation(
            "{Event} Machine={Machine} ValueType={ValueType} " +
            "CachedTagCount={CachedTagCount} " +
            "ExpectedParameterCount={Expected} " +
            "MatchedCount={Matched} MissingCount={Missing} " +
            "Sequence={Sequence} Batch={Batch}",
            DiagnosticEvents.RecipeCacheStatus,
            machine,
            valueType,
            st.Values.Count,
            parameters.Count,
            matched.Count,
            missing.Count,
            requestedSequence,
            st.BatchName);

        // =============================================================
        // MISSING VALUES
        // =============================================================

        //if (missing.Count > 0)
        //{
        //    LogPending(
        //        machine,
        //        valueType,
        //        $"{matched.Count}/{parameters.Count} values matched",
        //        st,
        //        requestedUtc);

        //    foreach (var item in missing.Take(20))
        //    {
        //        _log.LogWarning(
        //            "{Event} Machine={Machine} " +
        //            "ParameterId={ParameterId} " +
        //            "ParameterName={ParameterName} " +
        //            "ExpectedTagKey={ExpectedKey} " +
        //            "BatchId={BatchId} LotNo={LotNo}",
        //            DiagnosticEvents.PlcValueMissing,
        //            machine,
        //            item.Id,
        //            item.Name,
        //            item.ExpectedKey,
        //            st.BatchName ?? "-",
        //            st.LotNo ?? "-");
        //    }

        //    if (requestedUtc.HasValue &&
        //        DateTimeOffset.UtcNow - requestedUtc.Value >
        //        SnapshotWaitTimeout)
        //    {
        //        _log.LogWarning(
        //            "[CommonRecipeService] {Machine} {Type} " +
        //            "snapshot pending for {Age:F1}s. " +
        //            "{Matched}/{Expected} matched. " +
        //            "No partial EquipmentSettings write.",
        //            machine,
        //            valueType,
        //            (DateTimeOffset.UtcNow -
        //             requestedUtc.Value).TotalSeconds,
        //            matched.Count,
        //            parameters.Count);
        //    }

        //    return;
        //}
        // =============================================================
        // MISSING VALUES — keep pending, retry on next batch
        //
        // Do NOT write partial snapshots and do NOT clear the pending
        // flag when values are missing. On the very first poll after
        // the trigger, most values may still be arriving; keeping the
        // snapshot pending lets the next WriteBatchAsync iteration
        // reach STEP 3/4 again and finish it once the outstanding
        // cache entries land.
        //
        // (Prior behaviour was to log a warning, call DumpAsync with
        //  matched.Count == 0, commit an empty transaction and CLEAR
        //  the pending flag — which silently lost the snapshot.)
        // =============================================================
        if (missing.Count > 0)
        {
            LogPending(
                machine,
                valueType,
                $"{matched.Count}/{parameters.Count} values matched — waiting for the rest",
                st,
                requestedUtc);

            foreach (var item in missing.Take(20))
            {
                _log.LogDebug(
                    "{Event} Machine={Machine} " +
                    "ParameterId={ParameterId} " +
                    "ParameterName={ParameterName} " +
                    "ExpectedTagKey={ExpectedKey} " +
                    "BatchId={BatchId} LotNo={LotNo}",
                    DiagnosticEvents.PlcValueMissing,
                    machine,
                    item.Id,
                    item.Name,
                    item.ExpectedKey,
                    st.BatchName ?? "-",
                    st.LotNo ?? "-");
            }

            if (requestedUtc.HasValue &&
                DateTimeOffset.UtcNow - requestedUtc.Value >
                SnapshotWaitTimeout)
            {
                _log.LogWarning(
                    "[CommonRecipeService] {Machine} {Type} " +
                    "snapshot pending for {Age:F1}s. " +
                    "{Matched}/{Expected} matched. " +
                    "No partial EquipmentSettings write.",
                    machine,
                    valueType,
                    (DateTimeOffset.UtcNow -
                     requestedUtc.Value).TotalSeconds,
                    matched.Count,
                    parameters.Count);
            }

            return;
        }

        // =============================================================
        // COMPLETE
        // =============================================================

        _log.LogInformation(
            "[CommonRecipeService] {Machine} {Type} " +
            "snapshot COMPLETE. {Count} parameters matched. " +
            "Writing EquipmentSettings for Batch={Batch}.",
            machine,
            valueType,
            matched.Count,
            st.BatchName);

        var snapshot =
            new Dictionary<string, CachedValue>(
                StringComparer.OrdinalIgnoreCase);

        foreach (var item in matched)
        {
            snapshot[item.CacheKey] =
                item.Cached;
        }

        var ok =
            await DumpAsync(
                machine,
                st.BatchName!,
                st.LotNo,
                valueType,
                snapshot,
                matched,
                requestedSequence,
                lastDumpSequence,
                correlationId,
                _diag.CurrentValue.RecipePerParameterDiagnostics,
                ct);

        if (!ok)
            return;

        if (isStart)
        {
            // Advance the freshness gate — subsequent snapshots must be
            // populated from cached values received AFTER this dump.
            st.LastStartDumpSequence = requestedSequence;

            st.StartDumpPending = false;
            st.StartDumpRequestedSequence = 0;
            st.StartDumpRequestedUtc = null;
            st.StartCorrelationId = null;
        }
        else
        {
            st.LastEndDumpSequence = requestedSequence;

            st.EndDumpPending = false;
            st.EndDumpRequestedSequence = 0;
            st.EndDumpRequestedUtc = null;
            st.EndCorrelationId = null;
        }

        _log.LogInformation(
            "[CommonRecipeService] {Machine} {Type} " +
            "snapshot COMMITTED. Batch={Batch}.",
            machine,
            valueType,
            st.BatchName);
    }

    // =========================================================================
    // PARAMETER → CACHE MATCHING
    // =========================================================================

    private static (
        string CacheKey,
        CachedValue Cached
    )? FindCachedValue(
        IReadOnlyDictionary<string, CachedValue> cache,
        string valueType,
        string parameterName,
        MachineRecipeOptions opts)
    {
        if (string.IsNullOrWhiteSpace(parameterName))
            return null;

        var candidates =
            BuildCandidateKeys(
                valueType,
                parameterName,
                opts);

        // -------------------------------------------------------------
        // 1. Exact case-insensitive match
        // -------------------------------------------------------------

        foreach (var candidate in candidates)
        {
            if (cache.TryGetValue(
                    candidate,
                    out var exact))
            {
                return (candidate, exact);
            }
        }

        // -------------------------------------------------------------
        // 2. Normalized match
        // -------------------------------------------------------------

        var normalizedCandidates =
            candidates
                .Select(NormalizeCacheKey)
                .Where(x => x.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var pair in cache)
        {
            var normalizedCacheKey =
                NormalizeCacheKey(pair.Key);

            if (normalizedCandidates.Contains(
                    normalizedCacheKey))
            {
                return (pair.Key, pair.Value);
            }
        }

        // -------------------------------------------------------------
        // 3. Parameter name itself may contain DeviceId prefix
        // -------------------------------------------------------------

        var stripped =
            StripDevicePrefix(
                parameterName,
                opts);

        if (!string.Equals(
                stripped,
                parameterName,
                StringComparison.OrdinalIgnoreCase))
        {
            var strippedCandidates =
                BuildCandidateKeys(
                    valueType,
                    stripped,
                    opts);

            foreach (var candidate in strippedCandidates)
            {
                if (cache.TryGetValue(
                        candidate,
                        out var cached))
                {
                    return (candidate, cached);
                }
            }
        }

        return null;
    }

    private static IReadOnlyList<string> BuildCandidateKeys(
        string valueType,
        string parameterName,
        MachineRecipeOptions opts)
    {
        var name =
            parameterName
                .Trim()
                .Trim('"')
                .Trim();

        var leaf =
            StripDevicePrefix(
                name,
                opts);

        var result =
            new List<string>();

        // ParameterName already contains Start_Value./End_Value.
        if (leaf.StartsWith(
                valueType,
                StringComparison.OrdinalIgnoreCase))
        {
            result.Add(leaf);
        }
        else
        {
            // Normal DB format:
            // ParameterName = SomeParameter
            // Cache key = Start_Value.SomeParameter

            result.Add(valueType + leaf);

            // Some installations store the full tag.
            result.Add(leaf);
        }

        // Keep original too, as a fallback.
        if (!result.Contains(
                name,
                StringComparer.OrdinalIgnoreCase))
        {
            result.Add(name);
        }

        return result
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static string BuildPrimaryCacheKey(
        string valueType,
        string parameterName,
        MachineRecipeOptions opts)
    {
        var name =
            StripDevicePrefix(
                parameterName,
                opts);

        if (name.StartsWith(
                valueType,
                StringComparison.OrdinalIgnoreCase))
        {
            return name;
        }

        return valueType + name;
    }

    // =========================================================================
    // SQL DUMP
    // =========================================================================

    private async Task<bool> DumpAsync(
        string machine,
        string batchName,
        string? lotNo,
        string valueType,
        IReadOnlyDictionary<string, CachedValue> values,
        IReadOnlyList<(
            int Id,
            string Name,
            string CacheKey,
            CachedValue Cached)> matched,
        long requestedSequence,
        long lastDumpSequence,
        string correlationId,
        bool logPerParameter,
        CancellationToken ct)
    {
        using var scope =
            _scopeFactory.CreateScope();

        var db =
            scope.ServiceProvider
                .GetRequiredService<CcsDbContext>();

        var conn =
            db.Database.GetDbConnection();

        if (conn.State != ConnectionState.Open)
            await conn.OpenAsync(ct);

        await using var tx =
            await conn.BeginTransactionAsync(
                IsolationLevel.ReadCommitted,
                ct);

        try
        {
            // ---------------------------------------------------------
            // Defensive validation
            // ---------------------------------------------------------

            foreach (var item in matched)
            {
                // The trigger sequence is NOT the freshness boundary.
                // OPC values can arrive in earlier poll batches than the
                // trigger bit. A value is valid if it arrived after the
                // previous successful dump.
                if (item.Cached.Sequence <= lastDumpSequence)
                {
                    _log.LogWarning(
                        "[CommonRecipeService] {Machine} {Type} " +
                        "value became stale before SQL write. " +
                        "Parameter={ParameterName} CachedSequence={CachedSequence} " +
                        "LastDumpSequence={LastDumpSequence}. Rollback.",
                        machine,
                        valueType,
                        item.Name,
                        item.Cached.Sequence,
                        lastDumpSequence);

                    await tx.RollbackAsync(ct);
                    return false;
                }
            }

            var now =
                DateTimeOffset.UtcNow;

            var written = 0;

            // ---------------------------------------------------------
            // ONE TRANSACTION FOR ALL PARAMETERS
            // ---------------------------------------------------------

            foreach (var item in matched)
            {
                var value =
                    item.Cached.Value?.ToString();

                _log.LogInformation(
                    "{Event} Machine={Machine} " +
                    "ParameterId={ParameterId} " +
                    "ParameterName={ParameterName} " +
                    "Value={Value} NumericValue={Numeric} " +
                    "BatchId={BatchId} LotNo={LotNo} " +
                    "ValueType={ValueType}",
                    DiagnosticEvents.EquipmentSettingsStart,
                    machine,
                    item.Id,
                    item.Name,
                    value ?? "NULL",
                    AsNumeric(item.Cached.Value),
                    batchName,
                    lotNo ?? "-",
                    valueType);

                if (logPerParameter)
                {
                    _log.LogInformation(
                        "{Event} Machine={Machine} " +
                        "ParameterId={ParameterId} " +
                        "ParameterName={ParameterName} " +
                        "PlcTag={PlcTag} PlcValue={Value} " +
                        "ValueClrType={Type} BatchId={BatchId} " +
                        "LotNo={LotNo}",
                        DiagnosticEvents.PlcValueFound,
                        machine,
                        item.Id,
                        item.Name,
                        item.CacheKey,
                        value ?? "NULL",
                        item.Cached.Value?.GetType().Name ?? "null",
                        batchName,
                        lotNo ?? "-");
                }

                try
                {
                    await UpsertParameterAsync(
                        conn,
                        tx,
                        now,
                        batchName,
                        lotNo,
                        machine,
                        item.Id,
                        item.Name,
                        value,
                        valueType,
                        correlationId,
                        ct);

                    _log.LogInformation(
                        "{Event} Machine={Machine} " +
                        "ParameterId={ParameterId} " +
                        "ParameterName={ParameterName} " +
                        "BatchId={BatchId} LotNo={LotNo} " +
                        "ValueType={ValueType}",
                        DiagnosticEvents.EquipmentSettingsSuccess,
                        machine,
                        item.Id,
                        item.Name,
                        batchName,
                        lotNo ?? "-",
                        valueType);

                    written++;
                }
                catch (Exception ex)
                {
                    _log.LogError(
                        ex,
                        "{Event} Machine={Machine} " +
                        "ParameterId={ParameterId} " +
                        "ParameterName={ParameterName} " +
                        "BatchId={BatchId} LotNo={LotNo} " +
                        "ValueType={ValueType}",
                        DiagnosticEvents.EquipmentSettingsFailure,
                        machine,
                        item.Id,
                        item.Name,
                        batchName,
                        lotNo ?? "-",
                        valueType);

                    throw;
                }
            }

            await tx.CommitAsync(ct);

            _log.LogInformation(
                "[CommonRecipeService] {Machine} {Type} " +
                "dump COMPLETE. {Count} parameters committed. " +
                "Batch='{Batch}', Lot='{Lot}'.",
                machine,
                valueType,
                written,
                batchName,
                lotNo ?? "-");

            return true;
        }
        catch (Exception ex)
        {
            _log.LogError(
                ex,
                "[CommonRecipeService] {Machine} {Type} " +
                "dump FAILED for batch '{Batch}'. " +
                "Transaction rolled back.",
                machine,
                valueType,
                batchName);

            try
            {
                await tx.RollbackAsync(ct);
            }
            catch
            {
                // Best effort.
            }

            return false;
        }
    }

    // =========================================================================
    // READ PARAMETERS
    // =========================================================================

    private async Task<List<(int Id, string Name)>>
        ReadParametersAsync(
            string canonicalMachine,
            string correlationId,
            CancellationToken ct)
    {
        await using var scope =
            _scopeFactory.CreateAsyncScope();

        var db =
            scope.ServiceProvider
                .GetRequiredService<CcsDbContext>();

        var conn =
            db.Database.GetDbConnection();

        if (conn.State != ConnectionState.Open)
            await conn.OpenAsync(ct);

        // OPC/TagMaster can use a device identity such as CCS720_S7,
        // while Parameters.Machine may use the logical machine CCS720.
        // Try the exact machine first, then the logical alias.
        var candidates =
            BuildParameterMachineCandidates(canonicalMachine);

        const string sql =
            """
            SELECT ParameterId, ParameterName
            FROM Parameters
            WHERE Machine = @m
            ORDER BY ParameterId
            """;

        foreach (var parameterMachine in candidates)
        {
            var sqlParameters =
                new Dictionary<string, object?>
                {
                    ["@m"] = parameterMachine
                };

            using var timed =
                _sqlLog.Begin(
                    operation: "Parameters.SelectByMachine",
                    table: "Parameters",
                    opType: "SELECT",
                    sqlStatement: sql,
                    parameters: sqlParameters,
                    correlationId: correlationId);

            var list =
                new List<(int Id, string Name)>();

            try
            {
                await using var cmd =
                    conn.CreateCommand();

                cmd.CommandText = sql;

                AddParam(
                    cmd,
                    "@m",
                    parameterMachine);

                await using var reader =
                    await cmd.ExecuteReaderAsync(ct);

                while (await reader.ReadAsync(ct))
                {
                    list.Add(
                        (
                            reader.GetInt32(0),
                            reader.GetString(1)
                        ));
                }

                timed.Complete();

                if (list.Count > 0)
                {
                    if (!string.Equals(
                            parameterMachine,
                            canonicalMachine,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        _log.LogInformation(
                            "[CommonRecipeService] Parameter machine fallback " +
                            "matched. RuntimeMachine={RuntimeMachine} " +
                            "ParameterMachine={ParameterMachine} " +
                            "ParameterCount={ParameterCount}.",
                            canonicalMachine,
                            parameterMachine,
                            list.Count);
                    }

                    return list;
                }
            }
            catch (Exception ex)
            {
                timed.Fail(ex);
                throw;
            }
        }

        _log.LogWarning(
            "[CommonRecipeService] No Parameters configured for machine " +
            "'{Machine}'. Tried: {Candidates}.",
            canonicalMachine,
            string.Join(", ", candidates));

        return new List<(int Id, string Name)>();
    }

    private static IReadOnlyList<string> BuildParameterMachineCandidates(
        string machine)
    {
        if (string.IsNullOrWhiteSpace(machine))
            return Array.Empty<string>();

        var result =
            new List<string>
            {
                machine.Trim()
            };

        // The supplied database uses CCS720 in Parameters while the
        // OPC device/tag identity is CCS720_S7.
        if (machine.EndsWith(
                "_S7",
                StringComparison.OrdinalIgnoreCase))
        {
            var logicalMachine =
                machine[..^3].TrimEnd('_', '-', ' ');

            if (!string.IsNullOrWhiteSpace(logicalMachine) &&
                !result.Contains(
                    logicalMachine,
                    StringComparer.OrdinalIgnoreCase))
            {
                result.Add(logicalMachine);
            }
        }

        return result;
    }

    // =========================================================================
    // EQUIPMENT SETTINGS MERGE
    // =========================================================================

    private async Task UpsertParameterAsync(
        DbConnection conn,
        DbTransaction tx,
        DateTimeOffset dt,
        string batchName,
        string? lotNo,
        string machine,
        int pid,
        string? parameterName,
        string? value,
        string valueType,
        string correlationId,
        CancellationToken ct)
    {
        const string sql =
            """
            MERGE EquipmentSettings AS tgt
            USING
            (
                SELECT
                    @m  AS Machine,
                    @b  AS BatchId,
                    @p  AS ParameterId,
                    @pn AS ParameterName,
                    @vt AS ValueType
            ) AS src
            ON  tgt.Machine      = src.Machine
            AND tgt.BatchId      = src.BatchId
            AND tgt.ParameterId  = src.ParameterId
            AND tgt.ValueType    = src.ValueType

            WHEN MATCHED THEN
                UPDATE SET
                    ParameterName = src.ParameterName,
                    Value         = @v,
                    UpdatedUtc    = @dt,
                    LotNo         = @lot

            WHEN NOT MATCHED THEN
                INSERT
                (
                    BatchId,
                    LotNo,
                    Machine,
                    ParameterId,
                    ParameterName,
                    Value,
                    ValueType,
                    CreatedAtUtc,
                    CreatedBy
                )
                VALUES
                (
                    @b,
                    @lot,
                    @m,
                    @p,
                    @pn,
                    @v,
                    @vt,
                    @dt,
                    'CommonRecipeService'
                );
            """;

        var parameters =
            new Dictionary<string, object?>
            {
                ["@m"] = machine,
                ["@b"] = batchName,
                ["@p"] = pid,
                ["@pn"] = parameterName ?? "NULL",
                ["@vt"] = valueType,
                ["@v"] = value ?? "NULL",
                ["@lot"] = lotNo ?? "NULL",
                ["@dt"] = dt
            };

        using var timed =
            _sqlLog.Begin(
                operation: "EquipmentSettings.Merge",
                table: "EquipmentSettings",
                opType: "MERGE",
                sqlStatement:
                    _diag.CurrentValue.SqlStatementDiagnostics
                        ? sql
                        : null,
                parameters: parameters,
                correlationId: correlationId);

        try
        {
            await using var cmd =
                conn.CreateCommand();

            cmd.Transaction = tx;
            cmd.CommandText = sql;

            AddParam(cmd, "@dt", dt);
            AddParam(cmd, "@b", batchName);
            AddParam(
                cmd,
                "@lot",
                (object?)lotNo ?? DBNull.Value);
            AddParam(cmd, "@m", machine);
            AddParam(cmd, "@p", pid);
            AddParam(
                cmd,
                "@pn",
                (object?)parameterName ?? DBNull.Value);
            AddParam(
                cmd,
                "@v",
                (object?)value ?? DBNull.Value);
            AddParam(cmd, "@vt", valueType);

            await cmd.ExecuteNonQueryAsync(ct);

            timed.Complete();
        }
        catch (Exception ex)
        {
            timed.Fail(ex);
            throw;
        }
    }

    // =========================================================================
    // TAG NAME HANDLING
    // =========================================================================

    private static string LeafName(
        string? tagName,
        MachineRecipeOptions opts)
    {
        if (string.IsNullOrWhiteSpace(tagName))
            return string.Empty;

        var value =
            tagName
                .Trim()
                .Trim('"')
                .Trim();

        // Current OPC configuration already gives leaf names.
        if (value.StartsWith(
                opts.StartType,
                StringComparison.OrdinalIgnoreCase)
            ||
            value.StartsWith(
                opts.EndType,
                StringComparison.OrdinalIgnoreCase)
            ||
            value.Equals(
                opts.StartBit,
                StringComparison.OrdinalIgnoreCase)
            ||
            value.Equals(
                opts.EndBit,
                StringComparison.OrdinalIgnoreCase)
            ||
            value.Equals(
                opts.BatchIdTag,
                StringComparison.OrdinalIgnoreCase)
            ||
            value.Equals(
                opts.LotNoTag,
                StringComparison.OrdinalIgnoreCase))
        {
            return value;
        }

        // Legacy:
        // CCS720_S7.Start_Value.SomeParameter
        //
        // becomes:
        // Start_Value.SomeParameter
        return StripDevicePrefix(
            value,
            opts);
    }

    private static string StripDevicePrefix(
        string value,
        MachineRecipeOptions opts)
    {
        value =
            value
                .Trim()
                .Trim('"')
                .Trim();

        if (value.StartsWith(
                opts.StartType,
                StringComparison.OrdinalIgnoreCase)
            ||
            value.StartsWith(
                opts.EndType,
                StringComparison.OrdinalIgnoreCase)
            ||
            value.StartsWith(
                "EX_",
                StringComparison.OrdinalIgnoreCase))
        {
            return value;
        }

        var dot =
            value.IndexOf('.');

        if (dot < 0)
            return value;

        return value[(dot + 1)..];
    }

    // =========================================================================
    // NORMALIZATION
    // =========================================================================

    private static string NormalizeCacheKey(
        string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return string.Empty;

        var value =
            key
                .Trim()
                .Trim('"')
                .Trim();

        // Normalize repeated whitespace only.
        value =
            string.Join(
                " ",
                value
                    .Split(
                        (char[])null!,
                        StringSplitOptions.RemoveEmptyEntries));

        return value;
    }

    private static string? NormalizeString(
        object? value)
    {
        if (value is null)
            return null;

        var s =
            value.ToString()?.Trim();

        return string.IsNullOrWhiteSpace(s)
            ? null
            : s;
    }

    private static bool ToBool(
        object? value)
    {
        return value switch
        {
            bool b => b,

            byte b => b != 0,
            short s => s != 0,
            int i => i != 0,
            long l => l != 0,

            null => false,

            _ =>
                bool.TryParse(
                    value.ToString(),
                    out var parsed)
                    && parsed
                ||
                value.ToString() == "1"
        };
    }

    private static object AsNumeric(
        object? value)
    {
        if (value is null)
            return "NULL";

        if (value is IConvertible)
        {
            try
            {
                return Convert.ToDouble(
                    value,
                    CultureInfo.InvariantCulture);
            }
            catch
            {
                return "-";
            }
        }

        return "-";
    }

    private static void AddParam(
        DbCommand cmd,
        string name,
        object value)
    {
        var p =
            cmd.CreateParameter();

        p.ParameterName = name;
        p.Value =
            value ?? DBNull.Value;

        cmd.Parameters.Add(p);
    }

    // =========================================================================
    // PENDING DIAGNOSTICS
    // =========================================================================

    private void LogPending(
        string machine,
        string valueType,
        string reason,
        MachineState st,
        DateTimeOffset? requestedUtc)
    {
        var ageSeconds =
            requestedUtc.HasValue
                ? (
                    DateTimeOffset.UtcNow -
                    requestedUtc.Value
                  ).TotalSeconds
                : 0;

        _log.LogDebug(
            "[CommonRecipeService] {Machine} {Type} " +
            "snapshot pending. Reason={Reason}, " +
            "Age={AgeSeconds:F1}s, CacheCount={CacheCount}.",
            machine,
            valueType,
            reason,
            ageSeconds,
            st.Values.Count);
    }
}