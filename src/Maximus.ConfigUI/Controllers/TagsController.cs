using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Maximus.Core.Domain.Entities;
using Maximus.Core.Enums;
using Maximus.Core.Security;
using Maximus.Infrastructure.Sql.Context;

using Maximus.Infrastructure.Opc.Browsing;
using Maximus.ConfigUI.Services;

namespace Maximus.ConfigUI.Controllers;

/// <summary>
/// Tag configuration: the address (NodeId / ItemId / S7 operand), data type, and how it is
/// acquired (subscription vs polling, sampling interval, deadband). TagMaster and its
/// TagConfiguration row are edited together as one form, since operators think of them as
/// one thing. Supports bulk CSV import/export and inline status toggling.
/// </summary>
[Authorize(Policy = CcsAuthPolicies.View)]
public class TagsController : Controller
{
    private readonly CcsDbContext _db;
    private readonly IOpcBrowseService _browseService;
    private readonly IWinCcTagExportParserService _winCcParser;

    public TagsController(CcsDbContext db, IOpcBrowseService browseService, IWinCcTagExportParserService winCcParser)
    {
        _db = db;
        _browseService = browseService;
        _winCcParser = winCcParser;
    }

    public sealed class TagForm
    {
        public long Id { get; set; }
        public string TagKey { get; set; } = "";
        public string DeviceKey { get; set; } = "CCS";
        public string Name { get; set; } = "";
        public string NodeId { get; set; } = "";
        public TagDataType DataType { get; set; } = TagDataType.Double;
        public string? Units { get; set; }
        public bool Enabled { get; set; } = true;
        public bool Historize { get; set; } = false;
        public AcquisitionMode Mode { get; set; } = AcquisitionMode.Subscription;
        public int SamplingIntervalMs { get; set; } = 1000;
        public int PublishingIntervalMs { get; set; } = 1000;
        public double Deadband { get; set; }
        public int QueueSize { get; set; } = 10;
    }

    public async Task<IActionResult> Index(string? q, string? device = null, string? status = null)
    {
        var query = _db.TagMaster.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(t => (t.TagKey != null && t.TagKey.Contains(q)) || t.Name.Contains(q) || t.NodeId.Contains(q));
        if (!string.IsNullOrWhiteSpace(device))
            query = query.Where(t => t.DeviceKey == device);
        if (string.Equals(status, "enabled", StringComparison.OrdinalIgnoreCase))
            query = query.Where(t => t.Enabled);
        else if (string.Equals(status, "disabled", StringComparison.OrdinalIgnoreCase))
            query = query.Where(t => !t.Enabled);

        ViewBag.Q = q;
        ViewBag.DeviceFilter = device;
        ViewBag.StatusFilter = status;
        ViewBag.Devices = await _db.TagMaster.AsNoTracking()
            .Where(t => t.DeviceKey != null && t.DeviceKey != "")
            .Select(t => t.DeviceKey!)
            .Distinct()
            .OrderBy(x => x)
            .ToListAsync();
        ViewBag.TotalCount = await _db.TagMaster.CountAsync();
        ViewBag.FilteredCount = await query.CountAsync();
        var configs = await _db.TagConfiguration.AsNoTracking().ToListAsync();
        ViewBag.Configs = configs
            .Where(x => !string.IsNullOrEmpty(x.TagKey))
            .GroupBy(x => x.TagKey, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        return View(await query.OrderBy(t => t.TagKey).Take(500).ToListAsync());
    }

    private async Task LoadDeviceOptionsAsync(string? currentDeviceKey = null)
    {
        var servers = await _db.ServerConfiguration.AsNoTracking()
            .OrderByDescending(s => s.Enabled)
            .ThenBy(s => s.ServerId)
            .ToListAsync();

        var items = new List<SelectListItem>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var serverProtocols = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var deviceProtocols = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var s in servers)
        {
            if (string.IsNullOrWhiteSpace(s.ServerId))
                continue;

            serverProtocols[s.ServerId] = s.Protocol ?? "";
            if (!seen.Add(s.ServerId))
                continue;

            deviceProtocols[s.ServerId] = s.Protocol ?? "";
            var status = s.Enabled ? "" : " [Disabled]";
            var label = string.IsNullOrWhiteSpace(s.Name) || string.Equals(s.Name, s.ServerId, StringComparison.OrdinalIgnoreCase)
                ? $"{s.ServerId} ({s.Protocol}){status}"
                : $"{s.ServerId} — {s.Name} ({s.Protocol}){status}";

            items.Add(new SelectListItem { Value = s.ServerId, Text = label });
        }

        var devices = await _db.DeviceMaster.AsNoTracking()
            .OrderBy(d => d.DeviceKey)
            .ToListAsync();

        foreach (var d in devices)
        {
            if (string.IsNullOrWhiteSpace(d.DeviceKey))
                continue;

            if (!deviceProtocols.ContainsKey(d.DeviceKey) &&
                !string.IsNullOrWhiteSpace(d.ServerId) &&
                serverProtocols.TryGetValue(d.ServerId, out var srvProto))
            {
                deviceProtocols[d.DeviceKey] = srvProto;
            }

            if (!seen.Add(d.DeviceKey))
                continue;

            var protoHint = deviceProtocols.TryGetValue(d.DeviceKey, out var p) && !string.IsNullOrWhiteSpace(p)
                ? p
                : "Device";
            items.Add(new SelectListItem { Value = d.DeviceKey, Text = $"{d.DeviceKey} ({protoHint})" });
        }

        if (!string.IsNullOrWhiteSpace(currentDeviceKey) && seen.Add(currentDeviceKey))
        {
            items.Insert(0, new SelectListItem { Value = currentDeviceKey, Text = currentDeviceKey });
        }

        if (items.Count == 0)
        {
            items.Add(new SelectListItem { Value = "CCS", Text = "CCS (Default — configure Servers first)" });
        }

        ViewBag.DeviceOptions = items;
        ViewBag.DeviceProtocolsJson = System.Text.Json.JsonSerializer.Serialize(deviceProtocols);
    }

    [Authorize(Policy = CcsAuthPolicies.Engineering)]
    public async Task<IActionResult> Create()
    {
        await LoadDeviceOptionsAsync();
        var defaultServerId = await _db.ServerConfiguration.AsNoTracking()
            .OrderByDescending(s => s.Enabled)
            .ThenBy(s => s.ServerId)
            .Select(s => s.ServerId)
            .FirstOrDefaultAsync();

        return View("Edit", new TagForm
        {
            DeviceKey = string.IsNullOrWhiteSpace(defaultServerId) ? "CCS" : defaultServerId
        });
    }

    public async Task<IActionResult> Edit(long id)
    {
        var t = await _db.TagMaster.FindAsync(id);
        if (t is null) return NotFound();
        var c = await _db.TagConfiguration.FirstOrDefaultAsync(x => x.TagKey == t.TagKey);
        await LoadDeviceOptionsAsync(t.DeviceKey);
        return View(new TagForm
        {
            Id = t.Id, TagKey = t.TagKey ?? "", DeviceKey = t.DeviceKey, Name = t.Name, NodeId = t.NodeId,
            DataType = t.DataType, Units = t.Units, Enabled = t.Enabled,
            Historize = c?.Historize ?? false,
            Mode = c?.Mode ?? AcquisitionMode.Subscription,
            SamplingIntervalMs = c?.SamplingIntervalMs ?? 1000,
            PublishingIntervalMs = c?.PublishingIntervalMs ?? 1000,
            Deadband = c?.Deadband ?? 0,
            QueueSize = c?.QueueSize ?? 10
        });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CcsAuthPolicies.Engineering)]
    public async Task<IActionResult> Save(TagForm f)
    {
        if (!ModelState.IsValid)
        {
            await LoadDeviceOptionsAsync(f.DeviceKey);
            return View("Edit", f);
        }
        var user = User.Identity?.Name ?? "configui";
        var now = DateTimeOffset.UtcNow;

        var tag = f.Id == 0 ? null : await _db.TagMaster.FindAsync(f.Id);
        if (tag is null)
        {
            if (await _db.TagMaster.AnyAsync(x => x.TagKey == f.TagKey))
            {
                ModelState.AddModelError(nameof(f.TagKey), "That TagKey already exists.");
                await LoadDeviceOptionsAsync(f.DeviceKey);
                return View("Edit", f);
            }
            tag = new TagMaster { CreatedAtUtc = now, CreatedBy = user };
            _db.TagMaster.Add(tag);
        }
        tag.TagKey = f.TagKey; tag.DeviceKey = f.DeviceKey; tag.Name = f.Name; tag.NodeId = f.NodeId;
        tag.DataType = f.DataType; tag.Units = f.Units; tag.Enabled = f.Enabled;

        // Ensure DeviceMaster maps ServerId -> DeviceKey when selected from configured servers.
        if (!string.IsNullOrWhiteSpace(f.DeviceKey))
        {
            var server = await _db.ServerConfiguration.AsNoTracking()
                .FirstOrDefaultAsync(s => s.ServerId == f.DeviceKey);
            if (server is not null && !await _db.DeviceMaster.AnyAsync(d => d.DeviceKey == f.DeviceKey))
            {
                _db.DeviceMaster.Add(new DeviceMaster
                {
                    DeviceKey = server.ServerId,
                    Name = string.IsNullOrWhiteSpace(server.Name) ? server.ServerId : server.Name,
                    ServerId = server.ServerId,
                    Enabled = true,
                    CreatedAtUtc = now,
                    CreatedBy = user
                });
            }
        }

        var cfg = await _db.TagConfiguration.FirstOrDefaultAsync(x => x.TagKey == f.TagKey);
        if (cfg is null)
        {
            cfg = new TagConfiguration { TagKey = f.TagKey, HasAlarm = false, CreatedAtUtc = now, CreatedBy = user };
            _db.TagConfiguration.Add(cfg);
        }
        cfg.Mode = f.Mode; cfg.SamplingIntervalMs = f.SamplingIntervalMs;
        cfg.PublishingIntervalMs = f.PublishingIntervalMs; cfg.Deadband = f.Deadband;
        cfg.QueueSize = f.QueueSize; cfg.Enabled = f.Enabled; cfg.Historize = f.Historize;

        await _db.SaveChangesAsync();
        TempData["ok"] = $"Tag '{f.TagKey}' saved.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CcsAuthPolicies.Engineering)]
    public async Task<IActionResult> Delete(long id)
    {
        var t = await _db.TagMaster.FindAsync(id);
        if (t is not null)
        {
            var c = await _db.TagConfiguration.FirstOrDefaultAsync(x => x.TagKey == t.TagKey);
            if (c is not null) _db.Remove(c);
            _db.Remove(t);
            await _db.SaveChangesAsync();
            TempData["ok"] = "Tag deleted.";
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CcsAuthPolicies.Engineering)]
    public async Task<IActionResult> Toggle(long id)
    {
        var tag = await _db.TagMaster.FindAsync(id);
        if (tag is null) return NotFound();

        tag.Enabled = !tag.Enabled;
        var cfg = await _db.TagConfiguration.FirstOrDefaultAsync(x => x.TagKey == tag.TagKey);
        if (cfg is not null)
        {
            cfg.Enabled = tag.Enabled;
        }
        await _db.SaveChangesAsync();

        if (Request.Headers["Accept"].ToString().Contains("application/json") ||
            Request.Headers["X-Requested-With"] == "XMLHttpRequest")
        {
            return Json(new { success = true, enabled = tag.Enabled });
        }

        TempData["ok"] = $"Tag '{tag.TagKey}' {(tag.Enabled ? "enabled" : "disabled")}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> ExportCsv()
    {
        var tags = await _db.TagMaster.AsNoTracking().OrderBy(t => t.TagKey).ToListAsync();
        var configs = await _db.TagConfiguration.AsNoTracking().ToListAsync();
        var cfgs = configs
            .Where(x => !string.IsNullOrEmpty(x.TagKey))
            .GroupBy(x => x.TagKey, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var sb = new StringBuilder();
        sb.AppendLine("TagKey,DeviceKey,Name,NodeId,DataType,Units,Enabled,Mode,SamplingIntervalMs,PublishingIntervalMs,Deadband,QueueSize,Historize");

        foreach (var t in tags)
        {
            TagConfiguration? c = null;
            if (!string.IsNullOrEmpty(t.TagKey)) cfgs.TryGetValue(t.TagKey, out c);
            sb.AppendLine(string.Join(",",
                EscapeCsv(t.TagKey),
                EscapeCsv(t.DeviceKey),
                EscapeCsv(t.Name),
                EscapeCsv(t.NodeId),
                t.DataType.ToString(),
                EscapeCsv(t.Units ?? ""),
                t.Enabled ? "true" : "false",
                c?.Mode.ToString() ?? "Subscription",
                c?.SamplingIntervalMs.ToString() ?? "1000",
                c?.PublishingIntervalMs.ToString() ?? "1000",
                c?.Deadband.ToString(CultureInfo.InvariantCulture) ?? "0",
                c?.QueueSize.ToString() ?? "10",
                c?.Historize == true ? "true" : "false"
            ));
        }

        var bytes = Encoding.UTF8.GetBytes(sb.ToString());
        return File(bytes, "text/csv", $"tags_{DateTime.UtcNow:yyyyMMdd_HHmmss}.csv");
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CcsAuthPolicies.Engineering)]
    [RequestFormLimits(MultipartBodyLengthLimit = 10_485_760)]
    public async Task<IActionResult> ImportCsv(IFormFile? file)
    {
        if (file is null || file.Length == 0 ||
            !Path.GetExtension(file.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase))
        {
            TempData["err"] = "Please select a valid .csv file (max 10 MB) to import.";
            return RedirectToAction(nameof(Index));
        }

        var user = User.Identity?.Name ?? "configui";
        var now = DateTimeOffset.UtcNow;
        int added = 0, updated = 0, skipped = 0;

        using var reader = new StreamReader(file.OpenReadStream(), Encoding.UTF8);
        string? header = await reader.ReadLineAsync();
        if (header is null)
        {
            TempData["err"] = "The uploaded file is empty.";
            return RedirectToAction(nameof(Index));
        }

        while (!reader.EndOfStream)
        {
            var line = await reader.ReadLineAsync();
            if (string.IsNullOrWhiteSpace(line)) continue;

            var parts = ParseCsvLine(line);
            if (parts.Count < 4) { skipped++; continue; }

            var tagKey = parts[0].Trim();
            if (string.IsNullOrEmpty(tagKey)) { skipped++; continue; }

            var deviceKey = parts.Count > 1 && !string.IsNullOrWhiteSpace(parts[1]) ? parts[1].Trim() : "CCS";
            var name = parts.Count > 2 ? parts[2].Trim() : tagKey;
            var nodeId = parts.Count > 3 ? parts[3].Trim() : "";
            Enum.TryParse<TagDataType>(parts.Count > 4 ? parts[4].Trim() : "Double", true, out var dataType);
            var units = parts.Count > 5 && !string.IsNullOrWhiteSpace(parts[5]) ? parts[5].Trim() : null;
            bool enabled = parts.Count <= 6 || !bool.TryParse(parts[6].Trim(), out var en) || en;

            Enum.TryParse<AcquisitionMode>(parts.Count > 7 ? parts[7].Trim() : "Subscription", true, out var mode);
            int sampling = parts.Count > 8 && int.TryParse(parts[8].Trim(), out var s) ? s : 1000;
            int publishing = parts.Count > 9 && int.TryParse(parts[9].Trim(), out var p) ? p : 1000;
            double deadband = parts.Count > 10 && double.TryParse(parts[10].Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var db) ? db : 0;
            int queueSize = parts.Count > 11 && int.TryParse(parts[11].Trim(), out var qs) ? qs : 10;
            bool historize = parts.Count > 12 && bool.TryParse(parts[12].Trim(), out var h) && h;

            var tag = await _db.TagMaster.FirstOrDefaultAsync(x => x.TagKey == tagKey);
            if (tag is null)
            {
                tag = new TagMaster
                {
                    TagKey = tagKey,
                    DeviceKey = deviceKey,
                    Name = name,
                    NodeId = nodeId,
                    DataType = dataType,
                    Units = units,
                    Enabled = enabled,
                    CreatedAtUtc = now,
                    CreatedBy = user
                };
                _db.TagMaster.Add(tag);
                added++;
            }
            else
            {
                tag.DeviceKey = deviceKey;
                tag.Name = name;
                tag.NodeId = nodeId;
                tag.DataType = dataType;
                tag.Units = units;
                tag.Enabled = enabled;
                updated++;
            }

            var cfg = await _db.TagConfiguration.FirstOrDefaultAsync(x => x.TagKey == tagKey);
            if (cfg is null)
            {
                cfg = new TagConfiguration
                {
                    TagKey = tagKey,
                    Mode = mode,
                    SamplingIntervalMs = sampling,
                    PublishingIntervalMs = publishing,
                    Deadband = deadband,
                    QueueSize = queueSize,
                    HasAlarm = false,
                    Enabled = enabled,
                    Historize = historize,
                    CreatedAtUtc = now,
                    CreatedBy = user
                };
                _db.TagConfiguration.Add(cfg);
            }
            else
            {
                cfg.Mode = mode;
                cfg.SamplingIntervalMs = sampling;
                cfg.PublishingIntervalMs = publishing;
                cfg.Deadband = deadband;
                cfg.QueueSize = queueSize;
                cfg.Enabled = enabled;
                cfg.Historize = historize;
            }
        }

        await _db.SaveChangesAsync();
        TempData["ok"] = $"CSV Import successful: {added} added, {updated} updated{(skipped > 0 ? $", {skipped} skipped" : "")}.";
        return RedirectToAction(nameof(Index));
    }

    private static string EscapeCsv(string? val)
    {
        if (string.IsNullOrEmpty(val)) return "";
        val = DomainValidation.SanitizeSpreadsheetCell(val);
        if (val.Contains(',') || val.Contains('"') || val.Contains('\n') || val.Contains('\r'))
            return $"\"{val.Replace("\"", "\"\"")}\"";
        return val;
    }

    private static List<string> ParseCsvLine(string line)
    {
        var result = new List<string>();
        bool inQuotes = false;
        var cur = new StringBuilder();

        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (c == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    cur.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (c == ',' && !inQuotes)
            {
                result.Add(cur.ToString());
                cur.Clear();
            }
            else
            {
                cur.Append(c);
            }
        }
        result.Add(cur.ToString());
        return result;
    }

    #region OPC Tag Browser Actions

    [HttpGet]
    public async Task<IActionResult> GetBrowseServers()
    {
        var configured = await _db.ServerConfiguration
            .AsNoTracking()
            .Where(x => x.Enabled)
            .Select(s => new
            {
                serverId = s.ServerId,
                name = s.Name,
                protocol = s.Protocol,
                endpointUrl = s.EndpointUrl ?? "",
                vendor = "Configured Server",
                isAvailable = true
            })
            .ToListAsync();

        var daServers = await _browseService.GetAvailableDaServersAsync();

        return Json(new
        {
            success = true,
            configuredServers = configured,
            systemDaServers = daServers.Select(d => new
            {
                serverId = d.ServerId,
                name = d.Name,
                protocol = "OpcDa",
                endpointUrl = d.EndpointUrl,
                vendor = d.Vendor,
                isAvailable = d.IsAvailable
            })
        });
    }

    [HttpGet]
    public async Task<IActionResult> BrowseNodes(string? protocol, string? server, string? path, bool recursive = false)
    {
        var proto = (protocol ?? "opc-ua").ToLowerInvariant();
        var targetServer = server?.Trim() ?? "";

        // If server corresponds to a ServerId, resolve EndpointUrl
        if (!string.IsNullOrEmpty(targetServer))
        {
            var foundCfg = await _db.ServerConfiguration
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.ServerId == targetServer);

            if (foundCfg != null)
            {
                targetServer = foundCfg.EndpointUrl ?? "";
                if (foundCfg.Protocol.Contains("Da", StringComparison.OrdinalIgnoreCase))
                    proto = "opc-da";
                else if (foundCfg.Protocol.Contains("Ua", StringComparison.OrdinalIgnoreCase))
                    proto = "opc-ua";
            }
        }

        try
        {
            IReadOnlyList<OpcBrowseNode> nodes;

            if (proto.Contains("da"))
            {
                var progId = string.IsNullOrEmpty(targetServer) ? "Matrikon.OPC.Simulation" : targetServer;
                nodes = await _browseService.BrowseDaAsync(progId, path, recursive);
            }
            else
            {
                var endpoint = string.IsNullOrEmpty(targetServer) ? "opc.tcp://localhost:4840" : targetServer;
                nodes = await _browseService.BrowseUaAsync(endpoint, path, recursive);
            }

            return Json(new { success = true, nodes });
        }
        catch (Exception ex)
        {
            return Json(new { success = false, message = ex.Message, nodes = Array.Empty<OpcBrowseNode>() });
        }
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CcsAuthPolicies.Engineering)]
    public async Task<IActionResult> BatchImportTags([FromBody] List<TagForm> tags)
    {
        if (tags == null || tags.Count == 0)
            return Json(new { success = false, message = "No tags provided for import." });

        var user = User.Identity?.Name ?? "configui";
        var now = DateTimeOffset.UtcNow;
        int importedCount = 0;
        int skippedCount = 0;

        foreach (var t in tags)
        {
            if (string.IsNullOrWhiteSpace(t.TagKey) || string.IsNullOrWhiteSpace(t.NodeId))
            {
                skippedCount++;
                continue;
            }

            var existing = await _db.TagMaster.FirstOrDefaultAsync(x => x.TagKey == t.TagKey);
            if (existing != null)
            {
                // Update existing
                existing.Name = string.IsNullOrWhiteSpace(t.Name) ? existing.Name : t.Name;
                existing.NodeId = t.NodeId;
                existing.DataType = t.DataType;
                existing.Units = t.Units ?? existing.Units;
                existing.Enabled = t.Enabled;
            }
            else
            {
                _db.TagMaster.Add(new TagMaster
                {
                    TagKey = t.TagKey,
                    DeviceKey = string.IsNullOrWhiteSpace(t.DeviceKey) ? "CCS" : t.DeviceKey,
                    Name = string.IsNullOrWhiteSpace(t.Name) ? t.TagKey : t.Name,
                    NodeId = t.NodeId,
                    DataType = t.DataType,
                    Units = t.Units,
                    Enabled = t.Enabled,
                    CreatedAtUtc = now,
                    CreatedBy = user
                });
            }

            var cfg = await _db.TagConfiguration.FirstOrDefaultAsync(x => x.TagKey == t.TagKey);
            if (cfg == null)
            {
                _db.TagConfiguration.Add(new TagConfiguration
                {
                    TagKey = t.TagKey,
                    Historize = t.Historize,
                    HasAlarm = false,
                    Enabled = t.Enabled,
                    Mode = t.Mode,
                    SamplingIntervalMs = t.SamplingIntervalMs > 0 ? t.SamplingIntervalMs : 1000,
                    PublishingIntervalMs = t.PublishingIntervalMs > 0 ? t.PublishingIntervalMs : 1000,
                    Deadband = t.Deadband,
                    QueueSize = t.QueueSize > 0 ? t.QueueSize : 10,
                    CreatedAtUtc = now,
                    CreatedBy = user
                });
            }

            importedCount++;
        }

        await _db.SaveChangesAsync();
        return Json(new { success = true, importedCount, skippedCount, message = $"Successfully imported {importedCount} tag(s)." });
    }

    #endregion

    #region WinCC Explorer Export (.txt / .xlsx) Import

    public sealed class WinCcConnectionCommitDto
    {
        public bool Selected { get; set; }
        public string SourceName { get; set; } = "";
        public string ServerId { get; set; } = "";
        public string Name { get; set; } = "";
        public string Protocol { get; set; } = "S7";
        public string EndpointUrl { get; set; } = "";
        public int PollIntervalMs { get; set; } = 1000;
        public int ReconnectDelayMs { get; set; } = 5000;
        public bool Enabled { get; set; } = true;
        public bool CreateDeviceMaster { get; set; } = true;
        public string? Description { get; set; }
    }

    public sealed class WinCcTagCommitDto
    {
        public string TagKey { get; set; } = "";
        public string DeviceKey { get; set; } = "CCS";
        public string Name { get; set; } = "";
        public string NodeId { get; set; } = "";
        [System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
        public TagDataType DataType { get; set; } = TagDataType.Double;
        public string? Units { get; set; }
        public bool Enabled { get; set; } = true;
        public bool Historize { get; set; } = false;
        [System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
        public AcquisitionMode Mode { get; set; } = AcquisitionMode.Polling;
        public int SamplingIntervalMs { get; set; } = 1000;
        public int PublishingIntervalMs { get; set; } = 1000;
        public double Deadband { get; set; }
        public int QueueSize { get; set; } = 10;
    }

    public sealed class WinCcCommitRequest
    {
        public bool OverwriteExisting { get; set; } = true;
        public List<WinCcConnectionCommitDto> Connections { get; set; } = new();
        public List<WinCcTagCommitDto> Tags { get; set; } = new();
    }

    [HttpGet]
    [Authorize(Policy = CcsAuthPolicies.Engineering)]
    public async Task<IActionResult> ImportWinCc()
    {
        await PrepareImportWinCcViewBagAsync();
        return View(new WinCcTagExportParseResult { Success = false, Message = string.Empty });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CcsAuthPolicies.Engineering)]
    [RequestFormLimits(MultipartBodyLengthLimit = 52428800)]
    public async Task<IActionResult> ImportWinCcPreview(IFormFile? file)
    {
        await PrepareImportWinCcViewBagAsync();

        var ext = file is not null ? Path.GetExtension(file.FileName) : "";
        if (file is null || file.Length == 0 ||
            (!ext.Equals(".txt", StringComparison.OrdinalIgnoreCase) && !ext.Equals(".xlsx", StringComparison.OrdinalIgnoreCase)))
        {
            return View("ImportWinCc", new WinCcTagExportParseResult
            {
                Success = false,
                Message = "Please select a valid WinCC Explorer export file (.txt or .xlsx)."
            });
        }

        using var stream = file.OpenReadStream();
        var parsed = _winCcParser.Parse(stream, file.FileName);
        return View("ImportWinCc", parsed);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CcsAuthPolicies.Engineering)]
    public async Task<IActionResult> ImportWinCcCommit([FromBody] WinCcCommitRequest? req)
    {
        if (req == null)
            return Json(new { success = false, message = "Invalid request payload." });

        var selectedConns = (req.Connections ?? new()).Where(c => c.Selected && !string.IsNullOrWhiteSpace(c.ServerId)).ToList();
        var selectedTags = req.Tags ?? new();

        if (selectedConns.Count == 0 && selectedTags.Count == 0)
            return Json(new { success = false, message = "Select at least one connection or tag to create." });

        var user = User.Identity?.Name ?? "configui";
        var now = DateTimeOffset.UtcNow;

        int connsAdded = 0, connsUpdated = 0, devicesAdded = 0;
        int tagsAdded = 0, tagsUpdated = 0, skipped = 0;

        try
        {
            var strategy = _db.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                _db.ChangeTracker.Clear();
                connsAdded = connsUpdated = devicesAdded = tagsAdded = tagsUpdated = skipped = 0;

                await using var tx = await _db.Database.BeginTransactionAsync();

                var existingServers = await _db.ServerConfiguration
                    .ToDictionaryAsync(s => s.ServerId, StringComparer.OrdinalIgnoreCase);
                var existingDevices = await _db.DeviceMaster
                    .ToDictionaryAsync(d => d.DeviceKey, StringComparer.OrdinalIgnoreCase);

        foreach (var c in selectedConns)
        {
            var serverId = c.ServerId.Trim();
            var name = string.IsNullOrWhiteSpace(c.Name) ? serverId : c.Name.Trim();
            var protocol = string.IsNullOrWhiteSpace(c.Protocol) ? "S7" : c.Protocol.Trim();

            if (existingServers.TryGetValue(serverId, out var existingSrv))
            {
                if (req.OverwriteExisting)
                {
                    existingSrv.Name = name;
                    existingSrv.Protocol = protocol;
                    existingSrv.EndpointUrl = string.IsNullOrWhiteSpace(c.EndpointUrl) ? null : c.EndpointUrl.Trim();
                    existingSrv.PollIntervalMs = c.PollIntervalMs > 0 ? c.PollIntervalMs : 1000;
                    existingSrv.ReconnectDelayMs = c.ReconnectDelayMs > 0 ? c.ReconnectDelayMs : 5000;
                    existingSrv.Enabled = c.Enabled;
                    if (!string.IsNullOrWhiteSpace(c.Description)) existingSrv.Description = c.Description.Trim();
                    existingSrv.ModifiedAtUtc = now;
                    existingSrv.ModifiedBy = user;
                    connsUpdated++;
                }
            }
            else
            {
                var srv = new ServerConfiguration
                {
                    ServerId = serverId,
                    Name = name,
                    Protocol = protocol,
                    EndpointUrl = string.IsNullOrWhiteSpace(c.EndpointUrl) ? null : c.EndpointUrl.Trim(),
                    PollIntervalMs = c.PollIntervalMs > 0 ? c.PollIntervalMs : 1000,
                    ReconnectDelayMs = c.ReconnectDelayMs > 0 ? c.ReconnectDelayMs : 5000,
                    Enabled = c.Enabled,
                    Description = string.IsNullOrWhiteSpace(c.Description) ? "Imported from WinCC Explorer export" : c.Description.Trim(),
                    CreatedAtUtc = now,
                    CreatedBy = user
                };
                _db.ServerConfiguration.Add(srv);
                existingServers[serverId] = srv;
                connsAdded++;
            }

            if (c.CreateDeviceMaster && !existingDevices.ContainsKey(serverId))
            {
                var dev = new DeviceMaster
                {
                    DeviceKey = serverId,
                    Name = name,
                    ServerId = serverId,
                    Description = "WinCC Connection Device",
                    Enabled = c.Enabled,
                    CreatedAtUtc = now,
                    CreatedBy = user
                };
                _db.DeviceMaster.Add(dev);
                existingDevices[serverId] = dev;
                devicesAdded++;
            }
        }

        if (selectedTags.Count > 0)
        {
            var requestedKeys = selectedTags
                .Where(t => !string.IsNullOrWhiteSpace(t.TagKey))
                .Select(t => t.TagKey.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var existingTags = await _db.TagMaster
                .Where(t => t.TagKey != null && requestedKeys.Contains(t.TagKey))
                .ToDictionaryAsync(t => t.TagKey!, StringComparer.OrdinalIgnoreCase);

            var existingCfgs = await _db.TagConfiguration
                .Where(c => requestedKeys.Contains(c.TagKey))
                .ToDictionaryAsync(c => c.TagKey, StringComparer.OrdinalIgnoreCase);

            foreach (var t in selectedTags)
            {
                var tagKey = (t.TagKey ?? string.Empty).Trim();
                var nodeId = (t.NodeId ?? string.Empty).Trim();
                if (string.IsNullOrEmpty(tagKey) || string.IsNullOrEmpty(nodeId))
                {
                    skipped++;
                    continue;
                }

                var deviceKey = string.IsNullOrWhiteSpace(t.DeviceKey) ? "CCS" : t.DeviceKey.Trim();
                var dispName = string.IsNullOrWhiteSpace(t.Name) ? tagKey : t.Name.Trim();

                if (!existingDevices.ContainsKey(deviceKey) && existingServers.TryGetValue(deviceKey, out var srvForDev))
                {
                    var dev = new DeviceMaster
                    {
                        DeviceKey = deviceKey,
                        Name = string.IsNullOrWhiteSpace(srvForDev.Name) ? deviceKey : srvForDev.Name,
                        ServerId = srvForDev.ServerId,
                        Enabled = true,
                        CreatedAtUtc = now,
                        CreatedBy = user
                    };
                    _db.DeviceMaster.Add(dev);
                    existingDevices[deviceKey] = dev;
                    devicesAdded++;
                }

                if (existingTags.TryGetValue(tagKey, out var existingTag))
                {
                    if (!req.OverwriteExisting)
                    {
                        skipped++;
                        continue;
                    }

                    existingTag.DeviceKey = deviceKey;
                    existingTag.Name = dispName;
                    existingTag.NodeId = nodeId;
                    existingTag.DataType = t.DataType;
                    existingTag.Units = string.IsNullOrWhiteSpace(t.Units) ? existingTag.Units : t.Units.Trim();
                    existingTag.Enabled = t.Enabled;
                    tagsUpdated++;
                }
                else
                {
                    var newTag = new TagMaster
                    {
                        TagKey = tagKey,
                        DeviceKey = deviceKey,
                        Name = dispName,
                        NodeId = nodeId,
                        DataType = t.DataType,
                        Units = string.IsNullOrWhiteSpace(t.Units) ? null : t.Units.Trim(),
                        Enabled = t.Enabled,
                        CreatedAtUtc = now,
                        CreatedBy = user
                    };
                    _db.TagMaster.Add(newTag);
                    existingTags[tagKey] = newTag;
                    tagsAdded++;
                }

                if (existingCfgs.TryGetValue(tagKey, out var existingCfg))
                {
                    if (req.OverwriteExisting)
                    {
                        existingCfg.Mode = t.Mode;
                        existingCfg.SamplingIntervalMs = t.SamplingIntervalMs > 0 ? t.SamplingIntervalMs : 1000;
                        existingCfg.PublishingIntervalMs = t.PublishingIntervalMs > 0 ? t.PublishingIntervalMs : 1000;
                        existingCfg.Deadband = t.Deadband;
                        existingCfg.QueueSize = t.QueueSize > 0 ? t.QueueSize : 10;
                        existingCfg.Enabled = t.Enabled;
                        existingCfg.Historize = t.Historize;
                    }
                }
                else
                {
                    var newCfg = new TagConfiguration
                    {
                        TagKey = tagKey,
                        Mode = t.Mode,
                        SamplingIntervalMs = t.SamplingIntervalMs > 0 ? t.SamplingIntervalMs : 1000,
                        PublishingIntervalMs = t.PublishingIntervalMs > 0 ? t.PublishingIntervalMs : 1000,
                        Deadband = t.Deadband,
                        QueueSize = t.QueueSize > 0 ? t.QueueSize : 10,
                        HasAlarm = false,
                        Enabled = t.Enabled,
                        Historize = t.Historize,
                        CreatedAtUtc = now,
                        CreatedBy = user
                    };
                    _db.TagConfiguration.Add(newCfg);
                    existingCfgs[tagKey] = newCfg;
                }
            }
        }

                await _db.SaveChangesAsync();
                await tx.CommitAsync();
            });
        }
        catch (Exception ex)
        {
            return Json(new { success = false, message = ex.GetBaseException().Message });
        }

        var summary = $"WinCC Import complete: {connsAdded} server(s) added, {connsUpdated} updated" +
                      (devicesAdded > 0 ? $", {devicesAdded} device(s) added" : "") +
                      $" · {tagsAdded} tag(s) added, {tagsUpdated} updated" +
                      (skipped > 0 ? $", {skipped} skipped" : "") + ".";

        TempData["ok"] = summary;
        return Json(new
        {
            success = true,
            message = summary,
            connectionsAdded = connsAdded,
            connectionsUpdated = connsUpdated,
            devicesAdded,
            tagsAdded,
            tagsUpdated,
            skipped,
            redirectUrl = Url.Action(nameof(Index))
        });
    }

    private async Task PrepareImportWinCcViewBagAsync()
    {
        await LoadDeviceOptionsAsync();
        var serverIds = await _db.ServerConfiguration.AsNoTracking()
            .Select(s => s.ServerId)
            .ToListAsync();
        var tagKeys = await _db.TagMaster.AsNoTracking()
            .Where(t => t.TagKey != null)
            .Select(t => t.TagKey!)
            .ToListAsync();

        ViewBag.ExistingServerIdsJson = System.Text.Json.JsonSerializer.Serialize(serverIds);
        ViewBag.ExistingTagKeysJson = System.Text.Json.JsonSerializer.Serialize(tagKeys);
        ViewBag.Protocols = Enum.GetNames<OpcProtocol>();
    }

    #endregion
}
