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
/// Starts OPC acquisition. It resolves the EFFECTIVE configuration BEFORE connecting anything:
///
///   * If the database has any enabled ServerConfiguration rows, the DATABASE WINS. Those rows
///     (and the tags/alarms/mappings that go with them) are what the ConfigUI maintains, so they
///     are the source of truth on a commissioned system.
///   * Only if the database has no servers does it fall back to appsettings.json — the right
///     behaviour on a fresh install, or for a developer running in Simulation.
///
/// Before connecting it also provisions the mapped target tables and refreshes the tag-level
/// alarm property, so the very first batch has somewhere to land.
///
/// This previously started from appsettings.json unconditionally and let ConfigWatcher swap the
/// configuration in a few seconds later — meaning the service briefly ran the WRONG servers on
/// every start. It now reads the database up front.
/// </summary>
public sealed class OpcCollectorHostedService : BackgroundService
{
    private readonly OpcConnectionManager _manager;
    private readonly IOptionsMonitor<CcsOptions> _options;
    private readonly SqlConfigurationStore _store;
    private readonly TargetTableProvisioner _provisioner;
    private readonly AlarmPropertySync _alarmSync;
    private readonly IWorkerLeaseCoordinator? _lease;
    private readonly ILicenseService? _lic;
    private readonly ILogger<OpcCollectorHostedService> _log;

    private IDisposable? _changeSub;
    private CancellationToken _ct;
    private readonly SemaphoreSlim _reloadGate = new(1, 1);

    public OpcCollectorHostedService(OpcConnectionManager manager,
        IOptionsMonitor<CcsOptions> options, SqlConfigurationStore store,
        TargetTableProvisioner provisioner, AlarmPropertySync alarmSync,
        ILogger<OpcCollectorHostedService> log,
        IWorkerLeaseCoordinator? lease = null,
        ILicenseService? lic = null)
    {
        _manager = manager; _options = options; _store = store;
        _provisioner = provisioner; _alarmSync = alarmSync; _log = log; _lease = lease; _lic = lic;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _ct = stoppingToken;

        // File hot-reload subscription (used when this node is active leader)
        _changeSub = _options.OnChange(async _ =>
        {
            if (_lease != null && !_lease.IsLeader) return;
            if (!await _reloadGate.WaitAsync(0)) return;
            try
            {
                await Task.Delay(250, _ct);                   // debounce editor writes
                var opts = await ResolveEffectiveOptionsAsync(_ct);
                await _manager.ApplyOptionsDiffAsync(opts, _ct);
                _log.LogInformation("Configuration reloaded (zero-downtime diff) after a file change.");
            }
            catch (Exception ex) { _log.LogError(ex, "File hot-reload failed."); }
            finally { _reloadGate.Release(); }
        });

        bool enableHa = _options.CurrentValue.Service.EnableLeaderElection && _lease != null;
        if (!enableHa)
        {
            var options = await ResolveEffectiveOptionsAsync(stoppingToken);
            await _manager.StartAsync(options, stoppingToken);

            try { await Task.Delay(Timeout.Infinite, stoppingToken); }
            catch (OperationCanceledException) { }
            return;
        }

        // Active / Standby HA loop
        bool wasLeader = false;
        while (!stoppingToken.IsCancellationRequested)
        {
            bool isLeader = await _lease!.TryAcquireOrRenewAsync(stoppingToken);
            if (isLeader && !wasLeader)
            {
                _log.LogInformation("HA Leadership ACQUIRED (Active) — starting PLC/OPC acquisition.");
                var options = await ResolveEffectiveOptionsAsync(stoppingToken);
                await _manager.StartAsync(options, stoppingToken);
                wasLeader = true;
            }
            else if (!isLeader && wasLeader)
            {
                _log.LogWarning("HA Leadership LOST — stepping down to Standby and stopping acquisition.");
                await _manager.StopAllAsync();
                wasLeader = false;
            }

            int renewSec = Math.Clamp(_options.CurrentValue.Service.LeaseRenewSeconds, 2, 60);
            try { await Task.Delay(TimeSpan.FromSeconds(renewSec), stoppingToken); }
            catch (OperationCanceledException) { break; }
        }

        if (wasLeader)
        {
            await _manager.StopAllAsync();
            await _lease!.ReleaseAsync(CancellationToken.None);
        }
    }

    /// <summary>Database configuration wins when present; otherwise appsettings.json.</summary>
    private async Task<CcsOptions> ResolveEffectiveOptionsAsync(CancellationToken ct)
    {
        if (_lic == null || _lic.Current.IsValid)
        {
            // Target tables must exist and alarm flags be current before we take any data.
            try { await _provisioner.ProvisionAsync(ct); }
            catch (Exception ex) { _log.LogError(ex, "Target-table provisioning failed."); }

            try { await _alarmSync.SyncAsync(ct); }
            catch (Exception ex) { _log.LogError(ex, "Alarm property sync failed."); }
        }
        else
        {
            _log.LogInformation("View-only mode: skipping target-table provisioning and alarm sync until licensed.");
        }

        try
        {
            var servers = await _store.GetServersAsync(ct);
            if (servers.Any(s => s.Enabled))
            {
                var opts = await _store.BuildOptionsAsync(_options.CurrentValue, ct);
                _log.LogInformation(
                    "Configuration source: DATABASE — {Servers} server(s), {Tags} tag(s). " +
                    "appsettings.json OpcServers is ignored.",
                    opts.OpcServers.Count,
                    opts.OpcServers.Sum(s => s.Devices.Sum(d => d.Tags.Count)));
                return opts;
            }
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Could not read configuration from the database; falling back to appsettings.json.");
        }

        _log.LogWarning("Configuration source: appsettings.json — no enabled ServerConfiguration rows. " +
                        "Run db/seed/protocols/00_all_ccs_seed.sql, or add a server in the ConfigUI.");
        return _options.CurrentValue;
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _changeSub?.Dispose();
        await _manager.DisposeAsync();
        await base.StopAsync(cancellationToken);
    }
}
