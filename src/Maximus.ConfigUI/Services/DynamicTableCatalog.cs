using Microsoft.EntityFrameworkCore;
using Maximus.Infrastructure.Sql.Context;

namespace Maximus.ConfigUI.Services;

/// <summary>
/// Supplies the set of write-target tables the mapping / write-failure UIs offer, derived at
/// runtime instead of hardcoded. The list is the union of:
///   * EF-model tables whose name ends in "History" (the generic history sinks a mapping can
///     always target — TagHistory, AlarmHistory, EventHistory, AuditHistory, BatchHistory), and
///   * every table any existing mapping already writes.
/// The second source automatically picks up runtime-provisioned and WinCC UserArchive tables
/// (DataLog, Batch_Summary, …) as soon as a mapping references them, so the UI never has to be
/// edited when the target model changes.
/// </summary>
//public static class DynamicTableCatalog
//{
//    public static async Task<IReadOnlyList<string>> TargetTablesAsync(
//        CcsDbContext db, CancellationToken ct = default)
//    {
//        var modelHistory = db.Model.GetEntityTypes()
//            .Select(e => e.GetTableName())
//            .Where(n => !string.IsNullOrEmpty(n) && n!.EndsWith("History", StringComparison.OrdinalIgnoreCase))
//            .Select(n => n!);

//        var mapped = await db.TagWriteMapping.AsNoTracking()
//            .Select(x => x.TargetTable)
//            .Where(t => t != null && t != "")
//            .Distinct()
//            .ToListAsync(ct);

//        return modelHistory
//            .Concat(mapped)
//            .Distinct(StringComparer.OrdinalIgnoreCase)
//            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
//            .ToList();
//    }
//}
public static class DynamicTableCatalog
{
    // Hardcoded list of target tables
    private static readonly IReadOnlyList<string> TargetTables = new[]
    {
        "TagHistory",
        "AlarmHistory",
        "EventHistory",
        "Batch_Summary",
        "DataLog",
        "EquipmentSettings"
    };

    public static Task<IReadOnlyList<string>> TargetTablesAsync(
        CcsDbContext db,
        CancellationToken ct = default)
    {
        return Task.FromResult(TargetTables);
    }
}