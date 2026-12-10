using Microsoft.EntityFrameworkCore;
using Maximus.Core.Domain.Entities;
using Maximus.Infrastructure.Sql.Context;

namespace Maximus.ConfigUI.Services;

/// <summary>
/// Cross-mapping validation for <see cref="TagWriteMapping"/>.
///
/// ============================================================================
///  WHY THIS EXISTS
/// ============================================================================
/// <para><c>MappingsController.Save</c> validated only two things: that Update/Upsert had matching
/// key column and key tag counts, and that OnTrigger/OnBatchEnd had a trigger tag. Everything else
/// — including the fields that actually decide whether a GMP batch record survives — was free text
/// saved without a single check.</para>
///
/// <para>That is how <c>IdempotencyColumns = 'Batch_Control'</c> reached production on all four
/// batch-data row groups. <c>Batch_Control</c> is fed from <c>Maximus.BatchID</c>, which is reused for
/// every lot and every cleaning cycle of a batch, so the sink's duplicate-detection guard matched
/// the first row of the day and silently skipped every later batch — while still completing the PLC
/// handshake that asserts the record was stored. On 22-07-2026 that cost five of six batch detail
/// records. Nothing in the UI would have stopped an operator entering it, and nothing in the UI
/// would have shown it was wrong afterwards.</para>
///
/// <para>Validation belongs here rather than in the sink because the sink runs unattended at
/// 03:00 with nobody to tell. The ConfigUI is the only point in the system where a human is present
/// and can still be asked "did you mean this?".</para>
///
/// <para><b>Errors</b> block the save. <b>Warnings</b> do not — they are surfaced on the page,
/// because some are legitimate on a partially-built configuration and a hard block would make the
/// UI unusable during commissioning.</para>
/// </summary>
public sealed class MappingValidator
{
    private readonly CcsDbContext _db;
    public MappingValidator(CcsDbContext db) => _db = db;

    public sealed record Finding(string Field, string Message, bool IsError);

    /// <summary>
    /// Columns that, on their own, are never a safe duplicate-detection key because they are
    /// constant across every cycle of a batch. Each needs a time or sequence discriminator
    /// alongside it.
    /// </summary>
    private static readonly string[] NonDiscriminatingKeys =
    {
        "Batch_Control", "BatchId", "Batch", "Recipe_Name", "RecipeName", "Device", "Machine"
    };

    /// <summary>
    /// Column-name fragments that DO discriminate one cycle from the next — a timestamp, a lot or a
    /// charge. An idempotency key containing at least one of these is accepted.
    /// </summary>
    private static readonly string[] DiscriminatingFragments =
    {
        "Start", "End", "Time", "Date", "Lot", "Charge", "Seq", "Cycle", "Path"
    };

    public async Task<IReadOnlyList<Finding>> ValidateAsync(
        TagWriteMapping m,
        CancellationToken ct = default,
        IReadOnlySet<long>? ignoreSiblingIds = null)
    {
        var findings = new List<Finding>();

        // Sibling mappings that will be combined into the SAME row by the sink.
        // The sink groups on (TargetTable, RowGroup ?? TagKey).
        var groupDiscriminator = m.RowGroup ?? m.TagKey;
        var siblings = (await _db.TagWriteMapping.AsNoTracking()
            .Where(x => x.TargetTable == m.TargetTable
                     && (x.RowGroup ?? x.TagKey) == groupDiscriminator
                     && x.Id != m.Id
                     && x.Enabled)
            .ToListAsync(ct))
            .Where(x => ignoreSiblingIds is null || !ignoreSiblingIds.Contains(x.Id))
            .ToList();

        // ---------------------------------------------------------------- source tag exists
        if (m.SourceType == "Tag")
        {
            var tag = await _db.TagMaster.AsNoTracking().FirstOrDefaultAsync(t => t.TagKey == m.TagKey, ct);
            if (tag is null)
                findings.Add(new("TagKey",
                    $"'{m.TagKey}' does not exist in TagMaster. The sink will log \"No value found\" and " +
                    "the column will be silently omitted from the batch record.", true));
            else if (!tag.Enabled)
                findings.Add(new("TagKey",
                    $"'{m.TagKey}' exists but is DISABLED, so it is never acquired. The column will be " +
                    "silently omitted from every batch record.", true));
        }

        if (m.SourceType == "Constant" && string.IsNullOrWhiteSpace(m.ConstantValue))
            findings.Add(new("ConstantValue", "A Constant mapping needs a value.", true));

        // ---------------------------------------------------------------- trigger tag exists
        if (!string.IsNullOrWhiteSpace(m.TriggerTagKey))
        {
            var trig = await _db.TagMaster.AsNoTracking()
                .FirstOrDefaultAsync(t => t.TagKey == m.TriggerTagKey, ct);
            if (trig is null)
                findings.Add(new("TriggerTagKey",
                    $"Trigger tag '{m.TriggerTagKey}' does not exist in TagMaster. This row group can " +
                    "NEVER fire and no record will ever be written.", true));
            else if (!trig.Enabled)
                findings.Add(new("TriggerTagKey",
                    $"Trigger tag '{m.TriggerTagKey}' is DISABLED, so it is never acquired. This row " +
                    "group can never fire.", true));
        }
        // --------------------------------------------------------------- enable tag exists
        if (!string.IsNullOrWhiteSpace(m.EnableTagKey))
        {
            var gate = await _db.TagMaster.AsNoTracking()
                .FirstOrDefaultAsync(t => t.TagKey == m.EnableTagKey, ct);
            if (gate is null)
                findings.Add(new("EnableTagKey",
                    $"Enable tag '{m.EnableTagKey}' does not exist in TagMaster. The gate is treated as OFF, " +
                    "so interval logging for this mapping will never fire.", true));
            else if (!gate.Enabled)
                findings.Add(new("EnableTagKey",
                    $"Enable tag '{m.EnableTagKey}' is DISABLED, so it is never acquired. Interval logging " +
                    "for this mapping will never fire.", true));
            else if (m.Trigger is not "OnInterval" and not "OnChange")
                findings.Add(new("EnableTagKey",
                    $"Enable tag is set but Trigger is '{m.Trigger}'. The gate is only honoured for OnInterval and OnChange " +
                    "and will be silently ignored for other triggers.", false));
        }
        // ---------------------------------------------------------------- duplicate target column
        if (siblings.Any(s => string.Equals(s.TargetColumn, m.TargetColumn, StringComparison.OrdinalIgnoreCase)))
        {
            findings.Add(new("TargetColumn",
                $"Another enabled mapping in row group '{m.RowGroup}' already writes " +
                $"{m.TargetTable}.{m.TargetColumn}. The sink builds one dictionary per row, so whichever " +
                "is processed last silently wins and the other value is discarded.", true));
        }

        // ---------------------------------------------------------------- row-group consistency
        //
        // The sink takes members[0] as the "lead" and reads Operation, Trigger, TriggerTagKey,
        // KeyColumn, KeyTagKey and IdempotencyColumns from it ALONE. Divergent values on any other
        // member are ignored without warning — the operator sees the setting saved and believes it
        // is in effect.
        if (siblings.Count > 0)
        {
            var lead = siblings[0];

            void Diverges(string field, string? mine, string? theirs)
            {
                if (string.Equals(mine ?? "", theirs ?? "", StringComparison.OrdinalIgnoreCase)) return;
                findings.Add(new(field,
                    $"Row group '{m.RowGroup}' already uses {field} = '{theirs}'. All mappings in a row " +
                    $"group are written as ONE row and the sink reads {field} from the first member only, " +
                    $"so '{mine}' would be silently ignored.", true));
            }

            Diverges(nameof(m.Operation), m.Operation, lead.Operation);
            Diverges(nameof(m.Trigger), m.Trigger, lead.Trigger);
            Diverges(nameof(m.TriggerTagKey), m.TriggerTagKey, lead.TriggerTagKey);
            Diverges(nameof(m.TriggerEdgeMode), m.TriggerEdgeMode, lead.TriggerEdgeMode);
            Diverges(nameof(m.KeyColumn), m.KeyColumn, lead.KeyColumn);
            Diverges(nameof(m.KeyTagKey), m.KeyTagKey, lead.KeyTagKey);
            Diverges(nameof(m.IdempotencyColumns), m.IdempotencyColumns, lead.IdempotencyColumns);
            Diverges(nameof(m.TriggerTagKey), m.TriggerTagKey, lead.TriggerTagKey);
            Diverges(nameof(m.EnableTagKey), m.EnableTagKey, lead.EnableTagKey);   // ← new
            Diverges(
                nameof(m.EnableTagValue),
                m.EnableTagValue?.ToString(System.Globalization.CultureInfo.InvariantCulture),
                lead.EnableTagValue?.ToString(System.Globalization.CultureInfo.InvariantCulture));
            Diverges(nameof(m.KeyColumn), m.KeyColumn, lead.KeyColumn);
        }

        // ---------------------------------------------------------------- idempotency key
        await ValidateIdempotencyAsync(m, siblings, findings, ct);

        // ---------------------------------------------------------------- key columns are mapped
        if (m.Operation is "Update" or "Upsert")
        {
            var keyTags = (m.KeyTagKey ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (var kt in keyTags)
            {
                if (!await _db.TagMaster.AsNoTracking().AnyAsync(t => t.TagKey == kt && t.Enabled, ct))
                    findings.Add(new("KeyTagKey",
                        $"Key tag '{kt}' does not exist or is disabled. The sink cannot locate the row " +
                        "to update and the write will fail every time.", true));
            }

            if (m.Operation == "Update")
                findings.Add(new("Operation",
                    "Update stamps the NEWEST row matching the key. If the key tags lag the batch they " +
                    "belong to, an older batch is stamped instead — run db/11 CHECK 1 after go-live to " +
                    "confirm no row has an end time earlier than its start time.", false));
        }

        // ---------------------------------------------------------------- interval sanity
        if (m.Trigger == "OnInterval" && m.IntervalMs < 1000 && string.IsNullOrWhiteSpace(m.IntervalTagKey))
            findings.Add(new("IntervalMs",
                $"An interval of {m.IntervalMs} ms will write more than once a second, on every flush " +
                "batch. That is almost certainly not intended.", false));

        // ---------------------------------------------------------------- scale sanity
        if (m.Scale == 0)
            findings.Add(new("Scale",
                "Scale is 0, so every value written by this mapping will be 0. Use 1.0 for no scaling.", true));

        return findings;
    }

    /// <summary>
    /// The check that would have prevented the 22-07 loss.
    ///
    /// <para>Three things must hold for the sink's duplicate guard to be safe: every named column
    /// must actually be written by this row group (otherwise the guard cannot form the key), the
    /// key must contain something that distinguishes one cycle from the next, and Insert mappings
    /// into a batch table should have a key at all.</para>
    /// </summary>
    private async Task ValidateIdempotencyAsync(TagWriteMapping m, List<TagWriteMapping> siblings,
        List<Finding> findings, CancellationToken ct)
    {
        var isBatchTable = m.TargetTable.StartsWith("Batch", StringComparison.OrdinalIgnoreCase);

        if (string.IsNullOrWhiteSpace(m.IdempotencyColumns))
        {
            if (isBatchTable && m.Operation == "Insert")
                findings.Add(new("IdempotencyColumns",
                    $"{m.TargetTable} has no duplicate-detection key. If the PLC re-fires the trigger " +
                    "because a handshake write failed, the batch will be recorded twice.", false));
            return;
        }

        var keyCols = m.IdempotencyColumns
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();

        // Every key column must be produced by this row group, otherwise the sink cannot build the
        // key. It now abandons the guard and inserts anyway (a visible duplicate beats an invisible
        // loss), but the operator should be told at configuration time.
        var produced = siblings.Select(s => s.TargetColumn)
            .Append(m.TargetColumn)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var notProduced = keyCols.Where(c => !produced.Contains(c)).ToList();
        if (notProduced.Count > 0)
        {
            findings.Add(new("IdempotencyColumns",
                $"These key column(s) are not written by row group '{m.RowGroup}': " +
                $"{string.Join(", ", notProduced)}. The sink cannot form the key, so it will skip the " +
                "duplicate check entirely and log an error on every write.", true));
        }

        // THE BIG ONE. A key made only of batch-constant columns matches the first row of the batch
        // and every later cycle is silently discarded.
        var hasDiscriminator = keyCols.Any(c =>
            DiscriminatingFragments.Any(f => c.Contains(f, StringComparison.OrdinalIgnoreCase)));

        var allNonDiscriminating = keyCols.All(c =>
            NonDiscriminatingKeys.Contains(c, StringComparer.OrdinalIgnoreCase));

        if (!hasDiscriminator && allNonDiscriminating)
        {
            var suggestion = produced.FirstOrDefault(c =>
                DiscriminatingFragments.Any(f => c.Contains(f, StringComparison.OrdinalIgnoreCase)));

            findings.Add(new("IdempotencyColumns",
                $"'{m.IdempotencyColumns}' is constant for every cycle of a batch, so after the FIRST " +
                $"row exists the guard matches it and every later batch is silently skipped and reported " +
                $"as success — the PLC handshake still completes and the record is lost. This is exactly " +
                $"what cost five of six batch records on 22-07-2026. Add a column that changes per cycle" +
                (suggestion is null ? "." : $", for example '{m.IdempotencyColumns},{suggestion}'."), true));
        }
        else if (!hasDiscriminator)
        {
            findings.Add(new("IdempotencyColumns",
                $"'{m.IdempotencyColumns}' may not distinguish one cycle of a batch from the next. " +
                "Confirm that at least one of these columns changes on every cycle, or later batches " +
                "will be treated as duplicates and dropped.", false));
        }

        await Task.CompletedTask;
    }

    /// <summary>
    /// Whole-configuration sweep for the dashboard: every row group checked at once, so problems
    /// that only exist BETWEEN mappings are visible without opening each one.
    /// </summary>
    public async Task<IReadOnlyList<(string Group, Finding Finding)>> ValidateAllAsync(CancellationToken ct = default)
    {
        var all = await _db.TagWriteMapping.AsNoTracking().Where(x => x.Enabled).ToListAsync(ct);
        var results = new List<(string, Finding)>();

        foreach (var g in all.GroupBy(x => (x.TargetTable, Key: x.RowGroup ?? x.TagKey)))
        {
            var members = g.ToList();
            var lead = members[0];
            var label = $"{g.Key.TargetTable} / {g.Key.Key}";

            // Duplicate target columns within the group.
            foreach (var dup in members.GroupBy(x => x.TargetColumn, StringComparer.OrdinalIgnoreCase)
                                       .Where(x => x.Count() > 1))
            {
                results.Add((label, new Finding("TargetColumn",
                    $"{dup.Count()} mappings write {dup.Key}; only one value survives.", true)));
            }

            // Divergent lead settings.
            foreach (var field in new (string Name, Func<TagWriteMapping, string?> Get)[]
                     {
                         (nameof(TagWriteMapping.Operation),           x => x.Operation),
                         (nameof(TagWriteMapping.Trigger),             x => x.Trigger),
                         (nameof(TagWriteMapping.TriggerTagKey),       x => x.TriggerTagKey),
                         (nameof(TagWriteMapping.TriggerEdgeMode),     x => x.TriggerEdgeMode),
                         (nameof(TagWriteMapping.EnableTagKey),        x => x.EnableTagKey),
                         (nameof(TagWriteMapping.IdempotencyColumns),  x => x.IdempotencyColumns),
                     })
            {
                var distinct = members.Select(field.Get).Select(v => v ?? "")
                                      .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                if (distinct.Count > 1)
                    results.Add((label, new Finding(field.Name,
                        $"Members disagree on {field.Name} ({string.Join(" | ", distinct)}); the sink " +
                        $"uses '{field.Get(lead)}' from the first member and ignores the rest.", true)));
            }

            // The idempotency check, once per group.
            var findings = await ValidateIdempotencyOnlyAsync(lead, members, ct);
            foreach (var f in findings) results.Add((label, f));
        }

        return results;
    }

    private async Task<IReadOnlyList<Finding>> ValidateIdempotencyOnlyAsync(
        TagWriteMapping lead, List<TagWriteMapping> members, CancellationToken ct)
    {
        var findings = new List<Finding>();
        await ValidateIdempotencyAsync(lead, members.Where(x => x.Id != lead.Id).ToList(), findings, ct);
        return findings;
    }
}
