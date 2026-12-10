using Maximus.ConfigUI.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Maximus.Core.Domain.Entities;
using Maximus.Infrastructure.Sql.Context;

namespace Maximus.ConfigUI.Controllers;

/// <summary>
/// Data-logging configuration: which sinks are on (CSV / SQL history / rolling file / JSON /
/// Windows Event Log), where they write, retention, minimum level, and the pipeline batching
/// knobs. A single active row drives the service.
/// </summary>
[Authorize(Policy = CcsAuthPolicies.View)]
public class LoggingController : Controller
{
    private readonly CcsDbContext _db;
    public LoggingController(CcsDbContext db) => _db = db;

    public static readonly string[] Levels = { "Verbose", "Debug", "Information", "Warning", "Error", "Fatal" };

    public async Task<IActionResult> Index()
    {
        var cfg = await _db.LoggingConfiguration.FirstOrDefaultAsync(x => x.IsActive);
        if (cfg is null)
        {
            // First run: materialise the defaults so the form always has something to edit.
            cfg = new LoggingConfiguration { CreatedAtUtc = DateTimeOffset.UtcNow, CreatedBy = "configui" };
            _db.LoggingConfiguration.Add(cfg);
            await _db.SaveChangesAsync();
        }
        ViewBag.Levels = Levels;
        return View(cfg);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CcsAuthPolicies.Engineering)]
    public async Task<IActionResult> Save(LoggingConfiguration model)
    {
        if (!ModelState.IsValid) { ViewBag.Levels = Levels; return View("Index", model); }

        model.IsActive = true;
        model.ModifiedAtUtc = DateTimeOffset.UtcNow;
        model.ModifiedBy = User.Identity?.Name ?? "configui";

        // Only one active configuration at a time.
        var others = await _db.LoggingConfiguration.Where(x => x.Id != model.Id && x.IsActive).ToListAsync();
        foreach (var o in others) o.IsActive = false;

        if (model.Id == 0) { model.CreatedAtUtc = DateTimeOffset.UtcNow; _db.LoggingConfiguration.Add(model); }
        else _db.LoggingConfiguration.Update(model);

        await _db.SaveChangesAsync();
        TempData["ok"] = "Logging configuration saved. The service applies it on the next reload.";
        return RedirectToAction(nameof(Index));
    }
}
