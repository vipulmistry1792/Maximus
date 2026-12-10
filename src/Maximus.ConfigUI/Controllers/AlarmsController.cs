using Maximus.ConfigUI.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Maximus.Core.Domain.Entities;
using Maximus.Infrastructure.Sql.Context;

namespace Maximus.ConfigUI.Controllers;

/// <summary>
/// Alarm configuration: per-tag HH / H / L / LL limits, setpoint + deviation band, hysteresis,
/// debounce delay, priority, class and message template. The AlarmEvaluator in the service
/// applies these to every reading and writes AlarmHistory. One definition per tag.
/// </summary>
[Authorize(Policy = CcsAuthPolicies.View)]
public class AlarmsController : Controller
{
    private readonly CcsDbContext _db;
    public AlarmsController(CcsDbContext db) => _db = db;

    public static readonly string[] Classes = { "Process", "Interlock", "Communication", "Safety", "Quality" };

    private async Task LoadTagsAsync() =>
        ViewBag.Tags = await _db.TagMaster.AsNoTracking().OrderBy(t => t.TagKey)
            .Select(t => t.TagKey).ToListAsync();

    public async Task<IActionResult> Index()
    {
        ViewBag.TagUnits = await _db.TagMaster.AsNoTracking()
            .ToDictionaryAsync(t => t.TagKey, t => t.Units ?? "");
        return View(await _db.AlarmConfiguration.OrderBy(x => x.TagKey).ToListAsync());
    }

    public async Task<IActionResult> Create()
    {
        await LoadTagsAsync(); ViewBag.Classes = Classes;
        return View("Edit", new AlarmConfiguration());
    }

    public async Task<IActionResult> Edit(long id)
    {
        var m = await _db.AlarmConfiguration.FindAsync(id);
        if (m is null) return NotFound();
        await LoadTagsAsync(); ViewBag.Classes = Classes;
        return View(m);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CcsAuthPolicies.Engineering)]
    public async Task<IActionResult> Save(AlarmConfiguration model)
    {
        // Bit alarms have no limits — only validate ordering for Limit alarms.
        if (model.AlarmType == "Bit")
        {
            if (model.BitNumber < 0 || model.BitNumber > 31)
                ModelState.AddModelError(nameof(model.BitNumber), "Bit number must be 0–31.");
            if (string.IsNullOrWhiteSpace(model.MessageText))
                ModelState.AddModelError(nameof(model.MessageText), "A bit alarm needs its message text.");
        }

        // Sanity: limits must be ordered LL <= L <= H <= HH where present.
        double?[] ordered = { model.LowLow, model.Low, model.High, model.HighHigh };
        var present = model.AlarmType == "Bit"
            ? Array.Empty<double>()
            : ordered.Where(x => x.HasValue).Select(x => x!.Value).ToArray();
        for (int i = 1; i < present.Length; i++)
            if (present[i] < present[i - 1])
                ModelState.AddModelError("", "Limits must be ordered: LowLow ≤ Low ≤ High ≤ HighHigh.");

        if (!ModelState.IsValid) { await LoadTagsAsync(); ViewBag.Classes = Classes; return View("Edit", model); }

        var user = User.Identity?.Name ?? "configui";
        if (model.Id == 0)
        {
            if (await _db.AlarmConfiguration.AnyAsync(x => x.TagKey == model.TagKey && x.BitNumber == model.BitNumber))
            {
                ModelState.AddModelError(nameof(model.TagKey), "This tag already has an alarm on that bit.");
                await LoadTagsAsync(); ViewBag.Classes = Classes; return View("Edit", model);
            }
            model.CreatedAtUtc = DateTimeOffset.UtcNow; model.CreatedBy = user;
            _db.AlarmConfiguration.Add(model);
        }
        else
        {
            model.ModifiedAtUtc = DateTimeOffset.UtcNow; model.ModifiedBy = user;
            _db.AlarmConfiguration.Update(model);
        }
        await _db.SaveChangesAsync();
        TempData["ok"] = $"Alarm configuration for '{model.TagKey}' saved.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CcsAuthPolicies.Engineering)]
    public async Task<IActionResult> Delete(long id)
    {
        var m = await _db.AlarmConfiguration.FindAsync(id);
        if (m is not null) { _db.Remove(m); await _db.SaveChangesAsync(); TempData["ok"] = "Alarm configuration deleted."; }
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Live view of alarms currently active (not yet cleared).</summary>
    public async Task<IActionResult> Active() =>
        View(await _db.AlarmHistory.AsNoTracking().Where(x => x.ClearedUtc == null)
            .OrderByDescending(x => x.RaisedUtc).Take(200).ToListAsync());
}
