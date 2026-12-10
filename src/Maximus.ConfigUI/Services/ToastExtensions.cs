using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Maximus.Core.Notifications;

namespace Maximus.ConfigUI.Services;

/// <summary>
/// Bridges the server-side <see cref="Notification"/> model to the client toast layer. Controllers
/// call <c>this.Toast(...)</c>; the <c>_Toasts</c> partial serialises the queued notifications into
/// the page, and toasts.js renders them. Survives one redirect (TempData), so post-redirect-get
/// flows (Save → Index) still show their result.
/// </summary>
public static class ToastExtensions
{
    private const string Key = "ccs.toasts";

    public static void Toast(this Controller c, Notification n) => Enqueue(c.TempData, n);

    public static void ToastError(this Controller c, string machine, NotificationCategory cat,
        string errorType, string message, string? action = null) =>
        Enqueue(c.TempData, Notification.Error(machine, cat, errorType, message, action));

    public static void ToastSuccess(this Controller c, string machine, NotificationCategory cat,
        string errorType, string message) =>
        Enqueue(c.TempData, Notification.Success(machine, cat, errorType, message));

    private static void Enqueue(ITempDataDictionary temp, Notification n)
    {
        var list = temp.TryGetValue(Key, out var raw) && raw is string s
            ? JsonSerializer.Deserialize<List<ToastDto>>(s) ?? new()
            : new List<ToastDto>();
        list.Add(ToastDto.From(n));
        temp[Key] = JsonSerializer.Serialize(list);
    }

    /// <summary>Reads and clears the queued toasts; called by the _Toasts partial.</summary>
    public static string RenderJson(ITempDataDictionary temp)
    {
        if (temp.TryGetValue(Key, out var raw) && raw is string s) return s;
        return "[]";
    }

    private sealed record ToastDto(string severity, string machine, string errorType,
        string message, string? action, string timestamp)
    {
        public static ToastDto From(Notification n) => new(
            n.Severity.ToString().ToLowerInvariant(), n.MachineName, n.ErrorType,
            n.Message, n.SuggestedAction, n.TimestampUtc.ToString("u"));
    }
}
