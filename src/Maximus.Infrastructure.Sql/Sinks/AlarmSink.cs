using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Maximus.Application.Alarms;
using Maximus.Core.Abstractions;
using Maximus.Core.Domain;
using Maximus.Infrastructure.Sql.Context;

namespace Maximus.Infrastructure.Sql.Sinks;

/// <summary>
/// Pipeline sink that runs every reading through the <see cref="AlarmEvaluator"/> using the
/// limits the operator configured in the ConfigUI, then persists the resulting AlarmHistory
/// rows (raises) and stamps ClearedUtc on return-to-normal (clears).
///
/// Deliberately NOT named "Sql*" so that an alarm-write failure does not divert the whole
/// batch into store-and-forward — historisation of the process values is the system of
/// record and must not be blocked by an alarm-table problem.
/// </summary>
public sealed class AlarmSink : ITagDataSink
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfigurationStore _config;
    private readonly AlarmEvaluator _evaluator;
    private readonly ILogger<AlarmSink> _log;

    public string Name => "AlarmSink";

    public AlarmSink(IServiceScopeFactory scopeFactory, IConfigurationStore config,
        AlarmEvaluator evaluator, ILogger<AlarmSink> log)
    { _scopeFactory = scopeFactory; _config = config; _evaluator = evaluator; _log = log; }

    public async Task WriteBatchAsync(IReadOnlyList<TagReading> batch, CancellationToken ct)
    {
        var configs = await _config.GetAlarmConfigsAsync(ct);
        if (configs.Count == 0) return;

        // Alarm configs are keyed by TagKey ("Device.Tag"); readings carry the bare tag name.
        // One word tag carries MANY bit alarms, so GROUP rather than key 1:1.
        // ToDictionary here would throw on the first duplicate word tag.
        var byTag = configs
            .GroupBy(c => c.TagKey.Contains('.') ? c.TagKey[(c.TagKey.LastIndexOf('.') + 1)..] : c.TagKey,
                     StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        var raises = new List<Core.Domain.Entities.AlarmHistory>();
        var clears = new List<string>();

        foreach (var r in batch)
        {
            if (!byTag.TryGetValue(r.TagName, out var cfgs)) continue;
            foreach (var cfg in cfgs)
            {
                var (raise, clear) = _evaluator.Evaluate(r, cfg);
                raises.AddRange(raise);
                clears.AddRange(clear);
            }
        }

        if (raises.Count == 0 && clears.Count == 0) return;

        await using var scope = _scopeFactory.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<CcsDbContext>();

        if (raises.Count > 0)
            await ctx.AlarmHistory.AddRangeAsync(raises, ct);

        // Clear = stamp ClearedUtc on the newest open alarm for that tag.
        foreach (var key in clears)
        {
            var parts = key.Split('|');
            if (parts.Length != 2) continue;
            var tagKey = parts[0];
            var tagName = tagKey.Contains('.') ? tagKey[(tagKey.LastIndexOf('.') + 1)..] : tagKey;

            var open = await ctx.AlarmHistory
                .Where(a => a.TagName == tagName && a.ClearedUtc == null)
                .OrderByDescending(a => a.RaisedUtc)
                .FirstOrDefaultAsync(ct);
            if (open is not null) open.ClearedUtc = DateTimeOffset.UtcNow;
        }

        await ctx.SaveChangesAsync(ct);
        if (raises.Count > 0)
            _log.LogInformation("Alarms: {Raised} raised, {Cleared} cleared", raises.Count, clears.Count);
    }
}
