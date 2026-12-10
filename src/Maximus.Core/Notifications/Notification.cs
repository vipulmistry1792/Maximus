namespace Maximus.Core.Notifications;

public enum NotificationSeverity { Info, Success, Warning, Error }

/// <summary>The event classes the notification system surfaces (toast / snackbar / dialog).</summary>
public enum NotificationCategory
{
    BatchError,
    MachineCommunicationError,
    LicenseValidationFailure,
    LicenseExpirationWarning,
    LicenseActivationSuccess,
    LicenseActivationFailure
}

/// <summary>
/// A single user-facing notification. Carries everything a toast/snackbar/dialog needs to render:
/// which machine, what kind of problem, a detailed message, when, and what to do about it.
/// </summary>
public sealed class Notification
{
    public string MachineName { get; init; } = "(system)";
    public NotificationCategory Category { get; init; }
    public NotificationSeverity Severity { get; init; }
    /// <summary>Short human label for the error type, e.g. "License expired".</summary>
    public string ErrorType { get; init; } = "";
    public string Message { get; init; } = "";
    public DateTimeOffset TimestampUtc { get; init; } = DateTimeOffset.UtcNow;
    /// <summary>Optional next step for the operator, e.g. "Renew the license in the License Generator".</summary>
    public string? SuggestedAction { get; init; }

    public static Notification Error(string machine, NotificationCategory cat, string errorType,
        string message, string? action = null) =>
        new() { MachineName = machine, Category = cat, Severity = NotificationSeverity.Error,
                ErrorType = errorType, Message = message, SuggestedAction = action };

    public static Notification Warning(string machine, NotificationCategory cat, string errorType,
        string message, string? action = null) =>
        new() { MachineName = machine, Category = cat, Severity = NotificationSeverity.Warning,
                ErrorType = errorType, Message = message, SuggestedAction = action };

    public static Notification Success(string machine, NotificationCategory cat, string errorType,
        string message) =>
        new() { MachineName = machine, Category = cat, Severity = NotificationSeverity.Success,
                ErrorType = errorType, Message = message };
}

/// <summary>
/// Publishes notifications to whatever front-end is attached (WinForms toast, web snackbar, log).
/// Implementations fan out to the UI and to the audit/service log. Raising a notification never
/// throws — a failure to notify must not break the operation being reported.
/// </summary>
public interface INotificationService
{
    void Publish(Notification notification);
    /// <summary>Subscribe a sink (a toast host, a SignalR hub, a logger). Returns an unsubscribe token.</summary>
    IDisposable Subscribe(Action<Notification> handler);
}
