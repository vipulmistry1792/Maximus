using System.Globalization;
using System.Text;
using Maximus.Configuration;
using Maximus.ConfigUI.Services;
using Maximus.Core.Domain.Entities;
using Maximus.Infrastructure.Sql.Context;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Maximus.ConfigUI.Controllers;

/// <summary>
/// Feature-gated Energy Management System (EMS) module:
/// - MeterMaster (maps Meter_001..Meter_1000 to actual names, capacity, department, RS-485 gateway/slave ID)
/// - ShiftMaster (customer-defined shift schedules with midnight-crossing support)
/// - 1,000-meter Modbus fleet CSV generator & ready-to-use Day-wise / Shift-wise SQL templates
///
/// Activated only when Ccs:Service:EnableEnergyManagement = true.
/// </summary>
[Authorize(Policy = CcsAuthPolicies.View)]
public sealed class EnergyController : Controller
{
    private readonly CcsDbContext _db;
    private readonly CcsOptions _options;
    private readonly ModbusFleetProvisioner _provisioner;
    private readonly EnergyAnalyticsService _analytics;

    public EnergyController(
        CcsDbContext db,
        CcsOptions options,
        ModbusFleetProvisioner? provisioner = null,
        EnergyAnalyticsService? analytics = null)
    {
        _db = db;
        _options = options;
        _provisioner = provisioner ?? new ModbusFleetProvisioner(db);
        _analytics = analytics ?? new EnergyAnalyticsService(db);
    }

    private IActionResult? GuardEnabled()
    {
        if (_options.Service.EnableEnergyManagement)
            return null;
        return NotFound("Energy Management module is disabled. Set Ccs:Service:EnableEnergyManagement = true to enable.");
    }

    public async Task<IActionResult> Index(string? q = null, int page = 1, string? profile = null, CancellationToken ct = default)
    {
        if (GuardEnabled() is { } blocked) return blocked;

        const int pageSize = 250;
        var metersQuery = _db.MeterMaster.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            metersQuery = metersQuery.Where(m =>
                m.MeterCode.Contains(term) ||
                m.ActualMeterName.Contains(term) ||
                (m.Department != null && m.Department.Contains(term)));
        }

        int totalMeters = await metersQuery.CountAsync(ct);
        int activeMeters = await _db.MeterMaster.AsNoTracking().CountAsync(m => m.IsActive, ct);
        int currentPage = Math.Max(1, page);

        var profiles = await _db.MeterParameterProfile.AsNoTracking()
            .OrderBy(p => p.ProfileName)
            .ToListAsync(ct);

        var selectedProfile = !string.IsNullOrWhiteSpace(profile)
            ? profiles.FirstOrDefault(p => string.Equals(p.ProfileName, profile.Trim(), StringComparison.OrdinalIgnoreCase))
            : profiles.FirstOrDefault();

        ViewBag.Meters = await metersQuery
            .OrderBy(m => m.MeterCode)
            .Skip((currentPage - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);
        ViewBag.TotalMeters = totalMeters;
        ViewBag.ActiveMeters = activeMeters;
        ViewBag.CurrentPage = currentPage;
        ViewBag.TotalPages = Math.Max(1, (int)Math.Ceiling(totalMeters / (double)pageSize));
        ViewBag.SearchQuery = q ?? "";
        ViewBag.Profiles = profiles;
        ViewBag.SelectedProfile = selectedProfile;
        ViewBag.InitialRegistersJson = selectedProfile?.ParametersJson
            ?? System.Text.Json.JsonSerializer.Serialize(FleetProvisionRequest.DefaultRegisters());
        ViewBag.StandardPresetJson = System.Text.Json.JsonSerializer.Serialize(FleetProvisionRequest.DefaultRegisters());
        ViewBag.MinimalPresetJson = System.Text.Json.JsonSerializer.Serialize(FleetProvisionRequest.MinimalBillingRegisters());
        ViewBag.AdvancedPresetJson = System.Text.Json.JsonSerializer.Serialize(FleetProvisionRequest.AdvancedPerPhaseRegisters());

        ViewBag.Shifts = (await _db.ShiftMaster.AsNoTracking()
            .ToListAsync(ct))
            .OrderBy(s => s.StartTime)
            .ToList();

        return View();
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CcsAuthPolicies.Engineering)]
    public async Task<IActionResult> SaveMeter(
        long id,
        string meterCode,
        string actualMeterName,
        decimal? capacityKw,
        decimal? capacityKva,
        string? department,
        string? panelLocation,
        string? converterIp,
        int? slaveId,
        string? ctRatio,
        string? targetTable,
        string? profileName = null,
        decimal? minPowerFactor = 0.90m,
        decimal? maxLoadPercent = 85.0m,
        bool isActive = true,
        CancellationToken ct = default)
    {
        if (GuardEnabled() is { } blocked) return blocked;

        if (string.IsNullOrWhiteSpace(meterCode) || string.IsNullOrWhiteSpace(actualMeterName))
        {
            TempData["err"] = "MeterCode and Actual Meter Name are required.";
            return RedirectToAction(nameof(Index));
        }

        var code = meterCode.Trim();
        var user = User?.Identity?.Name ?? "configui";
        var now = DateTimeOffset.UtcNow;

        if (id > 0)
        {
            var existing = await _db.MeterMaster.FindAsync(new object[] { id }, ct);
            if (existing is null) return NotFound();
            existing.MeterCode = code;
            existing.ActualMeterName = actualMeterName.Trim();
            existing.CapacityKw = capacityKw;
            existing.CapacityKva = capacityKva;
            existing.Department = string.IsNullOrWhiteSpace(department) ? null : department.Trim();
            existing.PanelLocation = string.IsNullOrWhiteSpace(panelLocation) ? null : panelLocation.Trim();
            existing.ConverterIp = string.IsNullOrWhiteSpace(converterIp) ? null : converterIp.Trim();
            existing.SlaveId = slaveId;
            existing.CtRatio = string.IsNullOrWhiteSpace(ctRatio) ? null : ctRatio.Trim();
            existing.TargetTable = string.IsNullOrWhiteSpace(targetTable) ? null : targetTable.Trim();
            existing.ProfileName = string.IsNullOrWhiteSpace(profileName) ? null : profileName.Trim();
            existing.MinPowerFactor = minPowerFactor;
            existing.MaxLoadPercent = maxLoadPercent;
            existing.IsActive = isActive;
            existing.ModifiedAtUtc = now;
            existing.ModifiedBy = user;
        }
        else
        {
            if (await _db.MeterMaster.AnyAsync(m => m.MeterCode == code, ct))
            {
                TempData["err"] = $"MeterCode '{code}' already exists.";
                return RedirectToAction(nameof(Index));
            }
            _db.MeterMaster.Add(new MeterMaster
            {
                MeterCode = code,
                ActualMeterName = actualMeterName.Trim(),
                CapacityKw = capacityKw,
                CapacityKva = capacityKva,
                Department = string.IsNullOrWhiteSpace(department) ? null : department.Trim(),
                PanelLocation = string.IsNullOrWhiteSpace(panelLocation) ? null : panelLocation.Trim(),
                ConverterIp = string.IsNullOrWhiteSpace(converterIp) ? null : converterIp.Trim(),
                SlaveId = slaveId,
                CtRatio = string.IsNullOrWhiteSpace(ctRatio) ? null : ctRatio.Trim(),
                TargetTable = string.IsNullOrWhiteSpace(targetTable) ? null : targetTable.Trim(),
                ProfileName = string.IsNullOrWhiteSpace(profileName) ? null : profileName.Trim(),
                MinPowerFactor = minPowerFactor,
                MaxLoadPercent = maxLoadPercent,
                IsActive = true,
                CreatedAtUtc = now,
                CreatedBy = user
            });
        }

        await _db.SaveChangesAsync(ct);
        TempData["ok"] = $"Saved meter '{code}' ({actualMeterName.Trim()}).";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CcsAuthPolicies.Engineering)]
    public async Task<IActionResult> DeleteMeter(long id, CancellationToken ct)
    {
        if (GuardEnabled() is { } blocked) return blocked;
        var m = await _db.MeterMaster.FindAsync(new object[] { id }, ct);
        if (m != null)
        {
            _db.MeterMaster.Remove(m);
            await _db.SaveChangesAsync(ct);
            TempData["ok"] = $"Deleted meter '{m.MeterCode}'.";
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CcsAuthPolicies.Engineering)]
    public async Task<IActionResult> SaveShift(
        long id,
        string shiftCode,
        string shiftName,
        string startTime,
        string endTime,
        decimal ratePerKwh = 0m,
        decimal co2KgPerKwh = 0.82m,
        string currencySymbol = "₹",
        bool isActive = true,
        CancellationToken ct = default)
    {
        if (GuardEnabled() is { } blocked) return blocked;

        if (string.IsNullOrWhiteSpace(shiftCode) || string.IsNullOrWhiteSpace(shiftName) ||
            !TimeSpan.TryParse(startTime, CultureInfo.InvariantCulture, out var st) ||
            !TimeSpan.TryParse(endTime, CultureInfo.InvariantCulture, out var et))
        {
            TempData["err"] = "Valid ShiftCode, ShiftName, StartTime (HH:mm), and EndTime (HH:mm) are required.";
            return RedirectToAction(nameof(Index));
        }

        bool crossesMidnight = st > et;
        var user = User?.Identity?.Name ?? "configui";
        var now = DateTimeOffset.UtcNow;

        if (id > 0)
        {
            var existing = await _db.ShiftMaster.FindAsync(new object[] { id }, ct);
            if (existing is null) return NotFound();
            existing.ShiftCode = shiftCode.Trim();
            existing.ShiftName = shiftName.Trim();
            existing.StartTime = st;
            existing.EndTime = et;
            existing.CrossesMidnight = crossesMidnight;
            existing.RatePerKwh = ratePerKwh;
            existing.Co2KgPerKwh = co2KgPerKwh;
            existing.CurrencySymbol = string.IsNullOrWhiteSpace(currencySymbol) ? "₹" : currencySymbol.Trim();
            existing.IsActive = isActive;
            existing.ModifiedAtUtc = now;
            existing.ModifiedBy = user;
        }
        else
        {
            var code = shiftCode.Trim();
            if (await _db.ShiftMaster.AnyAsync(s => s.ShiftCode == code, ct))
            {
                TempData["err"] = $"ShiftCode '{code}' already exists.";
                return RedirectToAction(nameof(Index));
            }
            _db.ShiftMaster.Add(new ShiftMaster
            {
                ShiftCode = code,
                ShiftName = shiftName.Trim(),
                StartTime = st,
                EndTime = et,
                CrossesMidnight = crossesMidnight,
                RatePerKwh = ratePerKwh,
                Co2KgPerKwh = co2KgPerKwh,
                CurrencySymbol = string.IsNullOrWhiteSpace(currencySymbol) ? "₹" : currencySymbol.Trim(),
                IsActive = isActive,
                CreatedAtUtc = now,
                CreatedBy = user
            });
        }

        await _db.SaveChangesAsync(ct);
        TempData["ok"] = $"Saved shift '{shiftName.Trim()}' ({st:hh\\:mm} - {et:hh\\:mm}).";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CcsAuthPolicies.Engineering)]
    public async Task<IActionResult> DeleteShift(long id, CancellationToken ct)
    {
        if (GuardEnabled() is { } blocked) return blocked;
        var s = await _db.ShiftMaster.FindAsync(new object[] { id }, ct);
        if (s != null)
        {
            _db.ShiftMaster.Remove(s);
            await _db.SaveChangesAsync(ct);
            TempData["ok"] = $"Deleted shift '{s.ShiftName}'.";
        }
        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// Bulk imports MeterMaster rows from CSV:
    /// MeterCode,ActualMeterName,CapacityKw,CapacityKva,Department,PanelLocation,ConverterIp,SlaveId,CtRatio,TargetTable
    /// </summary>
    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CcsAuthPolicies.Engineering)]
    public async Task<IActionResult> ImportMetersCsv(IFormFile csvFile, CancellationToken ct)
    {
        if (GuardEnabled() is { } blocked) return blocked;
        if (csvFile == null || csvFile.Length == 0 || csvFile.Length > 5 * 1024 * 1024)
        {
            TempData["err"] = "Please upload a valid CSV file (<= 5 MB).";
            return RedirectToAction(nameof(Index));
        }

        using var reader = new StreamReader(csvFile.OpenReadStream(), Encoding.UTF8);
        var existingByCode = await _db.MeterMaster.ToDictionaryAsync(m => m.MeterCode, StringComparer.OrdinalIgnoreCase, ct);
        var user = User?.Identity?.Name ?? "configui";
        var now = DateTimeOffset.UtcNow;
        int added = 0, updated = 0;

        string? line;
        bool first = true;
        while ((line = await reader.ReadLineAsync(ct)) != null)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            var cols = line.Split(',');
            if (first)
            {
                first = false;
                if (cols[0].Trim().Equals("MeterCode", StringComparison.OrdinalIgnoreCase)) continue;
            }
            if (cols.Length < 2) continue;

            var code = cols[0].Trim();
            var name = cols[1].Trim();
            if (string.IsNullOrEmpty(code) || string.IsNullOrEmpty(name)) continue;

            decimal? capKw = cols.Length > 2 && decimal.TryParse(cols[2].Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var kw) ? kw : null;
            decimal? capKva = cols.Length > 3 && decimal.TryParse(cols[3].Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var kva) ? kva : null;
            string? dept = cols.Length > 4 && !string.IsNullOrWhiteSpace(cols[4]) ? cols[4].Trim() : null;
            string? panel = cols.Length > 5 && !string.IsNullOrWhiteSpace(cols[5]) ? cols[5].Trim() : null;
            string? ip = cols.Length > 6 && !string.IsNullOrWhiteSpace(cols[6]) ? cols[6].Trim() : null;
            int? slave = cols.Length > 7 && int.TryParse(cols[7].Trim(), out var sid) ? sid : null;
            string? ctRatio = cols.Length > 8 && !string.IsNullOrWhiteSpace(cols[8]) ? cols[8].Trim() : null;
            string? tbl = cols.Length > 9 && !string.IsNullOrWhiteSpace(cols[9]) ? cols[9].Trim() : null;

            if (existingByCode.TryGetValue(code, out var ex))
            {
                ex.ActualMeterName = name;
                ex.CapacityKw = capKw;
                ex.CapacityKva = capKva;
                ex.Department = dept;
                ex.PanelLocation = panel;
                ex.ConverterIp = ip;
                ex.SlaveId = slave;
                ex.CtRatio = ctRatio;
                ex.TargetTable = tbl;
                ex.ModifiedAtUtc = now;
                ex.ModifiedBy = user;
                updated++;
            }
            else
            {
                var row = new MeterMaster
                {
                    MeterCode = code,
                    ActualMeterName = name,
                    CapacityKw = capKw,
                    CapacityKva = capKva,
                    Department = dept,
                    PanelLocation = panel,
                    ConverterIp = ip,
                    SlaveId = slave,
                    CtRatio = ctRatio,
                    TargetTable = tbl,
                    IsActive = true,
                    CreatedAtUtc = now,
                    CreatedBy = user
                };
                _db.MeterMaster.Add(row);
                existingByCode[code] = row;
                added++;
            }
        }

        await _db.SaveChangesAsync(ct);
        TempData["ok"] = $"MeterMaster CSV import complete: {added} added, {updated} updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> ExportMeterTemplateCsv(CancellationToken ct)
    {
        if (GuardEnabled() is { } blocked) return blocked;
        var sb = new StringBuilder();
        sb.AppendLine("MeterCode,ActualMeterName,CapacityKw,CapacityKva,Department,PanelLocation,ConverterIp,SlaveId,CtRatio,TargetTable");
        sb.AppendLine("Meter_001,Main Incomer PCC-1,500,625,Utility,Main LT Room,192.168.1.50,1,800/5A,Meter_001");
        sb.AppendLine("Meter_002,Blender Line-1 MCC,120,150,Blending,Floor 1,192.168.1.50,2,200/5A,Meter_002");
        return File(Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", "MeterMaster_Template.csv");
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CcsAuthPolicies.Engineering)]
    public async Task<IActionResult> SaveParameterProfile(
        string profileName,
        string protocol = "ModbusRtu",
        string wordOrder = "cdab",
        int defaultPort = 502,
        string parametersJson = "[]",
        CancellationToken ct = default)
    {
        if (GuardEnabled() is { } blocked) return blocked;
        if (string.IsNullOrWhiteSpace(profileName))
        {
            TempData["err"] = "Profile Name is required.";
            return RedirectToAction(nameof(Index));
        }

        var name = profileName.Trim();
        var user = User?.Identity?.Name ?? "configui";
        var now = DateTimeOffset.UtcNow;

        var existing = await _db.MeterParameterProfile.FirstOrDefaultAsync(p => p.ProfileName == name, ct);
        if (existing != null)
        {
            existing.Protocol = protocol;
            existing.WordOrder = wordOrder;
            existing.DefaultPort = Math.Clamp(defaultPort, 1, 65535);
            existing.ParametersJson = string.IsNullOrWhiteSpace(parametersJson) ? "[]" : parametersJson;
            existing.IsActive = true;
            existing.ModifiedAtUtc = now;
            existing.ModifiedBy = user;
        }
        else
        {
            _db.MeterParameterProfile.Add(new MeterParameterProfile
            {
                ProfileName = name,
                Protocol = protocol,
                WordOrder = wordOrder,
                DefaultPort = Math.Clamp(defaultPort, 1, 65535),
                ParametersJson = string.IsNullOrWhiteSpace(parametersJson) ? "[]" : parametersJson,
                IsActive = true,
                CreatedAtUtc = now,
                CreatedBy = user
            });
        }

        await _db.SaveChangesAsync(ct);
        TempData["ok"] = $"Saved Parameter Profile '{name}'.";
        return RedirectToAction(nameof(Index), new { profile = name });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CcsAuthPolicies.Engineering)]
    public async Task<IActionResult> AutoProvisionFleet(
        string protocol = "ModbusRtu",
        int port = 502,
        string wordOrder = "cdab",
        int pollIntervalMs = 5000,
        int logIntervalMs = 60000,
        bool usePerMeterTable = true,
        string sharedLogTable = "Energy_Meter_Log",
        bool createDailySummary = true,
        bool provisionSqlTablesNow = true,
        string? registersJson = null,
        CancellationToken ct = default)
    {
        if (GuardEnabled() is { } blocked) return blocked;

        List<ModbusRegisterSpec>? customRegs = null;
        if (!string.IsNullOrWhiteSpace(registersJson))
        {
            try
            {
                customRegs = System.Text.Json.JsonSerializer.Deserialize<List<ModbusRegisterSpec>>(
                    registersJson,
                    new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
            catch { customRegs = null; }
        }

        var req = new FleetProvisionRequest
        {
            Protocol = protocol,
            Port = port,
            WordOrder = wordOrder,
            PollIntervalMs = pollIntervalMs,
            LogIntervalMs = logIntervalMs,
            UsePerMeterTable = usePerMeterTable,
            SharedLogTable = sharedLogTable,
            CreateDailySummary = createDailySummary,
            ProvisionSqlTablesNow = provisionSqlTablesNow,
            Registers = (customRegs != null && customRegs.Count > 0) ? customRegs : FleetProvisionRequest.DefaultRegisters()
        };

        var user = User?.Identity?.Name ?? "configui";
        var res = await _provisioner.ProvisionAsync(req, user, ct);
        TempData["ok"] = $"Fleet Auto-Provision complete: {res.ServersCreated} gateway(s), {res.DevicesCreated} meter device(s), {res.TagsCreated} tag(s), {res.MappingsCreated} mapping(s) created (SQL tables synced).";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Analytics(
        DateTime? fromDate,
        DateTime? toDate,
        string? shiftCode,
        string? department,
        string? meterCode,
        CancellationToken ct = default)
    {
        if (GuardEnabled() is { } blocked) return blocked;

        var from = (fromDate ?? DateTime.Today.AddDays(-7)).Date;
        var to = (toDate ?? DateTime.Today).Date;
        var rows = await _analytics.QueryShiftAnalyticsAsync(from, to, shiftCode, department, meterCode, ct);

        ViewBag.FromDate = from.ToString("yyyy-MM-dd");
        ViewBag.ToDate = to.ToString("yyyy-MM-dd");
        ViewBag.ShiftCode = shiftCode ?? "";
        ViewBag.Department = department ?? "";
        ViewBag.MeterCode = meterCode ?? "";
        ViewBag.Shifts = (await _db.ShiftMaster.AsNoTracking().ToListAsync(ct)).OrderBy(s => s.StartTime).ToList();
        ViewBag.Departments = await _db.MeterMaster.AsNoTracking()
            .Where(m => !string.IsNullOrEmpty(m.Department))
            .Select(m => m.Department!)
            .Distinct()
            .OrderBy(d => d)
            .ToListAsync(ct);
        ViewBag.Meters = await _db.MeterMaster.AsNoTracking().OrderBy(m => m.MeterCode).ToListAsync(ct);

        return View(rows);
    }

    [HttpGet]
    public async Task<IActionResult> ExportAnalyticsCsv(
        DateTime? fromDate,
        DateTime? toDate,
        string? shiftCode,
        string? department,
        string? meterCode,
        CancellationToken ct = default)
    {
        if (GuardEnabled() is { } blocked) return blocked;

        var from = (fromDate ?? DateTime.Today.AddDays(-7)).Date;
        var to = (toDate ?? DateTime.Today).Date;
        var rows = await _analytics.QueryShiftAnalyticsAsync(from, to, shiftCode, department, meterCode, ct);
        var csv = EnergyAnalyticsService.BuildCsv(rows);
        return File(Encoding.UTF8.GetBytes(csv), "text/csv", $"Energy_Analytics_{from:yyyyMMdd}_{to:yyyyMMdd}.csv");
    }
}
