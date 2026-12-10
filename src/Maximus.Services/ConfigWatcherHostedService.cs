using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Maximus.Configuration;
using Maximus.Core.Abstractions;
using Maximus.Infrastructure.Opc;
using Maximus.Infrastructure.Sql.Config;
using Maximus.Infrastructure.Sql.Provisioning;
using Maximus.Licensing;

namespace Maximus.Services;

/// <summary>
/// Bridges the Configuration MVC app to the running service. Polls the configuration tables
/// for a change stamp and, when the operator saves something in the ConfigUI, rebuilds
/// CcsOptions from the database and re-provisions the OPC connection manager.
///
/// ============================================================================
///  REVISION 2026-07-23
/// ============================================================================
/// <para><b>1. The mapping cache is now invalidated on change.</b> SqlConfigurationStore caches
/// TagWriteMapping / MappingPostAction to keep them off the per-batch hot path; this service owns
/// the change signal, so it is the correct place to drop the cache.</para>
///
/// <para><b>2. The OPC layer is only restarted when the SERVER or TAG configuration actually
/// changed.</b> Previously any change stamp — including an operator editing a target column in
/// TagWriteMapping, which does not affect acquisition at all — tore down every OPC subscription
/// via <c>_manager.StartAsync</c> and rebuilt it. That teardown is not free:</para>
/// <list type="bullet">
///   <item><description>Any trigger pulse raised during the rebuild window is never seen, so the
///   batch record for that cycle is silently lost.</description></item>
///   <item><description>On reconnect the DA client's change-detection cache is empty, so every tag
///   republishes its CURRENT value. A trigger tag that happens to be high at that moment is
///   republished as <c>true</c> — a spurious rising edge, and a duplicate or premature batch
///   row.</description></item>
/// </list>
/// <para>Comparing a fingerprint of the acquisition-relevant configuration avoids both.</para>
/// </summary>
public sealed class ConfigWatcherHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly OpcConnectionManager _manager;
    private readonly IOptionsMonitor<CcsOptions> _options;
    private readonly IConfigurationStore _store;
    private readonly TargetTableProvisioner _provisioner;
    private readonly AlarmPropertySync _alarmSync;
    private readonly IWorkerLeaseCoordinator? _lease;
    private readonly ILicenseService? _lic;
    private readonly LicensingOptions? _licOpts;
    private readonly ILogger<ConfigWatcherHostedService> _log;
    private DateTime _lastLicMtime = DateTime.MinValue;

    private DateTimeOffset _lastApplied = DateTimeOffset.MinValue;
    private string _lastAcquisitionFingerprint = string.Empty;
    private readonly TimeSpan _pollInterval = TimeSpan.FromSeconds(15);

    public ConfigWatcherHostedService(IServiceScopeFactory scopeFactory, OpcConnectionManager manager,
        IOptionsMonitor<CcsOptions> options, IConfigurationStore store,
        TargetTableProvisioner provisioner, AlarmPropertySync alarmSync,
        ILogger<ConfigWatcherHostedService> log,
        IWorkerLeaseCoordinator? lease = null,
        ILicenseService? lic = null,
        LicensingOptions? licOpts = null)
    {
        _scopeFactory = scopeFactory; _manager = manager; _options = options;
        _store = store; _provisioner = provisioner; _alarmSync = alarmSync; _log = log; _lease = lease;
        _lic = lic; _licOpts = licOpts;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // OpcCollectorHostedService already applied the database configuration at startup.
        // Record that as the baseline so we only react to SUBSEQUENT ConfigUI edits.
        try
        {
            _lastApplied = await _store.GetLastChangedUtcAsync(stoppingToken);
            _lastAcquisitionFingerprint = await AcquisitionFingerprintAsync(stoppingToken);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Could not read the configuration baseline; the first poll will pick it up.");
        }

        try { await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken); }
        catch (OperationCanceledException) { return; }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (_lic != null && _licOpts != null && !_lic.Current.IsValid && File.Exists(_licOpts.ResolvedPath))
                {
                    var mtime = File.GetLastWriteTimeUtc(_licOpts.ResolvedPath);
                    if (mtime > _lastLicMtime)
                    {
                        _lastLicMtime = mtime;
                        var refreshed = _lic.Refresh();
                        if (refreshed.IsValid)
                        {
                            _log.LogInformation("License activated dynamically ({Edition}) — transitioning out of View-Only Mode.", refreshed.License?.Edition);
                            await _provisioner.ProvisionAsync(stoppingToken);
                            await _alarmSync.SyncAsync(stoppingToken);
                        }
                    }
                }

                var changed = await _store.GetLastChangedUtcAsync(stoppingToken);
                if (changed > _lastApplied)
                {
                    _log.LogInformation("Configuration change detected ({Changed:o}) — reloading from database.", changed);
                    await ApplyAsync(stoppingToken);
                    _lastApplied = changed;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Configuration watch cycle failed; will retry.");
            }

            try { await Task.Delay(_pollInterval, stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }

    private async Task ApplyAsync(CancellationToken ct)
    {
        // Drop the cached mappings / post-actions so the next write uses the new configuration.
        if (_store is SqlConfigurationStore invalidatable)
            invalidatable.Invalidate();

        if (_lic == null || _lic.Current.IsValid)
        {
            // Runtime schema: create/extend the mapped target tables (Batch_Data_*) from the
            // mappings, and refresh the tag-level alarm property. Both are additive and idempotent.
            try { await _provisioner.ProvisionAsync(ct); }
            catch (Exception ex) { _log.LogError(ex, "Target-table provisioning failed."); }

            try { await _alarmSync.SyncAsync(ct); }
            catch (Exception ex) { _log.LogError(ex, "Alarm property sync failed."); }
        }

        if (_store is not SqlConfigurationStore sqlStore)
        {
            _log.LogWarning("Configuration store does not support option projection; skipping reload.");
            return;
        }

        // Only bounce the OPC layer when acquisition itself changed. A mapping edit must not cost
        // the plant a batch record.
        var fingerprint = await AcquisitionFingerprintAsync(ct);
        if (string.Equals(fingerprint, _lastAcquisitionFingerprint, StringComparison.Ordinal))
        {
            _log.LogInformation("Configuration reloaded; the server/tag set is unchanged, so the OPC " +
                                "subscriptions were left running.");
            return;
        }

        var options = await sqlStore.BuildOptionsAsync(_options.CurrentValue, ct);
        if (options.OpcServers.Count == 0)
        {
            _log.LogInformation("No servers configured in the database — keeping appsettings.json configuration.");
            return;
        }

        if (_lease != null && !_lease.IsLeader)
        {
            _log.LogDebug("Standby node skipping OPC diff reload (leader={Leader}).", _lease.CurrentLeaderNodeId);
            return;
        }

        _log.LogInformation("Acquisition configuration changed — applying zero-downtime differential reload.");

        await _manager.ApplyOptionsDiffAsync(options, ct);
        _lastAcquisitionFingerprint = fingerprint;

        _log.LogInformation("Re-provisioned {Servers} server(s), {Tags} tag(s) from the database.",
            options.OpcServers.Count,
            options.OpcServers.Sum(s => s.Devices.Sum(d => d.Tags.Count)));
    }

    /// <summary>
    /// A stable digest of everything that affects what the OPC layer subscribes to. Changing a
    /// target column or an idempotency key does NOT change this, so the subscriptions survive.
    /// </summary>
    private async Task<string> AcquisitionFingerprintAsync(CancellationToken ct)
    {
        var servers = await _store.GetServersAsync(ct);
        var tags = await _store.GetTagsAsync(ct);
        var cfgs = await _store.GetTagConfigsAsync(ct);

        var sb = new System.Text.StringBuilder();

        foreach (var s in servers.Where(x => x.Enabled).OrderBy(x => x.ServerId, StringComparer.Ordinal))
            sb.Append(s.ServerId).Append('|').Append(s.Protocol).Append('|')
              .Append(s.EndpointUrl).Append('|').Append(s.PollIntervalMs).Append(';');

        foreach (var t in tags.Where(x => x.Enabled).OrderBy(x => x.TagKey, StringComparer.Ordinal))
            sb.Append(t.TagKey).Append('|').Append(t.NodeId).Append('|').Append(t.DataType).Append(';');

        foreach (var c in cfgs.Where(x => x.Enabled == true).OrderBy(x => x.TagKey, StringComparer.Ordinal))
            sb.Append(c.TagKey).Append('|').Append(c.Mode).Append('|')
              .Append(c.SamplingIntervalMs).Append('|').Append(c.Deadband).Append(';');

        var bytes = System.Text.Encoding.UTF8.GetBytes(sb.ToString());
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));
    }
}
