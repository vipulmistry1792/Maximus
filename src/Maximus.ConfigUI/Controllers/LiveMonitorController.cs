using System.Text.Json;
using Maximus.Configuration;
using Maximus.ConfigUI.Services;
using Maximus.Infrastructure.Sql.Context;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Maximus.ConfigUI.Controllers;

/// <summary>
/// Live Monitor: displays real-time device connection status and latest tag values
/// pulled from the local Maximus.Worker diagnostics snapshot (with graceful SQL fallback
/// when the background service is offline).
/// </summary>
[Authorize(Policy = CcsAuthPolicies.View)]
public sealed class LiveMonitorController : Controller
{
    private static readonly HttpClient LoopbackClient = new() { Timeout = TimeSpan.FromMilliseconds(1500) };

    private readonly CcsDbContext _db;
    private readonly CcsOptions _options;

    public LiveMonitorController(CcsDbContext db, CcsOptions options)
    {
        _db = db;
        _options = options;
    }

    public async Task<IActionResult> Index()
    {
        ViewBag.HealthPort = _options.Service.HealthPort;
        ViewBag.Servers = await _db.ServerConfiguration.AsNoTracking()
            .OrderBy(s => s.ServerId)
            .Select(s => s.ServerId)
            .ToListAsync();
        return View();
    }

    [HttpGet]
    public async Task<IActionResult> Snapshot(string? q, string? serverId, string? quality, CancellationToken ct)
    {
        var payload = await BuildSnapshotAsync(q, serverId, quality, ct).ConfigureAwait(false);
        return Json(payload);
    }

    [HttpGet]
    public async Task Stream(string? q, string? serverId, string? quality, CancellationToken ct)
    {
        Response.Headers.ContentType = "text/event-stream";
        Response.Headers.CacheControl = "no-cache";
        Response.Headers["X-Accel-Buffering"] = "no";

        while (!ct.IsCancellationRequested)
        {
            var payload = await BuildSnapshotAsync(q, serverId, quality, ct).ConfigureAwait(false);
            var json = JsonSerializer.Serialize(payload);
            await Response.WriteAsync($"data: {json}\n\n", ct).ConfigureAwait(false);
            await Response.Body.FlushAsync(ct).ConfigureAwait(false);

            try
            {
                await Task.Delay(1500, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task<object> BuildSnapshotAsync(string? q, string? serverId, string? quality, CancellationToken ct)
    {
        int port = Math.Clamp(_options.Service.HealthPort, 1, 65535);
        string url = $"http://127.0.0.1:{port}/live/snapshot";

        var queryParts = new List<string>();
        if (!string.IsNullOrWhiteSpace(q)) queryParts.Add("q=" + Uri.EscapeDataString(q.Trim()));
        if (!string.IsNullOrWhiteSpace(serverId)) queryParts.Add("serverId=" + Uri.EscapeDataString(serverId.Trim()));
        if (queryParts.Count > 0) url += "?" + string.Join("&", queryParts);

        try
        {
            using var resp = await LoopbackClient.GetAsync(url, ct).ConfigureAwait(false);
            if (resp.IsSuccessStatusCode)
            {
                var json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                var devices = root.GetProperty("devices").EnumerateArray().Select(d => new
                {
                    serverId = d.GetProperty("serverId").GetString() ?? "",
                    status = d.GetProperty("status").GetString() ?? "Unknown",
                    lastSeenUtc = d.TryGetProperty("lastSeenUtc", out var ls) && ls.ValueKind != JsonValueKind.Null
                        ? ls.GetString()
                        : null
                }).ToList();

                var tags = root.GetProperty("tags").EnumerateArray().Select(t => new
                {
                    serverId = t.GetProperty("serverId").GetString() ?? "",
                    deviceId = t.GetProperty("deviceId").GetString() ?? "",
                    tagName = t.GetProperty("tagName").GetString() ?? "",
                    value = t.GetProperty("value").GetString() ?? "",
                    quality = t.GetProperty("quality").GetString() ?? "Unknown",
                    status = t.GetProperty("status").GetString() ?? "",
                    dataType = t.GetProperty("dataType").GetString() ?? "",
                    sourceTimestampUtc = t.GetProperty("sourceTimestampUtc").GetString()
                });

                if (!string.IsNullOrWhiteSpace(quality))
                {
                    tags = quality.Equals("Good", StringComparison.OrdinalIgnoreCase)
                        ? tags.Where(t => t.quality.Equals("Good", StringComparison.OrdinalIgnoreCase))
                        : tags.Where(t => !t.quality.Equals("Good", StringComparison.OrdinalIgnoreCase));
                }

                var triggerDiagnostics = root.TryGetProperty("triggerDiagnostics", out var tdArr) && tdArr.ValueKind == JsonValueKind.Array
                    ? tdArr.EnumerateArray().Select(d => new
                    {
                        groupKey = d.TryGetProperty("groupKey", out var gk) ? gk.GetString() ?? "" : "",
                        targetTable = d.TryGetProperty("targetTable", out var tt) ? tt.GetString() ?? "" : "",
                        trigger = d.TryGetProperty("trigger", out var tr) ? tr.GetString() ?? "" : "",
                        lastEvaluatedUtc = d.TryGetProperty("lastEvaluatedUtc", out var le) ? le.GetString() : null,
                        lastFiredUtc = d.TryGetProperty("lastFiredUtc", out var lf) && lf.ValueKind != JsonValueKind.Null ? lf.GetString() : null,
                        lastSkipReason = d.TryGetProperty("lastSkipReason", out var lr) ? lr.GetString() ?? "" : "",
                        fireCount = d.TryGetProperty("fireCount", out var fc) ? fc.GetInt64() : 0,
                        skipCount = d.TryGetProperty("skipCount", out var sc) ? sc.GetInt64() : 0
                    }).ToList()
                    : new();

                return new
                {
                    source = "WorkerLive",
                    workerOnline = true,
                    haRole = root.TryGetProperty("haRole", out var hr) ? (hr.GetString() ?? "Standalone") : "Standalone",
                    nodeId = root.TryGetProperty("nodeId", out var nid) ? (nid.GetString() ?? "") : "",
                    leaderNodeId = root.TryGetProperty("leaderNodeId", out var lid) ? (lid.GetString() ?? "") : "",
                    timestampUtc = DateTimeOffset.UtcNow,
                    queueDepth = root.TryGetProperty("queueDepth", out var qd) ? qd.GetInt32() : 0,
                    droppedReadings = root.TryGetProperty("droppedReadings", out var dr) ? dr.GetInt64() : 0,
                    devices,
                    tags = tags.Take(500).ToList(),
                    triggerDiagnostics
                };
            }
        }
        catch
        {
            // Worker service offline or unreachable -> clean SQL fallback below
        }

        // Graceful SQL Fallback: show configured servers, latest Worker heartbeat, and latest archived TagHistory rows
        var dbServers = await _db.ServerConfiguration.AsNoTracking()
            .OrderBy(s => s.ServerId)
            .ToListAsync(ct).ConfigureAwait(false);

        var lastHb = await _db.EventHistory.AsNoTracking()
            .Where(e => e.EventType == "Heartbeat")
            .OrderByDescending(e => e.OccurredUtc)
            .FirstOrDefaultAsync(ct).ConfigureAwait(false);

        var histQuery = _db.TagHistory.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(serverId))
            histQuery = histQuery.Where(h => h.Machine == serverId);
        if (!string.IsNullOrWhiteSpace(q))
            histQuery = histQuery.Where(h => h.TagName.Contains(q.Trim()) || h.Machine.Contains(q.Trim()));

        var latestArchive = await histQuery
            .OrderByDescending(h => h.ServerTimestampUtc)
            .Take(200)
            .ToListAsync(ct).ConfigureAwait(false);

        var fallbackTags = latestArchive.Select(h => new
        {
            serverId = h.Machine,
            deviceId = h.Machine,
            tagName = h.TagName,
            value = h.Value?.ToString() ?? h.StringValue ?? "",
            quality = h.Quality.ToString(),
            status = string.IsNullOrWhiteSpace(h.Status) ? "SQL Archive" : h.Status,
            dataType = h.Value.HasValue ? "Double" : "String",
            sourceTimestampUtc = h.SourceTimestampUtc.ToString("O")
        });

        if (!string.IsNullOrWhiteSpace(quality))
        {
            fallbackTags = quality.Equals("Good", StringComparison.OrdinalIgnoreCase)
                ? fallbackTags.Where(t => t.quality.Equals("Good", StringComparison.OrdinalIgnoreCase))
                : fallbackTags.Where(t => !t.quality.Equals("Good", StringComparison.OrdinalIgnoreCase));
        }

        return new
        {
            source = "SqlFallback",
            workerOnline = false,
            haRole = "Offline",
            nodeId = "",
            leaderNodeId = "",
            lastHeartbeatUtc = lastHb?.OccurredUtc,
            timestampUtc = DateTimeOffset.UtcNow,
            queueDepth = 0,
            droppedReadings = 0,
            devices = dbServers.Select(s => new
            {
                serverId = s.ServerId,
                status = s.Enabled ? "Configured (Worker Offline)" : "Disabled",
                lastSeenUtc = (string?)null
            }).ToList(),
            tags = fallbackTags.ToList(),
            triggerDiagnostics = Array.Empty<object>()
        };
    }
}
