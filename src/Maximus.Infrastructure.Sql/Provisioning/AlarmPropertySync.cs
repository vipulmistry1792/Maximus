using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Maximus.Infrastructure.Sql.Context;

namespace Maximus.Infrastructure.Sql.Provisioning;

/// <summary>
/// Keeps TagConfiguration.HasAlarm / AlarmType in step with AlarmConfiguration, so the alarm
/// property lives ON THE TAG. The ConfigUI (and anything else) can then ask "does this tag
/// alarm, and how?" straight from the tag row, with no join per reading.
///
/// AlarmConfiguration stays the single source of truth for the limits/bits themselves — this
/// only denormalises the yes/no + kind. Runs at startup and after every config reload, so it
/// self-heals if someone edits AlarmConfiguration directly in SQL.
/// </summary>
public sealed class AlarmPropertySync
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<AlarmPropertySync> _log;

    public AlarmPropertySync(IServiceScopeFactory scopeFactory, ILogger<AlarmPropertySync> log)
    { _scopeFactory = scopeFactory; _log = log; }

    public async Task SyncAsync(CancellationToken ct)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<CcsDbContext>();

        // TagKey -> the alarm kind defined for it (a word tag may carry many bit alarms).
        var alarmed = await ctx.AlarmConfiguration
            .Where(a => a.Enabled)
            .GroupBy(a => a.TagKey)
            .Select(g => new { TagKey = g.Key, Kind = g.Max(x => x.AlarmType) })
            .ToDictionaryAsync(x => x.TagKey, x => x.Kind, ct);

        var configs = await ctx.TagConfiguration.ToListAsync(ct);
        int changed = 0;

        foreach (var c in configs)
        {
            var has = alarmed.TryGetValue(c.TagKey, out var kind);
            var newType = has ? kind : null;

            if (c.HasAlarm != has || c.AlarmType != newType)
            {
                c.HasAlarm = has;
                c.AlarmType = newType;
                changed++;
            }
        }

        if (changed > 0)
        {
            await ctx.SaveChangesAsync(ct);
            _log.LogInformation("Alarm property sync: {Changed} tag(s) updated; {Alarmed} tag(s) now carry alarms.",
                changed, alarmed.Count);
        }
    }
}
