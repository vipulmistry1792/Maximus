using System.Collections.Concurrent;

namespace Maximus.Core.Notifications;

/// <summary>
/// Thread-safe, in-process notification bus. UI hosts (WinForms toast host, ConfigUI SignalR hub,
/// service logger) subscribe; producers call <see cref="Publish"/>. A throwing subscriber cannot
/// break a producer — exceptions in handlers are swallowed so reporting a batch error never causes
/// a second failure.
/// </summary>
public sealed class NotificationService : INotificationService
{
    private readonly ConcurrentDictionary<Guid, Action<Notification>> _handlers = new();

    public void Publish(Notification notification)
    {
        foreach (var kv in _handlers)
        {
            try { kv.Value(notification); }
            catch { /* a broken sink must not break the producer */ }
        }
    }

    public IDisposable Subscribe(Action<Notification> handler)
    {
        var id = Guid.NewGuid();
        _handlers[id] = handler;
        return new Unsubscriber(() => _handlers.TryRemove(id, out _));
    }

    private sealed class Unsubscriber : IDisposable
    {
        private readonly Action _dispose;
        private bool _done;
        public Unsubscriber(Action dispose) => _dispose = dispose;
        public void Dispose() { if (!_done) { _done = true; _dispose(); } }
    }
}
