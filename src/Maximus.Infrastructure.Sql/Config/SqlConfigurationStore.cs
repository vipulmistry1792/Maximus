//using Microsoft.EntityFrameworkCore;
//using Microsoft.Extensions.DependencyInjection;
//using Maximus.Configuration;
//using Maximus.Core.Abstractions;
//using Maximus.Core.Domain.Entities;
//using Maximus.Core.Enums;
//using Maximus.Infrastructure.Sql.Context;

//namespace Maximus.Infrastructure.Sql.Config;

///// <summary>
///// EF Core implementation of <see cref="IConfigurationStore"/>, plus a projection that
///// turns the database-backed configuration (ServerConfiguration + TagMaster +
///// TagConfiguration + LoggingConfiguration) into the same <see cref="CcsOptions"/> shape
///// the pipeline already consumes. That means the existing OpcConnectionManager, CSV logger
///// and pipeline need no changes — they keep reading CcsOptions, but the values now come
///// from what the operator saved in the Configuration UI.
///// </summary>
//public sealed class SqlConfigurationStore : IConfigurationStore
//{
//    private readonly IServiceScopeFactory _scopeFactory;
//    public SqlConfigurationStore(IServiceScopeFactory scopeFactory) => _scopeFactory = scopeFactory;

//    private async Task<T> WithCtx<T>(Func<CcsDbContext, Task<T>> work)
//    {
//        await using var scope = _scopeFactory.CreateAsyncScope();
//        var ctx = scope.ServiceProvider.GetRequiredService<CcsDbContext>();
//        return await work(ctx);
//    }

//    public Task<IReadOnlyList<ServerConfiguration>> GetServersAsync(CancellationToken ct) =>
//        WithCtx(async c => (IReadOnlyList<ServerConfiguration>)await c.ServerConfiguration.AsNoTracking().ToListAsync(ct));

//    public Task<IReadOnlyList<TagMaster>> GetTagsAsync(CancellationToken ct) =>
//        WithCtx(async c => (IReadOnlyList<TagMaster>)await c.TagMaster.AsNoTracking().ToListAsync(ct));

//    public Task<IReadOnlyList<TagConfiguration>> GetTagConfigsAsync(CancellationToken ct) =>
//        WithCtx(async c => (IReadOnlyList<TagConfiguration>)await c.TagConfiguration.AsNoTracking().ToListAsync(ct));

//    public Task<IReadOnlyList<AlarmConfiguration>> GetAlarmConfigsAsync(CancellationToken ct) =>
//        WithCtx(async c => (IReadOnlyList<AlarmConfiguration>)await c.AlarmConfiguration.AsNoTracking()
//            .Where(x => x.Enabled).ToListAsync(ct));

//    public Task<IReadOnlyList<TagWriteMapping>> GetWriteMappingsAsync(CancellationToken ct) =>
//        WithCtx(async c => (IReadOnlyList<TagWriteMapping>)await c.TagWriteMapping.AsNoTracking()
//            .Where(x => x.Enabled).ToListAsync(ct));

//    public Task<IReadOnlyList<MappingPostAction>> GetPostActionsAsync(CancellationToken ct) =>
//        WithCtx(async c => (IReadOnlyList<MappingPostAction>)await c.MappingPostAction.AsNoTracking()
//            .Where(x => x.Enabled).OrderBy(x => x.Order).ToListAsync(ct));

//    public Task<IReadOnlyList<WriteFailureAction>> GetWriteFailureActionsAsync(CancellationToken ct) =>
//        WithCtx(async c => (IReadOnlyList<WriteFailureAction>)await c.WriteFailureAction.AsNoTracking()
//            .Where(x => x.Enabled).ToListAsync(ct));

//    public Task<LoggingConfiguration?> GetActiveLoggingConfigAsync(CancellationToken ct) =>
//        WithCtx(async c => await c.LoggingConfiguration.AsNoTracking()
//            .FirstOrDefaultAsync(x => x.IsActive, ct));

//    /// <summary>Latest ModifiedAtUtc/CreatedAtUtc across all config tables — the hot-reload signal.</summary>
//    public Task<DateTimeOffset> GetLastChangedUtcAsync(CancellationToken ct) => WithCtx(async c =>
//    {
//        DateTimeOffset Max(params DateTimeOffset?[] v) =>
//            v.Where(x => x.HasValue).Select(x => x!.Value).DefaultIfEmpty(DateTimeOffset.MinValue).Max();

//        var s = await c.ServerConfiguration.MaxAsync(x => (DateTimeOffset?)(x.ModifiedAtUtc ?? x.CreatedAtUtc), ct);
//        var t = await c.TagConfiguration.MaxAsync(x => (DateTimeOffset?)x.CreatedAtUtc, ct);
//        var a = await c.AlarmConfiguration.MaxAsync(x => (DateTimeOffset?)(x.ModifiedAtUtc ?? x.CreatedAtUtc), ct);
//        var m = await c.TagWriteMapping.MaxAsync(x => (DateTimeOffset?)(x.ModifiedAtUtc ?? x.CreatedAtUtc), ct);
//        var l = await c.LoggingConfiguration.MaxAsync(x => (DateTimeOffset?)(x.ModifiedAtUtc ?? x.CreatedAtUtc), ct);

//        // WriteFailureAction was added after the first sites went live. On a database that has
//        // not yet had db/08_write_failure_actions.sql applied the table is missing, and letting
//        // that bubble up would stop the whole hot-reload watcher — so it is probed separately
//        // and a missing table simply contributes nothing to the change stamp.
//        DateTimeOffset? w = null;
//        try
//        {
//            w = await c.WriteFailureAction.MaxAsync(x => (DateTimeOffset?)(x.ModifiedAtUtc ?? x.CreatedAtUtc), ct);
//        }
//        catch { /* table not provisioned yet */ }

//        return Max(s, t, a, m, l, w);
//    });

//    /// <summary>
//    /// Projects the database configuration onto an CcsOptions instance (mutating the
//    /// OpcServers list, Csv and Pipeline sections). Anything not configured in the DB is
//    /// left as loaded from appsettings.json, so JSON remains a valid fallback.
//    /// </summary>
//    public async Task<CcsOptions> BuildOptionsAsync(CcsOptions baseOptions, CancellationToken ct)
//    {
//        var servers = await GetServersAsync(ct);
//        if (servers.Count == 0) return baseOptions;              // no DB config yet -> keep JSON

//        var tags = await GetTagsAsync(ct);
//        var tagCfgs = (await GetTagConfigsAsync(ct)).ToDictionary(x => x.TagKey, StringComparer.OrdinalIgnoreCase);

//        var opcServers = new List<OpcServerOptions>();
//        foreach (var s in servers.Where(x => x.Enabled))
//        {
//            var so = new OpcServerOptions
//            {
//                ServerId = s.ServerId,
//                Protocol = Enum.TryParse<OpcProtocol>(s.Protocol, true, out var p) ? p : OpcProtocol.Simulation,
//                EndpointUrl = s.EndpointUrl,
//                Username = s.Username,
//                Password = s.Password,
//                UseSecurity = s.UseSecurity,
//                Enabled = true,
//                ReconnectDelayMs = s.ReconnectDelayMs,
//                PollIntervalMs = s.PollIntervalMs
//            };

//            // Devices under this server, with their enabled tags.
//            foreach (var deviceGroup in tags.Where(t => t.Enabled).GroupBy(t => t.DeviceKey))
//            {
//                var dev = new DeviceOptions { DeviceId = deviceGroup.Key, Machine = deviceGroup.Key, Enabled = true };
//                foreach (var t in deviceGroup)
//                {
//                    tagCfgs.TryGetValue(t.TagKey, out var cfg);
//                    if (cfg is not null && !cfg.Enabled) continue;
//                    dev.Tags.Add(new TagOptions
//                    {
//                        TagName = t.Name,
//                        NodeId = t.NodeId,
//                        DataType = t.DataType,
//                        Units = t.Units,
//                        Enabled = true,
//                        Mode = cfg?.Mode ?? AcquisitionMode.Subscription,
//                        SamplingIntervalMs = cfg?.SamplingIntervalMs ?? 1000,
//                        PublishingIntervalMs = cfg?.PublishingIntervalMs ?? 1000,
//                        Deadband = cfg?.Deadband ?? 0,
//                        DeadbandPercent = cfg?.DeadbandPercent,
//                        QueueSize = cfg?.QueueSize ?? 10
//                    });
//                }
//                if (dev.Tags.Count > 0) so.Devices.Add(dev);
//            }
//            opcServers.Add(so);
//        }
//        baseOptions.OpcServers = opcServers;

//        // Logging / pipeline options from the active logging row.
//        var log = await GetActiveLoggingConfigAsync(ct);
//        if (log is not null)
//        {
//            baseOptions.Csv.Enabled = log.CsvEnabled;
//            baseOptions.Csv.Directory = log.CsvDirectory;
//            baseOptions.Csv.FilePattern = log.CsvFilePattern;
//            baseOptions.Csv.WriteHeader = log.CsvWriteHeader;

//            baseOptions.Pipeline.BatchSize = log.BatchSize;
//            baseOptions.Pipeline.BatchFlushIntervalMs = log.BatchFlushIntervalMs;
//            baseOptions.Pipeline.WriterParallelism = log.WriterParallelism;
//            baseOptions.Pipeline.StoreAndForward = log.StoreAndForward;
//        }
//        return baseOptions;
//    }
//}
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Maximus.Configuration;
using Maximus.Core.Abstractions;
using Maximus.Core.Domain.Entities;
using Maximus.Core.Enums;
using Maximus.Infrastructure.Sql.Context;

namespace Maximus.Infrastructure.Sql.Config;

/// <summary>
/// EF Core implementation of <see cref="IConfigurationStore"/>, plus a projection that
/// turns the database-backed configuration (ServerConfiguration + TagMaster +
/// TagConfiguration + LoggingConfiguration) into the same <see cref="CcsOptions"/> shape
/// the pipeline already consumes.
///
/// ============================================================================
///  REVISION 2026-07-23 — HOT-PATH CACHING
/// ============================================================================
/// <para><b>The write mappings and post-actions were re-queried from SQL Server on EVERY flush
/// batch.</b> <c>DynamicMappingSink.WriteBatchAsync</c> opens with
/// <c>await _config.GetWriteMappingsAsync(ct)</c> and <c>RunPostActionsAsync</c> calls
/// <c>GetPostActionsAsync</c> after every successful row. With BatchFlushIntervalMs = 2000 and
/// WriterParallelism = 2 that is a full <c>SELECT</c> of all 403 enabled TagWriteMapping rows
/// roughly once a second, plus a scoped DbContext and a pooled connection for each one, for the
/// entire life of the service.</para>
///
/// <para>Three consequences, all visible in the 22-07 log:</para>
/// <list type="number">
///   <item><description><b>Connection-pool pressure.</b> The 05:41 burst of
///   "An error occurred using the connection to database 'CCS'" is what a saturated pool plus a
///   brief server stall looks like from the client side.</description></item>
///   <item><description><b>A configuration read could fail the whole write.</b> The mapping query
///   runs before any trigger is evaluated, so a transient error there aborted
///   <c>WriteBatchAsync</c> for every row group in that batch, not just the one being
///   written.</description></item>
///   <item><description><b>Latency in the batch-close path.</b> Every millisecond spent
///   re-reading unchanged configuration is a millisecond between the PLC raising the trigger and
///   the handshake resetting it.</description></item>
/// </list>
///
/// <para>Both hot collections are now cached in memory and invalidated by
/// <see cref="Invalidate"/>, which <c>ConfigWatcherHostedService</c> already has the change stamp
/// to call. A short TTL is kept as a backstop so an operator edit applied directly in SQL still
/// takes effect without a restart.</para>
/// </summary>
public sealed class SqlConfigurationStore : IConfigurationStore
{
    private readonly IServiceScopeFactory _scopeFactory;

    /// <summary>Backstop TTL. The authoritative refresh is <see cref="Invalidate"/>.</summary>
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(30);

    private readonly SemaphoreSlim _mapGate = new(1, 1);
    private IReadOnlyList<TagWriteMapping>? _mapCache;
    private DateTimeOffset _mapCachedAt = DateTimeOffset.MinValue;

    private readonly SemaphoreSlim _actionGate = new(1, 1);
    private IReadOnlyList<MappingPostAction>? _actionCache;
    private DateTimeOffset _actionCachedAt = DateTimeOffset.MinValue;

    private readonly SemaphoreSlim _failGate = new(1, 1);
    private IReadOnlyList<WriteFailureAction>? _failCache;
    private DateTimeOffset _failCachedAt = DateTimeOffset.MinValue;

    public SqlConfigurationStore(IServiceScopeFactory scopeFactory) => _scopeFactory = scopeFactory;

    /// <summary>
    /// Drops the cached mappings, post-actions and failure actions. Call this whenever the
    /// ConfigUI change stamp moves; the next write picks the new configuration up immediately.
    /// </summary>
    public void Invalidate()
    {
        _mapCachedAt = DateTimeOffset.MinValue;
        _actionCachedAt = DateTimeOffset.MinValue;
        _failCachedAt = DateTimeOffset.MinValue;
    }

    private async Task<T> WithCtx<T>(Func<CcsDbContext, Task<T>> work)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<CcsDbContext>();
        return await work(ctx);
    }

    public Task<IReadOnlyList<ServerConfiguration>> GetServersAsync(CancellationToken ct) =>
        WithCtx(async c => (IReadOnlyList<ServerConfiguration>)await c.ServerConfiguration.AsNoTracking().ToListAsync(ct));

    public Task<IReadOnlyList<TagMaster>> GetTagsAsync(CancellationToken ct) =>
        WithCtx(async c => (IReadOnlyList<TagMaster>)await c.TagMaster.AsNoTracking().ToListAsync(ct));

    public Task<IReadOnlyList<TagConfiguration>> GetTagConfigsAsync(CancellationToken ct) =>
        WithCtx(async c => (IReadOnlyList<TagConfiguration>)await c.TagConfiguration.AsNoTracking().ToListAsync(ct));

    public Task<IReadOnlyList<AlarmConfiguration>> GetAlarmConfigsAsync(CancellationToken ct) =>
        WithCtx(async c => (IReadOnlyList<AlarmConfiguration>)await c.AlarmConfiguration.AsNoTracking()
            .Where(x => x.Enabled).ToListAsync(ct));

    /// <summary>Hot path — called once per flush batch. Cached.</summary>
    public async Task<IReadOnlyList<TagWriteMapping>> GetWriteMappingsAsync(CancellationToken ct)
    {
        var cached = _mapCache;
        if (cached is not null && DateTimeOffset.UtcNow - _mapCachedAt < CacheTtl) return cached;

        await _mapGate.WaitAsync(ct);
        try
        {
            cached = _mapCache;
            if (cached is not null && DateTimeOffset.UtcNow - _mapCachedAt < CacheTtl) return cached;

            var fresh = await WithCtx(async c => (IReadOnlyList<TagWriteMapping>)await c.TagWriteMapping
                .AsNoTracking().Where(x => x.Enabled).ToListAsync(ct));

            _mapCache = fresh;
            _mapCachedAt = DateTimeOffset.UtcNow;
            return fresh;
        }
        finally { _mapGate.Release(); }
    }

    /// <summary>Hot path — called after every successful mapped row. Cached.</summary>
    public async Task<IReadOnlyList<MappingPostAction>> GetPostActionsAsync(CancellationToken ct)
    {
        var cached = _actionCache;
        if (cached is not null && DateTimeOffset.UtcNow - _actionCachedAt < CacheTtl) return cached;

        await _actionGate.WaitAsync(ct);
        try
        {
            cached = _actionCache;
            if (cached is not null && DateTimeOffset.UtcNow - _actionCachedAt < CacheTtl) return cached;

            var fresh = await WithCtx(async c => (IReadOnlyList<MappingPostAction>)await c.MappingPostAction
                .AsNoTracking().Where(x => x.Enabled).OrderBy(x => x.Order).ToListAsync(ct));

            _actionCache = fresh;
            _actionCachedAt = DateTimeOffset.UtcNow;
            return fresh;
        }
        finally { _actionGate.Release(); }
    }

    /// <summary>Read on every write failure. Cached.</summary>
    public async Task<IReadOnlyList<WriteFailureAction>> GetWriteFailureActionsAsync(CancellationToken ct)
    {
        var cached = _failCache;
        if (cached is not null && DateTimeOffset.UtcNow - _failCachedAt < CacheTtl) return cached;

        await _failGate.WaitAsync(ct);
        try
        {
            cached = _failCache;
            if (cached is not null && DateTimeOffset.UtcNow - _failCachedAt < CacheTtl) return cached;

            var fresh = await WithCtx(async c => (IReadOnlyList<WriteFailureAction>)await c.WriteFailureAction
                .AsNoTracking().Where(x => x.Enabled).ToListAsync(ct));

            _failCache = fresh;
            _failCachedAt = DateTimeOffset.UtcNow;
            return fresh;
        }
        finally { _failGate.Release(); }
    }

    public Task<LoggingConfiguration?> GetActiveLoggingConfigAsync(CancellationToken ct) =>
        WithCtx(async c => await c.LoggingConfiguration.AsNoTracking()
            .FirstOrDefaultAsync(x => x.IsActive, ct));

    /// <summary>Latest ModifiedAtUtc/CreatedAtUtc across all config tables — the hot-reload signal.</summary>
    public Task<DateTimeOffset> GetLastChangedUtcAsync(CancellationToken ct) => WithCtx(async c =>
    {
        DateTimeOffset Max(params DateTimeOffset?[] v) =>
            v.Where(x => x.HasValue).Select(x => x!.Value).DefaultIfEmpty(DateTimeOffset.MinValue).Max();

        var s = await c.ServerConfiguration.MaxAsync(x => (DateTimeOffset?)(x.ModifiedAtUtc ?? x.CreatedAtUtc), ct);
        var t = await c.TagConfiguration.MaxAsync(x => (DateTimeOffset?)x.CreatedAtUtc, ct);
        var a = await c.AlarmConfiguration.MaxAsync(x => (DateTimeOffset?)(x.ModifiedAtUtc ?? x.CreatedAtUtc), ct);
        var m = await c.TagWriteMapping.MaxAsync(x => (DateTimeOffset?)(x.ModifiedAtUtc ?? x.CreatedAtUtc), ct);
        var l = await c.LoggingConfiguration.MaxAsync(x => (DateTimeOffset?)(x.ModifiedAtUtc ?? x.CreatedAtUtc), ct);

        // WriteFailureAction was added after the first sites went live. On a database that has
        // not yet had db/08_write_failure_actions.sql applied the table is missing, and letting
        // that bubble up would stop the whole hot-reload watcher.
        DateTimeOffset? w = null;
        try
        {
            w = await c.WriteFailureAction.MaxAsync(x => (DateTimeOffset?)(x.ModifiedAtUtc ?? x.CreatedAtUtc), ct);
        }
        catch { /* table not provisioned yet */ }

        return Max(s, t, a, m, l, w);
    });

    /// <summary>
    /// Projects the database configuration onto an CcsOptions instance (mutating the
    /// OpcServers list, Csv and Pipeline sections). Anything not configured in the DB is
    /// left as loaded from appsettings.json, so JSON remains a valid fallback.
    /// </summary>
    public async Task<CcsOptions> BuildOptionsAsync(CcsOptions baseOptions, CancellationToken ct)
    {
        var servers = await GetServersAsync(ct);
        if (servers.Count == 0) return baseOptions;              // no DB config yet -> keep JSON

        var tags = await GetTagsAsync(ct);
        var tagCfgs = (await GetTagConfigsAsync(ct)).ToDictionary(x => x.TagKey, StringComparer.OrdinalIgnoreCase);

        // DeviceKey -> owning ServerId, so each server only polls its own machine's devices.
        // A device with no DeviceMaster row is left unscoped and attaches to every server,
        // preserving the single-server / appsettings.json fallback behaviour.
        var deviceToServer = await WithCtx(c => c.DeviceMaster.AsNoTracking()
            .ToDictionaryAsync(d => d.DeviceKey, d => d.ServerId, StringComparer.OrdinalIgnoreCase, ct));

        var opcServers = new List<OpcServerOptions>();
        foreach (var s in servers.Where(x => x.Enabled))
        {
            var so = new OpcServerOptions
            {
                ServerId = s.ServerId,
                Protocol = Enum.TryParse<OpcProtocol>(s.Protocol, true, out var p) ? p : OpcProtocol.Simulation,
                EndpointUrl = s.EndpointUrl,
                Username = s.Username,
                Password = s.Password,
                UseSecurity = s.UseSecurity,
                Enabled = true,
                ReconnectDelayMs = s.ReconnectDelayMs,
                PollIntervalMs = s.PollIntervalMs
            };

            // Devices under this server, with their enabled tags.
            foreach (var deviceGroup in tags.Where(t => t.Enabled).GroupBy(t => t.DeviceKey))
            {
                // Skip devices that belong to a different server. Unmapped devices fall through.
                if (deviceToServer.TryGetValue(deviceGroup.Key, out var owner)
                    && !string.IsNullOrEmpty(owner)
                    && !string.Equals(owner, s.ServerId, StringComparison.OrdinalIgnoreCase))
                    continue;

                var dev = new DeviceOptions { DeviceId = deviceGroup.Key, Machine = deviceGroup.Key, Enabled = true };
                foreach (var t in deviceGroup)
                {
                    tagCfgs.TryGetValue(t.TagKey, out var cfg);
                    if (cfg is not null && cfg.Enabled == false) continue;
                    dev.Tags.Add(new TagOptions
                    {
                        TagName = t.Name,
                        NodeId = t.NodeId,
                        DataType = t.DataType,
                        Units = t.Units,
                        Enabled = true,
                        Mode = cfg?.Mode ?? AcquisitionMode.Subscription,
                        SamplingIntervalMs = cfg?.SamplingIntervalMs ?? 1000,
                        PublishingIntervalMs = cfg?.PublishingIntervalMs ?? 1000,
                        Deadband = cfg?.Deadband ?? 0,
                        DeadbandPercent = cfg?.DeadbandPercent,
                        QueueSize = cfg?.QueueSize ?? 10
                    });
                }
                if (dev.Tags.Count > 0) so.Devices.Add(dev);
            }
            opcServers.Add(so);
        }
        baseOptions.OpcServers = opcServers;

        // Logging / pipeline options from the active logging row.
        var log = await GetActiveLoggingConfigAsync(ct);
        if (log is not null)
        {
            baseOptions.Csv.Enabled = log.CsvEnabled;
            baseOptions.Csv.Directory = log.CsvDirectory;
            baseOptions.Csv.FilePattern = log.CsvFilePattern;
            baseOptions.Csv.WriteHeader = log.CsvWriteHeader;

            baseOptions.Pipeline.BatchSize = log.BatchSize;
            baseOptions.Pipeline.BatchFlushIntervalMs = log.BatchFlushIntervalMs;
            baseOptions.Pipeline.WriterParallelism = log.WriterParallelism;
            baseOptions.Pipeline.StoreAndForward = log.StoreAndForward;
        }
        return baseOptions;
    }
}
