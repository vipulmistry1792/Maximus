using System.Collections.Concurrent;

namespace Maximus.Notifications;

public enum NotificationSeverity { Info, Success, Warning, Error, Critical }

/// <summary>
/// A structured, user-facing notification. Every field the request asks for is here so any UI
/// (WinForms toast, web snackbar, dialog) can render a consistent card.
/// </summary>
public sealed record Notification(
    NotificationSeverity Severity,
    string Machine,
    string ErrorType,
    string Message,
    DateTimeOffset Timestamp,
    string? SuggestedAction = null,
    string? Source = null,
    bool Retryable = false)
{
    public static Notification Error(string machine, string type, string message, string? action = null, bool retryable = false)
        => new(NotificationSeverity.Error, machine, type, message, DateTimeOffset.Now, action, Retryable: retryable);
    public static Notification Warning(string machine, string type, string message, string? action = null)
        => new(NotificationSeverity.Warning, machine, type, message, DateTimeOffset.Now, action);
    public static Notification Success(string machine, string type, string message)
        => new(NotificationSeverity.Success, machine, type, message, DateTimeOffset.Now);
}

/// <summary>Raises notifications. Hosts subscribe to <see cref="Published"/> to render them.</summary>
public interface INotificationService
{
    void Publish(Notification notification);
    event Action<Notification>? Published;
    IReadOnlyList<Notification> Recent(int count = 50);
}

/// <summary>
/// Default in-process hub: fans a notification out to all subscribers and keeps a bounded ring of
/// the most recent ones (for a "notifications" panel). Thread-safe. Host UIs subscribe and render
/// their own toast/snackbar; a headless host can still read <see cref="Recent"/>.
/// </summary>
public sealed class NotificationHub : INotificationService
{
    private readonly ConcurrentQueue<Notification> _recent = new();
    private readonly int _capacity;

    public NotificationHub(int capacity = 200) => _capacity = capacity;

    public event Action<Notification>? Published;

    public void Publish(Notification notification)
    {
        _recent.Enqueue(notification);
        while (_recent.Count > _capacity && _recent.TryDequeue(out _)) { }
        Published?.Invoke(notification);
    }

    public IReadOnlyList<Notification> Recent(int count = 50) =>
        _recent.Reverse().Take(count).ToList();
}
