using Maximus.Notifications;
using Microsoft.Extensions.Logging;

namespace Maximus.Licensing;

/// <summary>Options bound from <c>Ccs:Licensing</c>.</summary>
public sealed class LicensingOptions
{
    /// <summary>When false, the app runs unlicensed (development only). Keep true in production.</summary>
    public bool Enforce { get; set; } = true;

    /// <summary>Machine this install serves (e.g. "CCS720"). Used to locate the default .lic file.</summary>
    public string Machine { get; set; } = "";

    /// <summary>Path to the .lic file. Defaults to <c>license/{Machine}.lic</c> next to the app.</summary>
    public string? LicensePath { get; set; }

    /// <summary>Warn this many days before expiry.</summary>
    public int ExpiryWarningDays { get; set; } = 30;

    public string ResolvedPath =>
        LicensePath ?? Path.Combine(AppContext.BaseDirectory, "license", $"{Machine}.lic");
}

/// <summary>An audit hook for licensing events. The app implements it to write an AuditHistory row.</summary>
public interface ILicenseAuditSink
{
    void Record(string action, string detail, LicenseInfo? license);
}

/// <summary>No-op audit sink so the service works before the app wires a real one.</summary>
public sealed class NullLicenseAuditSink : ILicenseAuditSink
{
    public void Record(string action, string detail, LicenseInfo? license) { }
}

public interface ILicenseService
{
    LicenseValidationResult Current { get; }
    /// <summary>Re-read and validate the license file. Publishes a notification and audits the result.</summary>
    LicenseValidationResult Refresh();
    /// <summary>Throw <see cref="LicenseException"/> if the license is not valid. Call before critical ops.</summary>
    void EnsureValid();
    bool IsFeatureLicensed(string feature);
}

/// <summary>
/// Loads, validates and monitors the per-machine license. Validate once at startup
/// (<see cref="Refresh"/>) and again before critical operations (<see cref="EnsureValid"/>).
/// Emits structured notifications for failure, expiry warning and activation success, and records
/// each outcome to the audit sink.
/// </summary>
public sealed class LicenseService : ILicenseService
{
    private readonly LicensingOptions _opts;
    private readonly INotificationService _notify;
    private readonly ILicenseAuditSink _audit;
    private readonly ILogger<LicenseService> _log;
    private readonly object _gate = new();
    private LicenseValidationResult _current = LicenseValidationResult.Fail(LicenseStatus.Missing, "not yet loaded");

    public LicenseService(LicensingOptions opts, INotificationService notify,
                          ILicenseAuditSink? audit, ILogger<LicenseService> log)
    {
        _opts = opts;
        _notify = notify;
        _audit = audit ?? new NullLicenseAuditSink();
        _log = log;
    }

    public LicenseValidationResult Current { get { lock (_gate) return _current; } }

    public LicenseValidationResult Refresh()
    {
        var machine = string.IsNullOrWhiteSpace(_opts.Machine) ? "(unknown)" : _opts.Machine;
        var path = _opts.ResolvedPath;
        LicenseValidationResult result;

        if (!_opts.Enforce)
        {
            result = LicenseValidationResult.Ok(new LicenseInfo { MachineName = machine, Edition = "Unenforced" });
        }
        else if (!File.Exists(path))
        {
            result = LicenseValidationResult.Fail(LicenseStatus.Missing, $"no license file at {path}");
        }
        else
        {
            var json = File.ReadAllText(path);
            var now = DateTimeOffset.UtcNow;
            var hwmPath = path + ".hwm";
            var effectiveNow = CheckAndUpdateClockWatermark(hwmPath, now, out bool clockRollbackDetected);
            if (clockRollbackDetected)
            {
                result = LicenseValidationResult.Fail(LicenseStatus.Expired,
                    "system clock rollback detected against monotonic watermark");
            }
            else
            {
                result = LicenseValidator.Validate(json, MachineIdentity.Current, effectiveNow);
            }
        }

        lock (_gate) _current = result;
        Announce(machine, result);
        return result;
    }

    private static DateTimeOffset CheckAndUpdateClockWatermark(string hwmPath, DateTimeOffset nowUtc, out bool rollbackDetected)
    {
        rollbackDetected = false;
        DateTimeOffset maxSeen = nowUtc;
        var hmacKey = System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(PublicKey.Pem + "|" + MachineIdentity.Current));

        try
        {
            if (File.Exists(hwmPath))
            {
                var parts = File.ReadAllText(hwmPath).Trim().Split(':');
                if (parts.Length == 2 &&
                    long.TryParse(parts[0], out long ticks))
                {
                    var expectedSig = Convert.ToHexString(
                        System.Security.Cryptography.HMACSHA256.HashData(
                            hmacKey,
                            System.Text.Encoding.UTF8.GetBytes(parts[0])));
                    if (string.Equals(expectedSig, parts[1], StringComparison.OrdinalIgnoreCase))
                    {
                        var recorded = new DateTimeOffset(ticks, TimeSpan.Zero);
                        if (nowUtc < recorded.AddHours(-24))
                        {
                            rollbackDetected = true;
                            return recorded;
                        }
                        if (recorded > maxSeen)
                            maxSeen = recorded;
                    }
                }
            }

            if (!rollbackDetected && nowUtc >= maxSeen)
            {
                var rawTicks = maxSeen.UtcTicks.ToString(System.Globalization.CultureInfo.InvariantCulture);
                var sig = Convert.ToHexString(
                    System.Security.Cryptography.HMACSHA256.HashData(
                        hmacKey,
                        System.Text.Encoding.UTF8.GetBytes(rawTicks)));
                var dir = Path.GetDirectoryName(hwmPath);
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                    File.WriteAllText(hwmPath, $"{rawTicks}:{sig}");
            }
        }
        catch
        {
            // Non-fatal if directory is read-only; live UTC clock still enforced.
        }

        return maxSeen;
    }

    public void EnsureValid()
    {
        var r = Current;
        if (!r.IsValid && _opts.Enforce)
            throw new LicenseException(r.Status,
                $"Operation blocked — license {r.Status}: {r.Reason}");
    }

    public bool IsFeatureLicensed(string feature)
    {
        var r = Current;
        if (!r.IsValid) return !_opts.Enforce;
        var f = r.License?.Features;
        return f is null || f.Count == 0 || f.Contains(feature, StringComparer.OrdinalIgnoreCase);
    }

    private void Announce(string machine, LicenseValidationResult r)
    {
        const string type = "License";
        if (r.IsValid)
        {
            _log.LogInformation("License valid for {Machine} ({Edition})", machine, r.License?.Edition);
            _audit.Record("LicenseValidated", $"edition={r.License?.Edition}", r.License);

            var days = r.License?.DaysRemaining(DateTimeOffset.Now);
            if (days is { } d && d <= _opts.ExpiryWarningDays)
            {
                _notify.Publish(Notification.Warning(machine, type,
                    $"License expires in {d} day(s) (on {r.License!.ExpiresUtc:yyyy-MM-dd}).",
                    action: "Renew the license and re-activate before it expires."));
                _audit.Record("LicenseExpiryWarning", $"{d} days remaining", r.License);
            }
            else
            {
                _notify.Publish(Notification.Success(machine, type,
                    $"License active ({r.License?.Edition}, {(r.License?.IsLifetime == true ? "lifetime" : $"{days} days left")})."));
            }
        }
        else
        {
            _log.LogError("License invalid for {Machine}: {Status} — {Reason}", machine, r.Status, r.Reason);
            _audit.Record("LicenseValidationFailed", $"{r.Status}: {r.Reason}", r.License);
            _notify.Publish(Notification.Error(machine, type,
                $"License {r.Status}: {r.Reason}",
                action: SuggestedAction(r.Status), retryable: r.Status is LicenseStatus.Missing));
        }
    }

    private static string SuggestedAction(LicenseStatus s) => s switch
    {
        LicenseStatus.Missing => "Install the .lic file for this machine, then restart or re-activate.",
        LicenseStatus.Expired => "Obtain a renewed license and re-activate.",
        LicenseStatus.WrongMachine => "This license belongs to another machine. Request one bound to this Machine ID.",
        LicenseStatus.Tampered => "The license file is corrupt or altered. Re-obtain it from the issuer.",
        _ => "Contact the license issuer with this machine's Machine ID."
    };
}
