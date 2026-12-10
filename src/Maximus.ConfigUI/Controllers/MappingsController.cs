//using Microsoft.AspNetCore.Mvc;
//using Microsoft.EntityFrameworkCore;
//using Maximus.Core.Domain.Entities;
//using Maximus.Infrastructure.Sql.Context;

//namespace Maximus.ConfigUI.Controllers;

///// <summary>
///// "Which tag value goes into which table, as an insert or an update?" — CRUD over
///// TagWriteMapping. Pick a tag, a target table + column, the operation (Insert / Update /
///// Upsert), when it fires (OnChange / OnInterval / OnTrigger / OnBatchEnd) and which
///// aggregate to write (Last / Min / Max / Avg …). The DynamicMappingSink executes it.
///// Mappings sharing a RowGroup + table are written as one row.
///// </summary>
//public class MappingsController : Controller
//{
//    private readonly CcsDbContext _db;
//    public MappingsController(CcsDbContext db) => _db = db;

//    public static readonly string[] Operations = { "Insert", "Update", "Upsert" };
//    public static readonly string[] Triggers   = { "OnChange", "OnInterval", "OnTrigger", "OnBatchEnd" };
//    public static readonly string[] Aggregates = { "Last", "First", "Min", "Max", "Avg", "Count" };

//    /// <summary>Tables the mapping UI offers as write targets (service tables + the WinCC report tables).</summary>
//    public static readonly string[] TargetTables =
//    {
//        "TagHistory", "AlarmHistory", "EventHistory",
//        "BatchHistory", "BatchSummary",
//        "Batch_Data_Prod", "Batch_Data_CIP", "Batch_Data_SIP", "Batch_Data_Drain", "Alarm_Table"
//    };

//    private async Task LoadListsAsync()
//    {
//        ViewBag.Tags = await _db.TagMaster.AsNoTracking().OrderBy(t => t.TagKey).Select(t => t.TagKey).ToListAsync();
//        ViewBag.Operations = Operations;
//        ViewBag.Triggers = Triggers;
//        ViewBag.Aggregates = Aggregates;
//        ViewBag.TargetTables = TargetTables;
//    }

//    /// <summary>
//    /// Filterable list. With ~400 mappings a flat table is unusable, so this supports:
//    ///   table / trigger / operation / row-group facets, a free-text search across name, tag,
//    ///   column and key, and an "issues only" view that surfaces mappings whose source tag is
//    ///   missing or disabled — the failure that silently writes NULLs.
//    /// </summary>
//    public async Task<IActionResult> Index(string? table, string? trigger, string? op,
//        string? group, string? q, bool issues = false, int page = 1)
//    {
//        var query = _db.TagWriteMapping.AsNoTracking().AsQueryable();

//        if (!string.IsNullOrWhiteSpace(table))   query = query.Where(x => x.TargetTable == table);
//        if (!string.IsNullOrWhiteSpace(trigger)) query = query.Where(x => x.Trigger == trigger);
//        if (!string.IsNullOrWhiteSpace(op))      query = query.Where(x => x.Operation == op);
//        if (!string.IsNullOrWhiteSpace(group))   query = query.Where(x => x.RowGroup == group);

//        if (!string.IsNullOrWhiteSpace(q))
//            query = query.Where(x => x.Name.Contains(q) || x.TagKey.Contains(q)
//                                  || x.TargetColumn.Contains(q)
//                                  || (x.KeyColumn != null && x.KeyColumn.Contains(q)));

//        // "Issues only": the source tag does not exist, or exists but is not being acquired.
//        if (issues)
//        {
//            var live = await _db.TagMaster.Where(t => t.Enabled).Select(t => t.TagKey).ToListAsync();
//            var liveSet = live.ToHashSet();
//            var all = await query.ToListAsync();
//            var broken = all.Where(m => m.SourceType == "Tag" && !liveSet.Contains(m.TagKey)).ToList();
//            ViewBag.Total = broken.Count;
//            ViewBag.Page = 1; ViewBag.Pages = 1;
//            await LoadFacetsAsync(table, trigger, op, group, q, issues);
//            return View(broken);
//        }

//        var total = await query.CountAsync();
//        const int pageSize = 100;
//        var pages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
//        page = Math.Clamp(page, 1, pages);

//        var rows = await query
//            .OrderBy(x => x.TargetTable).ThenBy(x => x.RowGroup).ThenBy(x => x.TargetColumn)
//            .Skip((page - 1) * pageSize).Take(pageSize)
//            .ToListAsync();

//        ViewBag.Total = total; ViewBag.Page = page; ViewBag.Pages = pages;
//        await LoadFacetsAsync(table, trigger, op, group, q, issues);
//        return View(rows);
//    }

//    private async Task LoadFacetsAsync(string? table, string? trigger, string? op,
//        string? group, string? q, bool issues)
//    {
//        ViewBag.Tables   = await _db.TagWriteMapping.Select(x => x.TargetTable).Distinct().OrderBy(x => x).ToListAsync();
//        ViewBag.Groups   = await _db.TagWriteMapping.Where(x => x.RowGroup != null)
//                                    .Select(x => x.RowGroup!).Distinct().OrderBy(x => x).ToListAsync();
//        ViewBag.TriggersF = await _db.TagWriteMapping.Select(x => x.Trigger).Distinct().OrderBy(x => x).ToListAsync();
//        ViewBag.OpsF      = await _db.TagWriteMapping.Select(x => x.Operation).Distinct().OrderBy(x => x).ToListAsync();
//        ViewBag.FTable = table; ViewBag.FTrigger = trigger; ViewBag.FOp = op;
//        ViewBag.FGroup = group; ViewBag.FQ = q; ViewBag.FIssues = issues;

//        // Count of broken mappings, always shown so problems can't hide behind a filter.
//        var live = await _db.TagMaster.Where(t => t.Enabled).Select(t => t.TagKey).ToListAsync();
//        var liveSet = live.ToHashSet();
//        var allTagMaps = await _db.TagWriteMapping.Where(m => m.SourceType == "Tag")
//                                  .Select(m => m.TagKey).ToListAsync();
//        ViewBag.IssueCount = allTagMaps.Count(t => !liveSet.Contains(t));
//    }

//    public async Task<IActionResult> Create()
//    {
//        await LoadListsAsync();
//        return View("Edit", new TagWriteMapping());
//    }

//    public async Task<IActionResult> Edit(long id)
//    {
//        var m = await _db.TagWriteMapping.FindAsync(id);
//        if (m is null) return NotFound();
//        await LoadListsAsync();
//        return View(m);
//    }

//    [HttpPost, ValidateAntiForgeryToken]
//    public async Task<IActionResult> Save(TagWriteMapping model)
//    {
//        // Update/Upsert need a key column + the tag that supplies the key value.
//        if (model.Operation is "Update" or "Upsert")
//        {
//            var kc = (model.KeyColumn ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
//            var kt = (model.KeyTagKey ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

//            if (kc.Length == 0)
//                ModelState.AddModelError(nameof(model.KeyColumn), "Update/Upsert needs at least one key column.");
//            if (kt.Length == 0)
//                ModelState.AddModelError(nameof(model.KeyTagKey), "Update/Upsert needs the tag(s) supplying the key value(s).");
//            if (kc.Length != kt.Length)
//                ModelState.AddModelError(nameof(model.KeyTagKey),
//                    $"Key columns ({kc.Length}) and key tags ({kt.Length}) must match — they are positional.");
//        }
//        if (model.Trigger is "OnTrigger" or "OnBatchEnd" && string.IsNullOrWhiteSpace(model.TriggerTagKey))
//            ModelState.AddModelError(nameof(model.TriggerTagKey), "This trigger needs a boolean trigger tag.");

//        if (!ModelState.IsValid) { await LoadListsAsync(); return View("Edit", model); }

//        var user = User.Identity?.Name ?? "configui";
//        if (model.Id == 0)
//        {
//            model.CreatedAtUtc = DateTimeOffset.UtcNow; model.CreatedBy = user;
//            _db.TagWriteMapping.Add(model);
//        }
//        else
//        {
//            model.ModifiedAtUtc = DateTimeOffset.UtcNow; model.ModifiedBy = user;
//            _db.TagWriteMapping.Update(model);
//        }
//        await _db.SaveChangesAsync();
//        TempData["ok"] = $"Mapping saved: {model.TagKey} → {model.TargetTable}.{model.TargetColumn} ({model.Operation}).";
//        return RedirectToAction(nameof(Index));
//    }

//    [HttpPost, ValidateAntiForgeryToken]
//    public async Task<IActionResult> Delete(long id)
//    {
//        var m = await _db.TagWriteMapping.FindAsync(id);
//        if (m is not null) { _db.Remove(m); await _db.SaveChangesAsync(); TempData["ok"] = "Mapping deleted."; }
//        return RedirectToAction(nameof(Index));
//    }
//}
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using System.Text.RegularExpressions;
using Maximus.Configuration;
using Maximus.ConfigUI.Models;
using Maximus.ConfigUI.Services;
using Maximus.Core.Domain.Entities;
using Maximus.Infrastructure.Sql.Context;

namespace Maximus.ConfigUI.Controllers;

/// <summary>
/// "Which tag value goes into which table, as an insert or an update?" — CRUD over
/// TagWriteMapping. Pick a tag, a target table + column, the operation (Insert / Update /
/// Upsert), when it fires (OnChange / OnInterval / OnTrigger / OnBatchEnd) and which
/// aggregate to write (Last / Min / Max / Avg …). The DynamicMappingSink executes it.
/// Mappings sharing a RowGroup + table are written as one row.
/// </summary>
[Authorize(Policy = CcsAuthPolicies.View)]
public class MappingsController : Controller
{
    private static readonly HttpClient DryRunLoopbackClient = new() { Timeout = TimeSpan.FromMilliseconds(1200) };

    private readonly CcsDbContext _db;
    private readonly MappingValidator _validator;
    private readonly ITableSchemaService _schemaService;
    private readonly ISfcExcelParserService _excelParser;
    private readonly CcsOptions _options;

    public MappingsController(
        CcsDbContext db,
        MappingValidator validator,
        ITableSchemaService schemaService,
        ISfcExcelParserService excelParser,
        CcsOptions options)
    {
        _db = db;
        _validator = validator;
        _schemaService = schemaService;
        _excelParser = excelParser;
        _options = options;
    }

    public static readonly string[] Operations = { "Insert", "Update", "Upsert" };
    public static readonly string[] Triggers = { "OnChange", "OnInterval", "OnTrigger", "OnBatchEnd" };
    public static readonly string[] Aggregates = { "Last", "First", "Min", "Max", "Avg", "Count" };

    private static string NormalizeEdgeMode(string? trigger, string? edgeMode)
    {
        if (!string.IsNullOrWhiteSpace(edgeMode))
            return edgeMode.Trim();

        return string.Equals(trigger, "OnChange", StringComparison.OrdinalIgnoreCase)
            ? "AnyChange"
            : "Rising";
    }

    private async Task LoadListsAsync()
    {
        ViewBag.Tags = await _db.TagMaster.AsNoTracking().OrderBy(t => t.TagKey).Select(t => t.TagKey).ToListAsync();
        ViewBag.Operations = Operations;
        ViewBag.Triggers = Triggers;
        ViewBag.Aggregates = Aggregates;
        ViewBag.TargetTables = await _schemaService.GetWritableTablesAsync();
    }

    /// <summary>
    /// Filterable list. With ~400 mappings a flat table is unusable, so this supports:
    ///   table / trigger / operation / row-group facets, a free-text search across name, tag,
    ///   column and key, and an "issues only" view that surfaces mappings whose source tag is
    ///   missing or disabled — the failure that silently writes NULLs.
    /// </summary>
    public async Task<IActionResult> Index(string? table, string? trigger, string? op,
        string? group, string? q, bool issues = false, int page = 1)
    {
        var query = _db.TagWriteMapping.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(table)) query = query.Where(x => x.TargetTable == table);
        if (!string.IsNullOrWhiteSpace(trigger)) query = query.Where(x => x.Trigger == trigger);
        if (!string.IsNullOrWhiteSpace(op)) query = query.Where(x => x.Operation == op);
        if (!string.IsNullOrWhiteSpace(group)) query = query.Where(x => x.RowGroup == group);

        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(x => x.Name.Contains(q) || x.TagKey.Contains(q)
                                  || x.TargetColumn.Contains(q)
                                  || (x.KeyColumn != null && x.KeyColumn.Contains(q)));

        // "Issues only": the source tag does not exist, or exists but is not being acquired.
        if (issues)
        {
            var live = await _db.TagMaster.Where(t => t.Enabled).Select(t => t.TagKey).ToListAsync();
            var liveSet = live.ToHashSet();
            var all = await query.ToListAsync();
            var broken = all.Where(m => m.SourceType == "Tag" && !liveSet.Contains(m.TagKey)).ToList();
            ViewBag.Total = broken.Count;
            ViewBag.Page = 1; ViewBag.Pages = 1;
            await LoadFacetsAsync(table, trigger, op, group, q, issues);
            return View(broken);
        }

        var total = await query.CountAsync();
        const int pageSize = 100;
        var pages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        page = Math.Clamp(page, 1, pages);

        var rows = await query
            .OrderBy(x => x.TargetTable).ThenBy(x => x.RowGroup).ThenBy(x => x.TargetColumn)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync();

        ViewBag.Total = total; ViewBag.Page = page; ViewBag.Pages = pages;
        await LoadFacetsAsync(table, trigger, op, group, q, issues);
        return View(rows);
    }

    private async Task LoadFacetsAsync(string? table, string? trigger, string? op,
        string? group, string? q, bool issues)
    {
        ViewBag.Tables = await _db.TagWriteMapping.Select(x => x.TargetTable).Distinct().OrderBy(x => x).ToListAsync();
        ViewBag.Groups = await _db.TagWriteMapping.Where(x => x.RowGroup != null)
                                    .Select(x => x.RowGroup!).Distinct().OrderBy(x => x).ToListAsync();
        ViewBag.TriggersF = await _db.TagWriteMapping.Select(x => x.Trigger).Distinct().OrderBy(x => x).ToListAsync();
        ViewBag.OpsF = await _db.TagWriteMapping.Select(x => x.Operation).Distinct().OrderBy(x => x).ToListAsync();
        ViewBag.FTable = table; ViewBag.FTrigger = trigger; ViewBag.FOp = op;
        ViewBag.FGroup = group; ViewBag.FQ = q; ViewBag.FIssues = issues;

        // Count of broken mappings, always shown so problems can't hide behind a filter.
        var live = await _db.TagMaster.Where(t => t.Enabled).Select(t => t.TagKey).ToListAsync();
        var liveSet = live.ToHashSet();
        var allTagMaps = await _db.TagWriteMapping.Where(m => m.SourceType == "Tag")
                                  .Select(m => m.TagKey).ToListAsync();
        ViewBag.IssueCount = allTagMaps.Count(t => !liveSet.Contains(t));
    }

    public async Task<IActionResult> Create()
    {
        await LoadListsAsync();
        return View("Edit", new TagWriteMapping { Trigger = "OnChange", TriggerEdgeMode = "AnyChange" });
    }

    public async Task<IActionResult> Edit(long id)
    {
        var m = await _db.TagWriteMapping.FindAsync(id);
        if (m is null) return NotFound();
        await LoadListsAsync();
        return View(m);
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CcsAuthPolicies.Engineering)]
    public async Task<IActionResult> Save(TagWriteMapping model)
    {
        // Update/Upsert need a key column + the tag that supplies the key value.
        if (model.Operation is "Update" or "Upsert")
        {
            var kc = (model.KeyColumn ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var kt = (model.KeyTagKey ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            if (kc.Length == 0)
                ModelState.AddModelError(nameof(model.KeyColumn), "Update/Upsert needs at least one key column.");
            if (kt.Length == 0)
                ModelState.AddModelError(nameof(model.KeyTagKey), "Update/Upsert needs the tag(s) supplying the key value(s).");
            if (kc.Length != kt.Length)
                ModelState.AddModelError(nameof(model.KeyTagKey),
                    $"Key columns ({kc.Length}) and key tags ({kt.Length}) must match — they are positional.");
        }
        if (model.Trigger is "OnTrigger" or "OnBatchEnd" && string.IsNullOrWhiteSpace(model.TriggerTagKey))
            ModelState.AddModelError(nameof(model.TriggerTagKey), "This trigger needs a boolean trigger tag.");

        if (model.Trigger == "OnChange")
        {
            model.TriggerTagKey = null;
            model.TriggerEdgeMode = "AnyChange";
        }
        else if (model.Trigger is "OnTrigger" or "OnBatchEnd")
        {
            model.TriggerEdgeMode = NormalizeEdgeMode(model.Trigger, model.TriggerEdgeMode);
        }
        else if (model.Trigger == "OnInterval")
        {
            model.TriggerTagKey = null;
            model.TriggerEdgeMode = "Rising";
        }

        // ------------------------------------------------------------------
        //  Cross-mapping validation.
        // ------------------------------------------------------------------
        // Everything above checks this mapping in isolation. The defects that actually destroy
        // batch records live BETWEEN mappings: a duplicate-detection key that is constant across
        // every cycle of a batch, a row group whose members disagree about the trigger, two
        // mappings writing the same column. None of those were checked, which is how
        // IdempotencyColumns = 'Batch_Control' reached production on all four batch-data row
        // groups and silently discarded five of six batch records on 22-07-2026.
        var findings = await _validator.ValidateAsync(model);

        foreach (var f in findings.Where(f => f.IsError))
            ModelState.AddModelError(f.Field, f.Message);

        // Warnings are shown but do not block: several are legitimate mid-commissioning.
        ViewBag.Warnings = findings.Where(f => !f.IsError)
                                   .Select(f => $"{f.Field}: {f.Message}").ToList();

        if (!ModelState.IsValid) { await LoadListsAsync(); return View("Edit", model); }

        var user = User.Identity?.Name ?? "configui";
        var now = DateTimeOffset.UtcNow;

        if (model.Id == 0)
        {
            model.TriggerEdgeMode = NormalizeEdgeMode(model.Trigger, model.TriggerEdgeMode);
            model.CreatedAtUtc = now; model.CreatedBy = user;
            _db.TagWriteMapping.Add(model);
        }
        else
        {
            // Load the tracked row and copy the editable fields onto it, rather than attaching the
            // posted graph wholesale.
            //
            // The previous code called _db.TagWriteMapping.Update(model), which marks EVERY property
            // modified — including CreatedAtUtc and CreatedBy. Those two round-tripped through hidden
            // form fields, so the creation record was whatever the browser sent back and could be
            // rewritten with the page open in dev tools. Provenance columns in a Part 11 system must
            // never be client-supplied.
            var existing = await _db.TagWriteMapping.FindAsync(model.Id);
            if (existing is null) return NotFound();

            existing.Name = model.Name;
            existing.TagKey = model.TagKey;
            existing.SourceType = model.SourceType;
            existing.ConstantValue = model.ConstantValue;
            existing.TimestampFormat = model.TimestampFormat;
            existing.TargetTable = model.TargetTable;
            existing.TargetColumn = model.TargetColumn;
            existing.Operation = model.Operation;
            existing.KeyColumn = model.KeyColumn;
            existing.KeyTagKey = model.KeyTagKey;
            existing.RowGroup = model.RowGroup;
            existing.Trigger = model.Trigger;
            existing.TriggerTagKey = model.TriggerTagKey;
            existing.TriggerEdgeMode = NormalizeEdgeMode(model.Trigger, model.TriggerEdgeMode);
            existing.IntervalMs = model.IntervalMs;
            existing.IntervalTagKey = model.IntervalTagKey;
            existing.IntervalTagUnit = model.IntervalTagUnit;
            existing.EnableTagKey = model.EnableTagKey;
            existing.EnableTagValue = model.EnableTagValue;
            existing.ConditionsJson = string.IsNullOrWhiteSpace(model.ConditionsJson) ? null : model.ConditionsJson.Trim();
            existing.ConditionLogic = string.Equals(model.ConditionLogic, "OR", StringComparison.OrdinalIgnoreCase) ? "OR" : "AND";
            existing.DwellMs = Math.Max(0, model.DwellMs);
            existing.CooldownMs = Math.Max(0, model.CooldownMs);
            existing.HeartbeatIntervalMs = Math.Max(0, model.HeartbeatIntervalMs);
            existing.SuppressStartupEdge = model.SuppressStartupEdge;
            existing.IdempotencyColumns = model.IdempotencyColumns;
            existing.Aggregate = model.Aggregate;
            existing.Scale = model.Scale;
            existing.Offset = model.Offset;
            existing.FormatString = model.FormatString;
            existing.GoodQualityOnly = model.GoodQualityOnly;
            existing.Enabled = model.Enabled;

            existing.ModifiedAtUtc = now; existing.ModifiedBy = user;
            // CreatedAtUtc / CreatedBy deliberately untouched.
        }

        await _db.SaveChangesAsync();
        TempData["ok"] = $"Mapping saved: {model.TagKey} → {model.TargetTable}.{model.TargetColumn} ({model.Operation}).";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// Whole-configuration health sweep. Surfaces the defects that only exist BETWEEN mappings —
    /// non-discriminating duplicate-detection keys, row groups whose members disagree, columns
    /// written twice. Run after any bulk edit and before a batch trial.
    /// </summary>
    public async Task<IActionResult> Validate()
    {
        var results = await _validator.ValidateAllAsync();
        ViewBag.Errors = results.Count(r => r.Finding.IsError);
        ViewBag.WarningCount = results.Count(r => !r.Finding.IsError);
        return View(results.ToList());
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CcsAuthPolicies.Engineering)]
    public async Task<IActionResult> Delete(long id)
    {
        var m = await _db.TagWriteMapping.FindAsync(id);
        if (m is null) return RedirectToAction(nameof(Index));

        // Deleting a member that another mapping names in its idempotency key leaves the row group
        // unable to form that key. The sink no longer degrades to a partial key (it abandons the
        // guard and inserts), but the operator should learn this before the next batch, not after.
        var groupKey = m.RowGroup ?? m.TagKey;
        var siblings = await _db.TagWriteMapping.AsNoTracking()
            .Where(x => x.TargetTable == m.TargetTable && (x.RowGroup ?? x.TagKey) == groupKey && x.Id != id)
            .ToListAsync();

        var referencedAsKey = siblings.Any(s => !string.IsNullOrWhiteSpace(s.IdempotencyColumns)
            && s.IdempotencyColumns
                 .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                 .Contains(m.TargetColumn, StringComparer.OrdinalIgnoreCase));

        var col = m.TargetColumn; var grp = m.RowGroup;
        _db.Remove(m);
        await _db.SaveChangesAsync();

        TempData["ok"] = referencedAsKey
            ? $"Mapping deleted — but {col} is named in the duplicate-detection key of row group " +
              $"'{grp}'. That key can no longer be formed; review it before the next batch."
            : "Mapping deleted.";

        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// Interactive Batch Mapping view.
    /// Allows multi-selecting tags, choosing a target table, and bulk mapping columns.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Batch(string? server, string? device, string? q)
    {
        var rawTags = await _db.TagMaster.AsNoTracking()
            .Where(t => t.Enabled && !string.IsNullOrEmpty(t.TagKey))
            .OrderBy(t => t.TagKey)
            .Select(t => new { TagKey = t.TagKey!, DataType = t.DataType.ToString(), t.DeviceKey })
            .ToListAsync();

        var deviceServers = await _db.DeviceMaster.AsNoTracking()
            .Select(d => new { d.DeviceKey, d.ServerId })
            .ToDictionaryAsync(d => d.DeviceKey, d => d.ServerId);

        var mappedCounts = await _db.TagWriteMapping.AsNoTracking()
            .Where(m => m.SourceType == "Tag" && !string.IsNullOrEmpty(m.TagKey))
            .GroupBy(m => m.TagKey!)
            .Select(g => new { TagKey = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.TagKey, x => x.Count);

        var tables = await _schemaService.GetWritableTablesAsync();

        var existingGroups = await _db.TagWriteMapping.AsNoTracking()
            .Where(m => !string.IsNullOrEmpty(m.RowGroup) && !string.IsNullOrEmpty(m.TargetTable))
            .GroupBy(m => new { m.TargetTable, RowGroup = m.RowGroup! })
            .Select(g => new ExistingRowGroupInfo
            {
                TargetTable = g.Key.TargetTable,
                RowGroup = g.Key.RowGroup,
                ColumnCount = g.Count()
            })
            .OrderBy(g => g.TargetTable)
            .ThenBy(g => g.RowGroup)
            .ToListAsync();

        var tagItems = rawTags.Select(t => new BatchMappingTagItem
        {
            TagKey = t.TagKey,
            DataType = t.DataType,
            ServerId = deviceServers.GetValueOrDefault(t.DeviceKey) ?? "",
            DeviceKey = t.DeviceKey ?? "",
            IsMapped = mappedCounts.ContainsKey(t.TagKey),
            MappedCount = mappedCounts.GetValueOrDefault(t.TagKey, 0)
        }).ToList();

        var vm = new BatchMappingViewModel
        {
            Tags = tagItems,
            Tables = tables.ToList(),
            Servers = tagItems.Select(t => t.ServerId).Where(s => !string.IsNullOrEmpty(s)).Distinct().OrderBy(s => s).ToList(),
            Devices = tagItems.Select(t => t.DeviceKey).Where(d => !string.IsNullOrEmpty(d)).Distinct().OrderBy(d => d).ToList(),
            ExistingRowGroups = existingGroups,
            Operations = Operations,
            Triggers = Triggers,
            Aggregates = Aggregates
        };

        return View(vm);
    }

    /// <summary>
    /// Retrieves column names and types dynamically for a selected table from SQL Server schema.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetTableColumns(string table)
    {
        if (string.IsNullOrWhiteSpace(table))
            return Json(Array.Empty<TableColumnInfo>());

        var columns = await _schemaService.GetTableColumnsAsync(table.Trim());
        return Json(columns);
    }

    /// <summary>
    /// Loads all mappings belonging to an existing TargetTable + RowGroup for bulk editing.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> LoadRowGroup(string targetTable, string rowGroup)
    {
        if (string.IsNullOrWhiteSpace(targetTable) || string.IsNullOrWhiteSpace(rowGroup))
            return BadRequest("targetTable and rowGroup are required.");

        var rows = await _db.TagWriteMapping.AsNoTracking()
            .Where(m => m.TargetTable == targetTable.Trim() && m.RowGroup == rowGroup.Trim())
            .OrderBy(m => m.Id)
            .ToListAsync();

        if (rows.Count == 0)
            return NotFound(new { message = $"No mappings found for {targetTable} / {rowGroup}." });

        var tTrim = targetTable.Trim();
        var gTrim = rowGroup.Trim();

        var postActions = (await _db.MappingPostAction.AsNoTracking()
            .OrderBy(p => p.Order)
            .ThenBy(p => p.Id)
            .ToListAsync())
            .Where(p => string.Equals(p.TargetTable?.Trim(), tTrim, StringComparison.OrdinalIgnoreCase)
                     && string.Equals(p.RowGroup?.Trim(), gTrim, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var lead = rows[0];
        return Json(new
        {
            targetTable = lead.TargetTable,
            rowGroup = lead.RowGroup ?? "",
            operation = lead.Operation,
            trigger = lead.Trigger,
            triggerTagKey = lead.TriggerTagKey ?? "",
            triggerEdgeMode = lead.TriggerEdgeMode,
            intervalMs = lead.IntervalMs,
            intervalTagKey = lead.IntervalTagKey ?? "",
            intervalTagUnit = lead.IntervalTagUnit,
            enableTagKey = lead.EnableTagKey ?? "",
            enableTagValue = lead.EnableTagValue,
            conditionsJson = lead.ConditionsJson ?? "",
            conditionLogic = string.IsNullOrWhiteSpace(lead.ConditionLogic) ? "AND" : lead.ConditionLogic,
            dwellMs = lead.DwellMs,
            cooldownMs = lead.CooldownMs,
            heartbeatIntervalMs = lead.HeartbeatIntervalMs,
            suppressStartupEdge = lead.SuppressStartupEdge,
            idempotencyColumns = lead.IdempotencyColumns ?? "",
            keyColumn = lead.KeyColumn ?? "",
            keyTagKey = lead.KeyTagKey ?? "",
            goodQualityOnly = lead.GoodQualityOnly,
            enabled = lead.Enabled,
            mappings = rows.Select(r => new BatchMappingRow
            {
                Id = r.Id,
                SourceType = r.SourceType,
                TagKey = r.TagKey ?? "",
                ConstantValue = r.ConstantValue,
                TimestampFormat = r.TimestampFormat,
                TargetColumn = r.TargetColumn,
                Aggregate = r.Aggregate,
                Scale = r.Scale,
                Offset = r.Offset,
                FormatString = r.FormatString
            }).ToList(),
            postActions = postActions.Select(p => new BatchPostActionRow
            {
                Id = p.Id,
                TagKey = p.TagKey,
                Value = p.Value,
                ValueType = p.ValueType,
                Order = p.Order,
                Enabled = p.Enabled
            }).ToList()
        });
    }

    /// <summary>
    /// Dry-run SQL preview: resolves live values (when Worker is online) + Constant/Now values
    /// and renders the exact parameterized INSERT/UPDATE/UPSERT statement without touching SQL.
    /// </summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DryRunPreview([FromBody] BatchMappingSaveRequest request, CancellationToken ct)
    {
        if (request == null || request.Mappings == null || request.Mappings.Count == 0)
            return Json(new { success = false, message = "Select at least one tag/constant/now row first." });

        if (string.IsNullOrWhiteSpace(request.TargetTable))
            return Json(new { success = false, message = "Target table is required for SQL preview." });

        static string SafeIdent(string? s)
        {
            if (string.IsNullOrWhiteSpace(s) || !Regex.IsMatch(s.Trim(), @"^[A-Za-z_][A-Za-z0-9_]*$"))
                throw new ArgumentException($"Unsafe SQL identifier: '{s}'.");
            return $"[{s.Trim()}]";
        }

        var liveMap = new Dictionary<string, (string Value, string Quality)>(StringComparer.OrdinalIgnoreCase);
        bool workerOnline = false;
        try
        {
            int port = Math.Clamp(_options.Service.HealthPort, 1, 65535);
            using var resp = await DryRunLoopbackClient.GetAsync($"http://127.0.0.1:{port}/live/snapshot", ct).ConfigureAwait(false);
            if (resp.IsSuccessStatusCode)
            {
                var json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty("tags", out var tagsArr))
                {
                    workerOnline = true;
                    foreach (var t in tagsArr.EnumerateArray())
                    {
                        var server = t.TryGetProperty("serverId", out var sv) ? sv.GetString() ?? "" : "";
                        var tag = t.TryGetProperty("tagName", out var tn) ? tn.GetString() ?? "" : "";
                        var val = t.TryGetProperty("value", out var vv) ? vv.GetString() ?? "" : "";
                        var q = t.TryGetProperty("quality", out var qv) ? qv.GetString() ?? "Unknown" : "Unknown";
                        if (!string.IsNullOrEmpty(tag))
                        {
                            liveMap[tag] = (val, q);
                            if (!string.IsNullOrEmpty(server))
                                liveMap[$"{server}.{tag}"] = (val, q);
                        }
                    }
                }
            }
        }
        catch { /* Worker offline — preview still renders SQL with <no live value> placeholders */ }

        string ResolveTagDisplay(string? tagKey, double scale, double offset, string? fmt, out string rawDisplay, out string sourceStatus)
        {
            rawDisplay = "<no live reading>";
            sourceStatus = workerOnline ? "No Reading Yet" : "Worker Offline";
            if (string.IsNullOrWhiteSpace(tagKey)) return "<null>";

            var bare = tagKey.Contains('.') ? tagKey[(tagKey.LastIndexOf('.') + 1)..] : tagKey;
            if (!liveMap.TryGetValue(tagKey, out var entry) && !liveMap.TryGetValue(bare, out entry))
                return "<sample>";

            rawDisplay = entry.Value;
            sourceStatus = $"{entry.Quality}";
            if (double.TryParse(entry.Value, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var num))
            {
                var scaled = (num * (scale == 0 ? 1.0 : scale)) + offset;
                return !string.IsNullOrWhiteSpace(fmt)
                    ? scaled.ToString(fmt, System.Globalization.CultureInfo.InvariantCulture)
                    : scaled.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);
            }
            return entry.Value;
        }

        try
        {
            var tableIdent = SafeIdent(request.TargetTable);
            var now = DateTimeOffset.Now;
            var cols = new List<object>();
            var colNames = new List<string>();
            var paramNames = new List<string>();

            int idx = 0;
            foreach (var m in request.Mappings)
            {
                if (string.IsNullOrWhiteSpace(m.TargetColumn)) continue;
                var colIdent = SafeIdent(m.TargetColumn);
                var pName = $"@p{idx++}";
                colNames.Add(colIdent);
                paramNames.Add(pName);

                var srcType = string.IsNullOrWhiteSpace(m.SourceType) ? "Tag" : m.SourceType.Trim();
                string rawVal, resolvedVal, srcDesc, qualityStatus;
                if (srcType.Equals("Constant", StringComparison.OrdinalIgnoreCase))
                {
                    rawVal = m.ConstantValue ?? "";
                    resolvedVal = rawVal;
                    srcDesc = "Constant";
                    qualityStatus = "Literal";
                }
                else if (srcType.Equals("Now", StringComparison.OrdinalIgnoreCase))
                {
                    rawVal = now.ToString("yyyy-MM-dd HH:mm:ss");
                    resolvedVal = string.IsNullOrWhiteSpace(m.TimestampFormat) ? rawVal : now.ToString(m.TimestampFormat);
                    srcDesc = string.IsNullOrWhiteSpace(m.TimestampFormat) ? "Now (ISO)" : $"Now ({m.TimestampFormat})";
                    qualityStatus = "Clock";
                }
                else
                {
                    resolvedVal = ResolveTagDisplay(m.TagKey, m.Scale, m.Offset, m.FormatString, out rawVal, out qualityStatus);
                    srcDesc = m.TagKey ?? "";
                }

                cols.Add(new
                {
                    column = m.TargetColumn.Trim(),
                    paramName = pName,
                    sourceType = srcType,
                    source = srcDesc,
                    rawValue = rawVal,
                    resolvedValue = resolvedVal,
                    status = qualityStatus
                });
            }

            if (colNames.Count == 0)
                return Json(new { success = false, message = "Assign at least one Target Column to preview SQL." });

            string sql;
            if (string.Equals(request.Operation, "Update", StringComparison.OrdinalIgnoreCase))
            {
                var sets = string.Join(", ", colNames.Zip(paramNames, (c, p) => $"{c} = {p}"));
                var keys = (request.KeyColumn ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                var where = keys.Length > 0
                    ? string.Join(" AND ", keys.Select((k, ki) => $"{SafeIdent(k)} = @k{ki}"))
                    : "<KeyColumn required>";
                sql = $"UPDATE {tableIdent}\nSET {sets}\nWHERE {where};";
            }
            else if (string.Equals(request.Operation, "Upsert", StringComparison.OrdinalIgnoreCase))
            {
                var keys = (request.KeyColumn ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                var keyCond = keys.Length > 0
                    ? string.Join(" AND ", keys.Select((k, ki) => $"t.{SafeIdent(k)} = @k{ki}"))
                    : "<KeyColumn required>";
                var sets = string.Join(", ", colNames.Zip(paramNames, (c, p) => $"t.{c} = {p}"));
                sql = $"IF EXISTS (SELECT 1 FROM {tableIdent} t WHERE {keyCond})\n  UPDATE t SET {sets} FROM {tableIdent} t WHERE {keyCond};\nELSE\n  INSERT INTO {tableIdent} ({string.Join(", ", colNames)})\n  VALUES ({string.Join(", ", paramNames)});";
            }
            else
            {
                sql = $"INSERT INTO {tableIdent} ({string.Join(", ", colNames)})\nVALUES ({string.Join(", ", paramNames)});";
            }

            return Json(new
            {
                success = true,
                workerOnline,
                sql,
                columns = cols
            });
        }
        catch (Exception ex)
        {
            return Json(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// Atomically validates and commits multiple tag mappings in a single SQL transaction.
    /// </summary>
    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CcsAuthPolicies.Engineering)]
    public async Task<IActionResult> BatchSave([FromBody] BatchMappingSaveRequest request)
    {
        if (request == null || request.Mappings == null || request.Mappings.Count == 0)
            return Json(new BatchMappingSaveResponse { Success = false, Message = "No tag mappings were selected or provided." });

        if (string.IsNullOrWhiteSpace(request.TargetTable))
            return Json(new BatchMappingSaveResponse { Success = false, Message = "Target table is required." });

        if (request.Operation is "Update" or "Upsert")
        {
            var kc = (request.KeyColumn ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var kt = (request.KeyTagKey ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            if (kc.Length == 0)
                return Json(new BatchMappingSaveResponse { Success = false, Message = "Update/Upsert requires at least one key column." });
            if (kt.Length == 0)
                return Json(new BatchMappingSaveResponse { Success = false, Message = "Update/Upsert requires the tag(s) supplying the key value(s)." });
            if (kc.Length != kt.Length)
                return Json(new BatchMappingSaveResponse { Success = false, Message = $"Key columns ({kc.Length}) and key tags ({kt.Length}) count must match." });
        }

        if (request.Trigger is "OnTrigger" or "OnBatchEnd" && string.IsNullOrWhiteSpace(request.TriggerTagKey))
            return Json(new BatchMappingSaveResponse { Success = false, Message = "This trigger requires a valid boolean trigger tag." });

        var user = User?.Identity?.Name ?? "configui";
        var now = DateTimeOffset.UtcNow;
        var entities = new List<TagWriteMapping>();
        var validationErrors = new List<string>();

        var ignoredSiblingIds = request.Mappings.Where(m => m.Id > 0).Select(m => m.Id).ToHashSet();
        if (request.ReplaceExistingGroup &&
            !string.IsNullOrWhiteSpace(request.OriginalTargetTable) &&
            !string.IsNullOrWhiteSpace(request.OriginalRowGroup))
        {
            var origTable = request.OriginalTargetTable.Trim();
            var origGroup = request.OriginalRowGroup.Trim();
            var oldIds = await _db.TagWriteMapping.AsNoTracking()
                .Where(x => x.TargetTable == origTable && x.RowGroup == origGroup)
                .Select(x => x.Id)
                .ToListAsync();
            foreach (var oldId in oldIds) ignoredSiblingIds.Add(oldId);
        }

        foreach (var item in request.Mappings)
        {
            var sourceType = string.IsNullOrWhiteSpace(item.SourceType) ? "Tag" : item.SourceType.Trim();
            if (!string.Equals(sourceType, "Tag", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(sourceType, "Constant", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(sourceType, "Now", StringComparison.OrdinalIgnoreCase))
            {
                validationErrors.Add($"Unsupported SourceType '{sourceType}'.");
                continue;
            }

            if (string.Equals(sourceType, "Tag", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(item.TagKey))
                continue;

            var label = string.Equals(sourceType, "Constant", StringComparison.OrdinalIgnoreCase)
                ? $"Constant '{item.TargetColumn}'"
                : string.Equals(sourceType, "Now", StringComparison.OrdinalIgnoreCase)
                    ? $"Now '{item.TargetColumn}'"
                    : item.TagKey.Trim();

            if (string.IsNullOrWhiteSpace(item.TargetColumn))
            {
                validationErrors.Add($"{label}: Target column is required.");
                continue;
            }

            if (string.Equals(sourceType, "Constant", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(item.ConstantValue))
            {
                validationErrors.Add($"Constant mapping for '{item.TargetColumn.Trim()}': Constant value is required.");
                continue;
            }

            var normalizedSource = string.Equals(sourceType, "Constant", StringComparison.OrdinalIgnoreCase)
                ? "Constant"
                : string.Equals(sourceType, "Now", StringComparison.OrdinalIgnoreCase)
                    ? "Now"
                    : "Tag";

            var entity = new TagWriteMapping
            {
                Id = item.Id,
                Name = normalizedSource switch
                {
                    "Constant" => $"[Const: {item.ConstantValue!.Trim()}] -> {request.TargetTable.Trim()}.{item.TargetColumn.Trim()}",
                    "Now" => $"[Now] -> {request.TargetTable.Trim()}.{item.TargetColumn.Trim()}",
                    _ => $"{item.TagKey.Trim()} -> {request.TargetTable.Trim()}.{item.TargetColumn.Trim()}"
                },
                TagKey = normalizedSource == "Tag" ? item.TagKey.Trim() : null,
                SourceType = normalizedSource,
                ConstantValue = normalizedSource == "Constant" ? item.ConstantValue : null,
                TimestampFormat = normalizedSource == "Now" && !string.IsNullOrWhiteSpace(item.TimestampFormat) ? item.TimestampFormat.Trim() : null,
                TargetTable = request.TargetTable.Trim(),
                TargetColumn = item.TargetColumn.Trim(),
                Operation = request.Operation,
                KeyColumn = string.IsNullOrWhiteSpace(request.KeyColumn) ? null : request.KeyColumn.Trim(),
                KeyTagKey = string.IsNullOrWhiteSpace(request.KeyTagKey) ? null : request.KeyTagKey.Trim(),
                RowGroup = string.IsNullOrWhiteSpace(request.RowGroup) ? null : request.RowGroup.Trim(),
                Trigger = request.Trigger,
                TriggerTagKey = request.Trigger is "OnTrigger" or "OnBatchEnd"
                    ? (string.IsNullOrWhiteSpace(request.TriggerTagKey) ? null : request.TriggerTagKey.Trim())
                    : null,
                TriggerEdgeMode = request.Trigger == "OnChange"
                    ? "AnyChange"
                    : NormalizeEdgeMode(request.Trigger, request.TriggerEdgeMode),
                IntervalMs = request.IntervalMs <= 0 ? 60000 : request.IntervalMs,
                IntervalTagKey = string.IsNullOrWhiteSpace(request.IntervalTagKey) ? null : request.IntervalTagKey.Trim(),
                IntervalTagUnit = string.IsNullOrWhiteSpace(request.IntervalTagUnit) ? "Seconds" : request.IntervalTagUnit.Trim(),
                EnableTagKey = string.IsNullOrWhiteSpace(request.EnableTagKey) ? null : request.EnableTagKey.Trim(),
                EnableTagValue = request.EnableTagValue,
                ConditionsJson = string.IsNullOrWhiteSpace(request.ConditionsJson) ? null : request.ConditionsJson.Trim(),
                ConditionLogic = string.Equals(request.ConditionLogic, "OR", StringComparison.OrdinalIgnoreCase) ? "OR" : "AND",
                DwellMs = Math.Max(0, request.DwellMs),
                CooldownMs = Math.Max(0, request.CooldownMs),
                HeartbeatIntervalMs = Math.Max(0, request.HeartbeatIntervalMs),
                SuppressStartupEdge = request.SuppressStartupEdge,
                IdempotencyColumns = string.IsNullOrWhiteSpace(request.IdempotencyColumns) ? null : request.IdempotencyColumns.Trim(),
                Aggregate = string.IsNullOrWhiteSpace(item.Aggregate) ? "Last" : item.Aggregate.Trim(),
                Scale = item.Scale != 0 ? item.Scale : 1.0,
                Offset = item.Offset,
                FormatString = string.IsNullOrWhiteSpace(item.FormatString) ? null : item.FormatString.Trim(),
                GoodQualityOnly = request.GoodQualityOnly,
                Enabled = request.Enabled,
                CreatedAtUtc = now,
                CreatedBy = user
            };

            var findings = await _validator.ValidateAsync(entity, default, ignoredSiblingIds);
            foreach (var f in findings.Where(f => f.IsError))
            {
                validationErrors.Add($"{label}: {f.Message}");
            }

            entities.Add(entity);
        }

        var duplicates = entities
            .Where(e => !string.IsNullOrEmpty(e.RowGroup) && !string.Equals(e.TargetTable, "TagHistory", StringComparison.OrdinalIgnoreCase))
            .GroupBy(e => new { e.TargetTable, RowGroup = e.RowGroup ?? "", e.TargetColumn })
            .Where(g => g.Count() > 1)
            .ToList();

        foreach (var dup in duplicates)
        {
            validationErrors.Add($"Target column '{dup.Key.TargetColumn}' is assigned {dup.Count()} times in table '{dup.Key.TargetTable}' (Group: '{dup.Key.RowGroup}'). Each column can only be written once per row.");
        }

        var postActionEntities = new List<MappingPostAction>();
        var submittedPostActions = request.PostActions ?? new List<BatchPostActionRow>();
        var validValueTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Bool", "Int", "Double", "String" };
        if (submittedPostActions.Count > 0)
        {
            var knownTags = (await _db.TagMaster.AsNoTracking().Select(t => t.TagKey).ToListAsync())
                .Where(k => !string.IsNullOrEmpty(k))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            int seq = 1;
            foreach (var pa in submittedPostActions)
            {
                if (string.IsNullOrWhiteSpace(pa.TagKey)) continue;
                var tk = pa.TagKey.Trim();
                if (!knownTags.Contains(tk))
                    validationErrors.Add($"Post Action tag '{tk}' does not exist in TagMaster.");

                var vt = string.IsNullOrWhiteSpace(pa.ValueType) ? "Int" : pa.ValueType.Trim();
                if (!validValueTypes.Contains(vt))
                    validationErrors.Add($"Post Action '{tk}': unsupported ValueType '{vt}'.");

                var val = (pa.Value ?? "").Trim();
                if (val.Length == 0)
                    validationErrors.Add($"Post Action '{tk}': Value is required.");

                postActionEntities.Add(new MappingPostAction
                {
                    Name = $"{(string.IsNullOrWhiteSpace(request.RowGroup) ? request.TargetTable.Trim() : request.RowGroup.Trim())} -> {tk} = {val}",
                    TargetTable = request.TargetTable.Trim(),
                    RowGroup = string.IsNullOrWhiteSpace(request.RowGroup) ? null : request.RowGroup.Trim(),
                    TagKey = tk,
                    Value = val,
                    ValueType = vt,
                    Order = pa.Order > 0 ? pa.Order : seq,
                    Enabled = pa.Enabled,
                    CreatedAtUtc = now,
                    CreatedBy = user
                });
                seq++;
            }
        }

        if (validationErrors.Count > 0)
        {
            return Json(new BatchMappingSaveResponse
            {
                Success = false,
                Message = $"Validation found {validationErrors.Count} issue(s).",
                Errors = validationErrors
            });
        }

        var submittedIds = request.Mappings.Where(m => m.Id > 0).Select(m => m.Id).ToHashSet();

        try
        {
            var strategy = _db.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                using var tx = await _db.Database.BeginTransactionAsync();

                if (request.ReplaceExistingGroup &&
                    !string.IsNullOrWhiteSpace(request.OriginalTargetTable) &&
                    !string.IsNullOrWhiteSpace(request.OriginalRowGroup))
                {
                    var origTable = request.OriginalTargetTable.Trim();
                    var origGroup = request.OriginalRowGroup.Trim();
                    var existingGroupRows = await _db.TagWriteMapping
                        .Where(m => m.TargetTable == origTable && m.RowGroup == origGroup)
                        .ToListAsync();

                    var toRemove = existingGroupRows.Where(e => !submittedIds.Contains(e.Id)).ToList();
                    if (toRemove.Count > 0)
                        _db.TagWriteMapping.RemoveRange(toRemove);

                    var existingById = existingGroupRows.ToDictionary(e => e.Id);
                    var toAdd = new List<TagWriteMapping>();

                    for (int i = 0; i < entities.Count; i++)
                    {
                        var srcId = request.Mappings[i].Id;
                        var entity = entities[i];
                        if (srcId > 0 && existingById.TryGetValue(srcId, out var existing))
                        {
                            existing.Name = entity.Name;
                            existing.TagKey = entity.TagKey;
                            existing.SourceType = entity.SourceType;
                            existing.ConstantValue = entity.ConstantValue;
                            existing.TimestampFormat = entity.TimestampFormat;
                            existing.TargetTable = entity.TargetTable;
                            existing.TargetColumn = entity.TargetColumn;
                            existing.Operation = entity.Operation;
                            existing.KeyColumn = entity.KeyColumn;
                            existing.KeyTagKey = entity.KeyTagKey;
                            existing.RowGroup = entity.RowGroup;
                            existing.Trigger = entity.Trigger;
                            existing.TriggerTagKey = entity.TriggerTagKey;
                            existing.TriggerEdgeMode = entity.TriggerEdgeMode;
                            existing.IntervalMs = entity.IntervalMs;
                            existing.IntervalTagKey = entity.IntervalTagKey;
                            existing.IntervalTagUnit = entity.IntervalTagUnit;
                            existing.EnableTagKey = entity.EnableTagKey;
                            existing.EnableTagValue = entity.EnableTagValue;
                            existing.ConditionsJson = entity.ConditionsJson;
                            existing.ConditionLogic = entity.ConditionLogic;
                            existing.DwellMs = entity.DwellMs;
                            existing.CooldownMs = entity.CooldownMs;
                            existing.HeartbeatIntervalMs = entity.HeartbeatIntervalMs;
                            existing.SuppressStartupEdge = entity.SuppressStartupEdge;
                            existing.IdempotencyColumns = entity.IdempotencyColumns;
                            existing.Aggregate = entity.Aggregate;
                            existing.Scale = entity.Scale;
                            existing.Offset = entity.Offset;
                            existing.FormatString = entity.FormatString;
                            existing.GoodQualityOnly = entity.GoodQualityOnly;
                            existing.Enabled = entity.Enabled;
                            existing.ModifiedAtUtc = now;
                            existing.ModifiedBy = user;
                        }
                        else
                        {
                            entity.Id = 0;
                            toAdd.Add(entity);
                        }
                    }

                    if (toAdd.Count > 0)
                        _db.TagWriteMapping.AddRange(toAdd);

                    // Sync MappingPostAction rows for this (TargetTable, RowGroup)
                    var existingPostActions = await _db.MappingPostAction
                        .Where(p => p.TargetTable == origTable && p.RowGroup == origGroup)
                        .ToListAsync();
                    var submittedPostIds = submittedPostActions.Where(p => p.Id > 0).Select(p => p.Id).ToHashSet();
                    var removePost = existingPostActions.Where(p => !submittedPostIds.Contains(p.Id)).ToList();
                    if (removePost.Count > 0)
                        _db.MappingPostAction.RemoveRange(removePost);

                    var existingPostById = existingPostActions.ToDictionary(p => p.Id);
                    var addPost = new List<MappingPostAction>();
                    for (int pi = 0; pi < postActionEntities.Count; pi++)
                    {
                        var srcPostId = submittedPostActions.Where(p => !string.IsNullOrWhiteSpace(p.TagKey)).ElementAtOrDefault(pi)?.Id ?? 0;
                        var pa = postActionEntities[pi];
                        if (srcPostId > 0 && existingPostById.TryGetValue(srcPostId, out var existingPa))
                        {
                            existingPa.Name = pa.Name;
                            existingPa.TargetTable = pa.TargetTable;
                            existingPa.RowGroup = pa.RowGroup;
                            existingPa.TagKey = pa.TagKey;
                            existingPa.Value = pa.Value;
                            existingPa.ValueType = pa.ValueType;
                            existingPa.Order = pa.Order;
                            existingPa.Enabled = pa.Enabled;
                            existingPa.ModifiedAtUtc = now;
                            existingPa.ModifiedBy = user;
                        }
                        else
                        {
                            addPost.Add(pa);
                        }
                    }
                    if (addPost.Count > 0)
                        _db.MappingPostAction.AddRange(addPost);
                }
                else
                {
                    foreach (var e in entities) e.Id = 0;
                    _db.TagWriteMapping.AddRange(entities);
                    if (postActionEntities.Count > 0)
                        _db.MappingPostAction.AddRange(postActionEntities);
                }

                await _db.SaveChangesAsync();
                await tx.CommitAsync();
            });

            var paSummary = postActionEntities.Count > 0 ? $" and {postActionEntities.Count} post action(s)" : "";
            return Json(new BatchMappingSaveResponse
            {
                Success = true,
                SavedCount = entities.Count,
                Message = request.ReplaceExistingGroup
                    ? $"Updated RowGroup '{request.RowGroup}' ({entities.Count} mappings{paSummary}) for table '{request.TargetTable}'."
                    : $"Successfully created {entities.Count} mappings{paSummary} for table '{request.TargetTable}'."
            });
        }
        catch (Exception ex)
        {
            var detail = ex.InnerException?.InnerException?.Message
                      ?? ex.InnerException?.Message
                      ?? ex.Message;
            return Json(new BatchMappingSaveResponse
            {
                Success = false,
                Message = $"Database transaction failed: {detail}",
                Errors = new List<string> { detail }
            });
        }
    }

    /// <summary>
    /// Parses an uploaded SFC Excel workbook (.xlsx) and returns the extracted steps for the specified phase.
    /// </summary>
    [HttpPost, ValidateAntiForgeryToken, Authorize(Policy = CcsAuthPolicies.Engineering)]
    [RequestFormLimits(MultipartBodyLengthLimit = 20_971_520)]
    public IActionResult ParseSfcExcel(IFormFile? file, string? phaseName)
    {
        if (file == null || file.Length == 0 ||
            !Path.GetExtension(file.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            return Json(new { success = false, message = "Please select a valid Excel file (.xlsx, max 20 MB) to upload." });
        }

        try
        {
            using var stream = file.OpenReadStream();
            var result = _excelParser.Parse(stream, phaseName);
            return Json(result);
        }
        catch (Exception ex)
        {
            return Json(new { success = false, message = $"Failed to parse Excel file: {ex.Message}" });
        }
    }
}
