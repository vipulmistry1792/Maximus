using Maximus.Core.Notifications;

namespace Maximus.Core.Licensing;

/// <summary>Enforces per-machine licensing at startup and before critical operations.</summary>
public interface ILicenseGuard
{
    /// <summary>Validate now and cache the result. Publishes a notification + audit entry.</summary>
    LicenseValidationResult Validate();

    /// <summary>The last validation result (validates on first access).</summary>
    LicenseValidationResult Current { get; }

    /// <summary>True if the machine is currently licensed.</summary>
    bool IsLicensed { get; }

    /// <summary>
    /// Gate a critical operation. Returns true if licensed; otherwise publishes a blocking
    /// notification and returns false. Call before batch writes, report generation, etc.
    /// </summary>
    bool GuardOperation(string operation);
}

/// <summary>
/// File-based license guard. Reads a <c>.ccslic</c> token from <see cref="LicenseFilePath"/>, validates
/// it for <see cref="MachineName"/>, and raises notifications for failure / expiry-warning / success.
/// The expiry warning fires inside <see cref="ExpiryWarningDays"/> of the expiry date.
/// </summary>
public sealed class LicenseGuard : ILicenseGuard
{
    private readonly LicenseValidator _validator;
    private readonly INotificationService _notifications;
    private readonly Action<string, string>? _audit; // (event, detail) -> AuditHistory/EventHistory sink
    private LicenseValidationResult? _cached;

    public string MachineName { get; }
    public string LicenseFilePath { get; }
    public int ExpiryWarningDays { get; init; } = 30;
    public bool EnforceHostLock { get; init; } = true;

    public LicenseGuard(string machineName, string licenseFilePath, INotificationService notifications,
        LicenseValidator? validator = null, Action<string, string>? audit = null)
    {
        MachineName = machineName;
        LicenseFilePath = licenseFilePath;
        _notifications = notifications;
        _validator = validator ?? new LicenseValidator();
        _audit = audit;
    }

    public LicenseValidationResult Current => _cached ??= Validate();
    public bool IsLicensed => Current.IsValid;

    public LicenseValidationResult Validate()
    {
        string? token = null;
        try { if (File.Exists(LicenseFilePath)) token = File.ReadAllText(LicenseFilePath); }
        catch { /* treated as Missing below */ }

        var result = _validator.Validate(token, MachineName, EnforceHostLock);
        _cached = result;

        if (result.IsValid)
        {
            _audit?.Invoke("LicenseValidated", $"{MachineName}: {result.License!.Edition}, expires " +
                (result.License.ExpiresUtc?.ToString("u") ?? "never"));
            if (result.IsExpiringSoon(ExpiryWarningDays))
            {
                var days = result.License!.DaysRemaining ?? 0;
                _notifications.Publish(Notification.Warning(MachineName,
                    NotificationCategory.LicenseExpirationWarning, "License expiring",
                    $"The license for {MachineName} expires in {days} day(s) on " +
                    $"{result.License.ExpiresUtc:yyyy-MM-dd}.",
                    "Renew the license in the License Generator before it expires."));
            }
        }
        else
        {
            _audit?.Invoke("LicenseValidationFailed", $"{MachineName}: {result.Status} — {result.Message}");
            _notifications.Publish(Notification.Error(MachineName,
                NotificationCategory.LicenseValidationFailure, result.Status.ToString(),
                result.Message, SuggestedActionFor(result.Status)));
        }
        return result;
    }

    public bool GuardOperation(string operation)
    {
        var r = Current;
        if (r.IsValid) return true;
        _notifications.Publish(Notification.Error(MachineName,
            NotificationCategory.LicenseValidationFailure, "Operation blocked",
            $"'{operation}' was blocked because {MachineName} is not licensed ({r.Status}).",
            SuggestedActionFor(r.Status)));
        _audit?.Invoke("OperationBlocked", $"{MachineName}: {operation} blocked — {r.Status}");
        return false;
    }

    private static string SuggestedActionFor(LicenseStatus status) => status switch
    {
        LicenseStatus.Missing => "Install a valid .ccslic file for this machine, then restart.",
        LicenseStatus.Expired => "Renew the license in the License Generator and reinstall it.",
        LicenseStatus.MachineMismatch => "Install the license issued for this specific CCS machine.",
        LicenseStatus.HostMismatch => "This license is locked to another PC. Re-issue it for this host.",
        LicenseStatus.InvalidSignature => "The license file is corrupt or forged. Obtain a genuine license.",
        LicenseStatus.NotYetValid => "Check the system clock; the license is not yet valid.",
        _ => "Contact the license administrator."
    };
}
