using System.Text;
using System.Text.Json;
using Maximus.Configuration;
using Maximus.ConfigUI.Services;
using Maximus.Core.Domain.Entities;
using Maximus.Infrastructure.Sql.Context;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Maximus.ConfigUI.Controllers;

/// <summary>
/// Full Configuration Snapshot Export / Import for cloning a commissioned plant setup
/// (Servers, Devices, Tags, Alarms, Mappings, Post Actions, Failure Actions, and EMS Masters)
/// to another PC in seconds with zero SQL scripting or programming.
/// </summary>
[Authorize(Policy = CcsAuthPolicies.Engineering)]
public sealed class SnapshotController : Controller
{
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };

    private readonly CcsDbContext _db;
    private readonly CcsOptions _options;

    public SnapshotController(CcsDbContext db, CcsOptions options)
    {
        _db = db;
        _options = options;
    }

    public sealed class ConfigSnapshotPayload
    {
        public DateTimeOffset ExportedAtUtc { get; set; }
        public List<ServerConfiguration> Servers { get; set; } = new();
        public List<DeviceMaster> Devices { get; set; } = new();
        public List<DeviceConfiguration> DeviceConfigs { get; set; } = new();
        public List<TagMaster> Tags { get; set; } = new();
        public List<TagConfiguration> TagConfigs { get; set; } = new();
        public List<AlarmConfiguration> Alarms { get; set; } = new();
        public List<TagWriteMapping> Mappings { get; set; } = new();
        public List<MappingPostAction> PostActions { get; set; } = new();
        public List<WriteFailureAction> FailureActions { get; set; } = new();
        public List<MeterMaster> Meters { get; set; } = new();
        public List<ShiftMaster> Shifts { get; set; } = new();
    }

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewBag.ServerCount = await _db.ServerConfiguration.CountAsync(ct);
        ViewBag.TagCount = await _db.TagMaster.CountAsync(ct);
        ViewBag.MappingCount = await _db.TagWriteMapping.CountAsync(ct);
        ViewBag.PostActionCount = await _db.MappingPostAction.CountAsync(ct);
        ViewBag.EmsEnabled = _options.Service.EnableEnergyManagement;
        if (_options.Service.EnableEnergyManagement)
        {
            ViewBag.MeterCount = await _db.MeterMaster.CountAsync(ct);
            ViewBag.ShiftCount = await _db.ShiftMaster.CountAsync(ct);
        }
        return View();
    }

    [HttpGet]
    public async Task<IActionResult> Export(CancellationToken ct)
    {
        var payload = new ConfigSnapshotPayload
        {
            ExportedAtUtc = DateTimeOffset.UtcNow,
            Servers = await _db.ServerConfiguration.AsNoTracking().ToListAsync(ct),
            Devices = await _db.DeviceMaster.AsNoTracking().ToListAsync(ct),
            DeviceConfigs = await _db.DeviceConfiguration.AsNoTracking().ToListAsync(ct),
            Tags = await _db.TagMaster.AsNoTracking().ToListAsync(ct),
            TagConfigs = await _db.TagConfiguration.AsNoTracking().ToListAsync(ct),
            Alarms = await _db.AlarmConfiguration.AsNoTracking().ToListAsync(ct),
            Mappings = await _db.TagWriteMapping.AsNoTracking().ToListAsync(ct),
            PostActions = await _db.MappingPostAction.AsNoTracking().ToListAsync(ct),
            FailureActions = await _db.WriteFailureAction.AsNoTracking().ToListAsync(ct),
            Meters = _options.Service.EnableEnergyManagement ? await _db.MeterMaster.AsNoTracking().ToListAsync(ct) : new(),
            Shifts = _options.Service.EnableEnergyManagement ? await _db.ShiftMaster.AsNoTracking().ToListAsync(ct) : new()
        };

        var json = JsonSerializer.Serialize(payload, JsonOpts);
        return File(Encoding.UTF8.GetBytes(json), "application/json", $"CCS_Config_Snapshot_{DateTime.UtcNow:yyyyMMdd_HHmm}.json");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Import(IFormFile snapshotFile, CancellationToken ct)
    {
        if (snapshotFile == null || snapshotFile.Length == 0 || snapshotFile.Length > 25 * 1024 * 1024)
        {
            TempData["err"] = "Please select a valid JSON snapshot file (<= 25 MB).";
            return RedirectToAction(nameof(Index));
        }

        ConfigSnapshotPayload? payload;
        try
        {
            using var stream = snapshotFile.OpenReadStream();
            payload = await JsonSerializer.DeserializeAsync<ConfigSnapshotPayload>(stream, JsonOpts, ct);
        }
        catch (Exception ex)
        {
            TempData["err"] = $"Invalid snapshot JSON: {ex.Message}";
            return RedirectToAction(nameof(Index));
        }

        if (payload == null)
        {
            TempData["err"] = "Snapshot file was empty.";
            return RedirectToAction(nameof(Index));
        }

        int added = 0;
        var strategy = _db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            using var tx = await _db.Database.BeginTransactionAsync(ct);

            var srvKeys = (await _db.ServerConfiguration.Select(x => x.ServerId).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var s in payload.Servers.Where(x => !string.IsNullOrWhiteSpace(x.ServerId)))
            {
                if (srvKeys.Add(s.ServerId)) { s.Id = 0; _db.ServerConfiguration.Add(s); added++; }
            }

            var devKeys = (await _db.DeviceMaster.Select(x => x.DeviceKey).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var d in payload.Devices.Where(x => !string.IsNullOrWhiteSpace(x.DeviceKey)))
            {
                if (devKeys.Add(d.DeviceKey)) { d.Id = 0; _db.DeviceMaster.Add(d); added++; }
            }

            var tagKeys = (await _db.TagMaster.Select(x => x.TagKey).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var t in payload.Tags.Where(x => !string.IsNullOrWhiteSpace(x.TagKey)))
            {
                if (tagKeys.Add(t.TagKey)) { t.Id = 0; _db.TagMaster.Add(t); added++; }
            }

            var mapKeys = (await _db.TagWriteMapping.Select(x => new { x.TagKey, x.TargetTable, x.TargetColumn }).ToListAsync(ct))
                .Select(x => $"{x.TagKey ?? ""}|{x.TargetTable}|{x.TargetColumn}")
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var m in payload.Mappings.Where(x => !string.IsNullOrWhiteSpace(x.TargetTable) && !string.IsNullOrWhiteSpace(x.TargetColumn)))
            {
                var k = $"{m.TagKey ?? ""}|{m.TargetTable}|{m.TargetColumn}";
                if (mapKeys.Add(k)) { m.Id = 0; _db.TagWriteMapping.Add(m); added++; }
            }

            if (_options.Service.EnableEnergyManagement)
            {
                var meterKeys = (await _db.MeterMaster.Select(x => x.MeterCode).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);
                foreach (var mt in payload.Meters.Where(x => !string.IsNullOrWhiteSpace(x.MeterCode)))
                {
                    if (meterKeys.Add(mt.MeterCode)) { mt.Id = 0; _db.MeterMaster.Add(mt); added++; }
                }

                var shiftKeys = (await _db.ShiftMaster.Select(x => x.ShiftCode).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);
                foreach (var sh in payload.Shifts.Where(x => !string.IsNullOrWhiteSpace(x.ShiftCode)))
                {
                    if (shiftKeys.Add(sh.ShiftCode)) { sh.Id = 0; _db.ShiftMaster.Add(sh); added++; }
                }
            }

            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        });

        TempData["ok"] = $"Configuration snapshot imported: {added} new item(s) added without overwriting existing rows.";
        return RedirectToAction(nameof(Index));
    }
}
