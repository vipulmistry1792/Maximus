using System.Globalization;
using Maximus.ConfigUI.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Maximus.Core.Domain.Entities;
using Maximus.Infrastructure.Sql.Context;

namespace Maximus.ConfigUI.Controllers;

/// <summary>
/// CRUD for <see cref="MappingPostAction"/> — the tag write performed AFTER a mapped row is
/// successfully inserted (the second half of the WinCC handshake, e.g. reset END_BATCH = 0).
/// A post-action runs only when a <see cref="TagWriteMapping"/> row-write on the same
/// (TargetTable, RowGroup) commits, in ascending Order.
/// </summary>
[Authorize(Policy = CcsAuthPolicies.View)]
public class MappingPostActionsController : Controller
{
    private readonly CcsDbContext _db;
    public MappingPostActionsController(CcsDbContext db) => _db = db;

    public static readonly string[] ValueTypes = { "Bool", "Int", "Double", "String" };

    private async Task LoadListsAsync()
    {
        ViewBag.ValueTypes = ValueTypes;
        ViewBag.Tags = await _db.TagMaster.AsNoTracking()
            .OrderBy(t => t.TagKey).Select(t => t.TagKey).ToListAsync();
        // The (table, group) pairs that actually exist as mappings — a post-action only fires
        // if it matches one of these.
        ViewBag.Tables = await _db.TagWriteMapping.AsNoTracking()
            .Select(x => x.TargetTable).Distinct().OrderBy(x => x).ToListAsync();
        ViewBag.RowGroups = await _db.TagWriteMapping.AsNoTracking()
            .Where(x => x.RowGroup != null).Select(x => x.RowGroup!)
            .Distinct().OrderBy(x => x).ToListAsync();
    }

    public async Task<IActionResult> Index()
    {
        var rows = await _db.MappingPostAction.AsNoTracking()
            .OrderBy(x => x.TargetTable).ThenBy(x => x.RowGroup).ThenBy(x => x.Order)
            .ToListAsync();

        // Mapping groups that have no post-action (informational — many groups legitimately
        // need none, but a batch handshake that is missing is a common misconfiguration).
        var mappingGroups = await _db.TagWriteMapping.AsNoTracking()
            .Where(x => x.Enabled)
            .Select(x => new { x.TargetTable, x.RowGroup })
            .Distinct().ToListAsync();
        var haveAction = rows.Where(r => r.Enabled)
            .Select(r => (r.TargetTable + "|" + (r.RowGroup ?? "")).ToLowerInvariant())
            .ToHashSet();
        ViewBag.WithoutAction = mappingGroups
            .Where(g => !haveAction.Contains((g.TargetTable + "|" + (g.RowGroup ?? "")).ToLowerInvariant()))
            .OrderBy(g => g.TargetTable).ThenBy(g => g.RowGroup)
            .Select(g => g.TargetTable + (g.RowGroup is null ? "" : " / " + g.RowGroup))
            .ToList();

        ViewBag.LiveTags = (await _db.TagMaster.AsNoTracking()
            .Where(t => t.Enabled).Select(t => t.TagKey).ToListAsync())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return View(rows);
    }

    public async Task<IActionResult> Create()
    {
        await LoadListsAsync();
        return View("Edit", new MappingPostAction { Value = "0", ValueType = "Int" });
    }

    public async Task<IActionResult> Edit(long id)
    {
        var m = await _db.MappingPostAction.FindAsync(id);
        if (m is null) return NotFound();
        await LoadListsAsync();
        return View(m);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CcsAuthPolicies.Engineering)]
    public async Task<IActionResult> Save(MappingPostAction model)
    {
        if (string.IsNullOrWhiteSpace(model.TargetTable))
            ModelState.AddModelError(nameof(model.TargetTable), "A target table is required.");
        if (string.IsNullOrWhiteSpace(model.TagKey))
            ModelState.AddModelError(nameof(model.TagKey), "The tag to write back is required.");
        if (string.IsNullOrWhiteSpace(model.Name))
            model.Name = $"{model.TargetTable} post-action";
        if (model.Order < 0)
            ModelState.AddModelError(nameof(model.Order), "Order cannot be negative.");

        if (!ValueTypes.Contains(model.ValueType, StringComparer.OrdinalIgnoreCase))
            ModelState.AddModelError(nameof(model.ValueType), "Value type must be Bool, Int, Double or String.");
        else if (!IsValidLiteral(model.Value, model.ValueType))
            ModelState.AddModelError(nameof(model.Value),
                $"'{model.Value}' is not a valid {model.ValueType} literal.");

        // The write-back tag must exist and should be acquired.
        if (!string.IsNullOrWhiteSpace(model.TagKey))
        {
            var known = await _db.TagMaster.AnyAsync(t => t.TagKey == model.TagKey);
            if (!known)
                ModelState.AddModelError(nameof(model.TagKey),
                    "No tag with this key exists in TagMaster.");
        }

        // Warn (do not block) if no mapping fires this post-action — it would never run.
        if (!string.IsNullOrWhiteSpace(model.TargetTable))
        {
            var fires = await _db.TagWriteMapping.AnyAsync(x =>
                x.TargetTable == model.TargetTable &&
                ((x.RowGroup ?? "") == (model.RowGroup ?? "")));
            if (!fires)
                TempData["warn"] = $"No enabled mapping writes {model.TargetTable}" +
                    (model.RowGroup is null ? "" : " / " + model.RowGroup) +
                    " — this post-action will not fire until one does.";
        }

        if (!ModelState.IsValid)
        {
            await LoadListsAsync();
            return View("Edit", model);
        }

        if (model.Id == 0)
        {
            model.CreatedAtUtc = DateTimeOffset.UtcNow;
            model.CreatedBy ??= User?.Identity?.Name ?? "configui";
            _db.MappingPostAction.Add(model);
        }
        else
        {
            model.ModifiedAtUtc = DateTimeOffset.UtcNow;
            model.ModifiedBy = User?.Identity?.Name ?? "configui";
            _db.MappingPostAction.Update(model);
        }
        await _db.SaveChangesAsync();
        TempData["ok"] = "Post-action saved.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CcsAuthPolicies.Engineering)]
    public async Task<IActionResult> Delete(long id)
    {
        var m = await _db.MappingPostAction.FindAsync(id);
        if (m is not null)
        {
            _db.Remove(m);
            await _db.SaveChangesAsync();
            TempData["ok"] = "Post-action deleted.";
        }
        return RedirectToAction(nameof(Index));
    }

    private static bool IsValidLiteral(string? value, string valueType)
    {
        value ??= "";
        switch (valueType.ToLowerInvariant())
        {
            case "bool":
                return bool.TryParse(value, out _)
                    || value is "0" or "1";
            case "int":
                return long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _);
            case "double":
                return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _);
            case "string":
                return true;
            default:
                return false;
        }
    }
}
