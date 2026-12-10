using Maximus.ConfigUI.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Maximus.Core.Domain.Entities;
using Maximus.Infrastructure.Sql.Context;

namespace Maximus.ConfigUI.Controllers;

/// <summary>
/// "What happens when a batch record CANNOT be written?" — CRUD over
/// <see cref="WriteFailureAction"/>.
///
/// <para>This is the counterpart to the Data Mapping page's post-actions, which only run on
/// success. A row here names a target table (BatchHistory, BatchSummary, Batch_Data_Prod /
/// _CIP / _SIP / _Drain), the WinCC tag to drive when a write into it fails — so the operator
/// station raises its own alarm — and whether to also record a database alert that shows up in
/// the active-alarm list and on the batch report's alarm page.</para>
///
/// <para>The page deliberately surfaces two things the operator cannot see from the table
/// itself: which of the batch tables have <b>no</b> failure action at all (a silent gap), and
/// whether each configured fault tag actually exists and is being acquired — a fault tag that
/// is not in TagMaster can never be written, which would leave the plant side mute.</para>
/// </summary>
[Authorize(Policy = CcsAuthPolicies.View)]
public class WriteFailuresController : Controller
{
    private readonly CcsDbContext _db;
    public WriteFailuresController(CcsDbContext db) => _db = db;

    /// <summary>Coercion options offered for the tag literals.</summary>
    public static readonly string[] ValueTypes = { "Bool", "Int", "Double", "String" };

    private async Task LoadListsAsync()
    {
        ViewBag.Tags = await _db.TagMaster.AsNoTracking()
            .OrderBy(t => t.TagKey).Select(t => t.TagKey).ToListAsync();
        ViewBag.ValueTypes = ValueTypes;
        // Write targets are derived at runtime (history tables + tables any mapping writes),
        // so this list follows the CCS model (DataLog, Batch_Summary, …) with no hardcoding.
        ViewBag.TargetTables = await DynamicTableCatalog.TargetTablesAsync(_db);
        ViewBag.RowGroups = await _db.TagWriteMapping.AsNoTracking()
            .Where(x => x.RowGroup != null)
            .Select(x => x.RowGroup!).Distinct().OrderBy(x => x).ToListAsync();
    }

    public async Task<IActionResult> Index()
    {
        var rows = await _db.WriteFailureAction.AsNoTracking()
            .OrderBy(x => x.TargetTable).ThenBy(x => x.RowGroup)
            .ToListAsync();

        // Which of the mapped batch tables are NOT covered? An uncovered table falls back to the
        // service's built-in default, which raises the database alert but cannot drive any tag —
        // so the operator station stays silent. Worth flagging loudly.
        var mapped = await _db.TagWriteMapping.AsNoTracking()
            .Where(x => x.Enabled)
            .Select(x => x.TargetTable).Distinct().ToListAsync();

        var covered = rows.Where(r => r.Enabled)
            .Select(r => r.TargetTable)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        ViewBag.Uncovered = mapped
            .Where(t => !covered.Contains(t))
            .OrderBy(t => t)
            .ToList();

        // A fault tag that is not an enabled TagMaster row can never be written.
        var liveTags = await _db.TagMaster.AsNoTracking()
            .Where(t => t.Enabled).Select(t => t.TagKey).ToListAsync();
        ViewBag.LiveTags = liveTags.ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Currently open write-failure alarms, so the page doubles as a "did we lose a record?" view.
        ViewBag.OpenFaults = await _db.AlarmHistory.AsNoTracking()
            .Where(a => a.ClearedUtc == null && a.State == 900)
            .OrderByDescending(a => a.RaisedUtc)
            .Take(25)
            .ToListAsync();

        return View(rows);
    }

    public async Task<IActionResult> Create()
    {
        await LoadListsAsync();
        return View("Edit", new WriteFailureAction());
    }

    public async Task<IActionResult> Edit(long id)
    {
        var m = await _db.WriteFailureAction.FindAsync(id);
        if (m is null) return NotFound();
        await LoadListsAsync();
        return View(m);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CcsAuthPolicies.Engineering)]
    public async Task<IActionResult> Save(WriteFailureAction model)
    {
        if (string.IsNullOrWhiteSpace(model.TargetTable))
            ModelState.AddModelError(nameof(model.TargetTable), "A target table is required.");

        if (string.IsNullOrWhiteSpace(model.Name))
            model.Name = $"{model.TargetTable} write fault";

        // A row that neither drives a tag nor records an alert does nothing at all — refuse it
        // rather than let it sit in the list looking like protection.
        if (string.IsNullOrWhiteSpace(model.FailureTagKey)
            && !model.RaiseDatabaseAlarm && !model.WriteEventHistory)
        {
            ModelState.AddModelError(nameof(model.FailureTagKey),
                "This action would do nothing: set a fault tag, or enable the database alarm or the event log.");
        }

        if (model.Priority is < 1 or > 16)
            ModelState.AddModelError(nameof(model.Priority), "Priority must be between 1 and 16.");

        if (model.RepeatSuppressionSeconds < 0)
            ModelState.AddModelError(nameof(model.RepeatSuppressionSeconds),
                "Repeat suppression cannot be negative (0 = never suppress).");

        // A String literal written to a Bool/Int tag is rejected by the OPC server at runtime,
        // which would leave the operator station silent at the exact moment it matters. Catch it here.
        if (!model.ValueType.Equals("String", StringComparison.OrdinalIgnoreCase))
        {
            if (!IsNumericOrBoolLiteral(model.FailureValue))
                ModelState.AddModelError(nameof(model.FailureValue),
                    $"'{model.FailureValue}' is not a valid {model.ValueType} literal.");
            if (model.ResetTagOnSuccess && !IsNumericOrBoolLiteral(model.ResetValue))
                ModelState.AddModelError(nameof(model.ResetValue),
                    $"'{model.ResetValue}' is not a valid {model.ValueType} literal.");
        }

        if (!string.IsNullOrWhiteSpace(model.FailureTagKey))
        {
            var known = await _db.TagMaster.AnyAsync(t => t.TagKey == model.FailureTagKey);
            if (!known)
                ModelState.AddModelError(nameof(model.FailureTagKey),
                    $"'{model.FailureTagKey}' is not in TagMaster, so the service could never write it. " +
                    "Add the tag on the Tags page first.");
        }

        if (!ModelState.IsValid) { await LoadListsAsync(); return View("Edit", model); }

        // Normalise: an empty row group means "any group", and NULL is what the matcher expects.
        if (string.IsNullOrWhiteSpace(model.RowGroup)) model.RowGroup = null;
        if (string.IsNullOrWhiteSpace(model.Machine)) model.Machine = "CCS";

        var user = User.Identity?.Name ?? "configui";
        if (model.Id == 0)
        {
            model.CreatedAtUtc = DateTimeOffset.UtcNow; model.CreatedBy = user;
            _db.WriteFailureAction.Add(model);
        }
        else
        {
            model.ModifiedAtUtc = DateTimeOffset.UtcNow; model.ModifiedBy = user;
            _db.WriteFailureAction.Update(model);
        }

        await _db.SaveChangesAsync();
        TempData["ok"] = $"Write-failure action saved for {model.TargetTable}" +
                         (model.RowGroup is null ? " (all row groups)." : $" / {model.RowGroup}.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CcsAuthPolicies.Engineering)]
    public async Task<IActionResult> Delete(long id)
    {
        var m = await _db.WriteFailureAction.FindAsync(id);
        if (m is not null)
        {
            _db.Remove(m);
            await _db.SaveChangesAsync();
            TempData["ok"] = "Write-failure action deleted.";
        }
        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// Acknowledge + clear an open write-failure alarm by hand. Used when the record was
    /// recovered outside the service (replayed from store-and-forward, or entered under change
    /// control) and the automatic recovery path will therefore never fire for it.
    /// </summary>
    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CcsAuthPolicies.Engineering)]
    public async Task<IActionResult> Acknowledge(long id, string? reason)
    {
        var alarm = await _db.AlarmHistory.FindAsync(id);
        if (alarm is not null && alarm.ClearedUtc is null)
        {
            var now = DateTimeOffset.UtcNow;
            var user = User.Identity?.Name ?? "configui";

            alarm.AckedBy = user;
            alarm.AckedUtc = now;
            alarm.ClearedUtc = now;

            // The acknowledgement itself is a record: who closed a GMP data-loss alarm and why.
            _db.EventHistory.Add(new EventHistory
            {
                Source = "WriteFailuresController",
                EventType = "WriteFailureAcknowledged",
                Message = Trim($"Write-failure alarm #{id} on {alarm.TagName} acknowledged by {user}. " +
                               $"Reason: {(string.IsNullOrWhiteSpace(reason) ? "not given" : reason)}", 512),
                Severity = 8,
                OccurredUtc = now,
                CreatedAtUtc = now,
                CreatedBy = user
            });

            await _db.SaveChangesAsync();
            TempData["ok"] = "Write-failure alarm acknowledged and cleared.";
        }
        return RedirectToAction(nameof(Index));
    }

    private static bool IsNumericOrBoolLiteral(string? v) =>
        !string.IsNullOrWhiteSpace(v)
        && (bool.TryParse(v, out _)
            || double.TryParse(v, System.Globalization.NumberStyles.Float,
                   System.Globalization.CultureInfo.InvariantCulture, out _));

    private static string Trim(string s, int max) => s.Length <= max ? s : s[..max];
}
