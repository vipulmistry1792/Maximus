using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Maximus.Configuration;
using Maximus.Core.Abstractions;
using Maximus.Core.Domain;
using Maximus.Core.Domain.Entities;
using Maximus.Core.Enums;
using Maximus.Infrastructure.Sql.Context;

namespace Maximus.Infrastructure.Sql.Sinks;

/// <summary>
/// Store-and-forward buffer persisted in the StoreForwardQueue table (typically a
/// local SQLite catalog independent of the primary DB). When the primary database is
/// down, batches are serialized here; the StoreForward hosted service later re-drives
/// them. Batches exceeding max attempts are moved to the DeadLetterQueue.
/// </summary>
public sealed class StoreForwardStore : IStoreForwardStore
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly int _maxAttempts;
    private static readonly JsonSerializerOptions J = new() { };

    public StoreForwardStore(IServiceScopeFactory scopeFactory, PipelineOptions opt)
    { _scopeFactory = scopeFactory; _maxAttempts = opt.StoreForwardMaxAttempts; }

    public async Task PersistAsync(IReadOnlyList<TagReading> batch, CancellationToken ct)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<CcsDbContext>();
        ctx.StoreForwardQueue.Add(new StoreForwardQueue
        {
            Payload = JsonSerializer.Serialize(batch, J),
            State = ForwardState.Pending,
            Attempts = 0,
            EnqueuedUtc = DateTimeOffset.UtcNow,
            NextAttemptUtc = DateTimeOffset.UtcNow
        });
        await ctx.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<StoredBatch>> DequeueForForwardAsync(int max, CancellationToken ct)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<CcsDbContext>();
        var now = DateTimeOffset.UtcNow;
        var rows = await ctx.StoreForwardQueue
            .Where(x => x.State == ForwardState.Pending && (x.NextAttemptUtc == null || x.NextAttemptUtc <= now))
            .OrderBy(x => x.Id).Take(max).ToListAsync(ct);

        var result = new List<StoredBatch>(rows.Count);
        foreach (var row in rows)
        {
            var readings = JsonSerializer.Deserialize<List<TagReading>>(row.Payload, J) ?? new();
            result.Add(new StoredBatch(row.Id, readings, row.Attempts));
        }
        return result;
    }

    public async Task MarkForwardedAsync(long id, CancellationToken ct)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<CcsDbContext>();
        var row = await ctx.StoreForwardQueue.FindAsync([id], ct);
        if (row is null) return;
        row.State = ForwardState.Forwarded;
        await ctx.SaveChangesAsync(ct);
    }

    public async Task MarkFailedAsync(long id, string error, CancellationToken ct)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<CcsDbContext>();
        var row = await ctx.StoreForwardQueue.FindAsync([id], ct);
        if (row is null) return;
        row.Attempts++;
        row.LastError = error;
        // exponential backoff for next attempt
        row.NextAttemptUtc = DateTimeOffset.UtcNow.AddSeconds(Math.Min(300, Math.Pow(2, row.Attempts)));
        if (row.Attempts >= _maxAttempts) { row.State = ForwardState.DeadLettered; }
        await ctx.SaveChangesAsync(ct);
        if (row.State == ForwardState.DeadLettered) await DeadLetterInternal(ctx, row, "Max attempts exceeded", ct);
    }

    public async Task DeadLetterAsync(long id, string reason, CancellationToken ct)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<CcsDbContext>();
        var row = await ctx.StoreForwardQueue.FindAsync([id], ct);
        if (row is null) return;
        row.State = ForwardState.DeadLettered;
        await DeadLetterInternal(ctx, row, reason, ct);
    }

    private static async Task DeadLetterInternal(CcsDbContext ctx, StoreForwardQueue row, string reason, CancellationToken ct)
    {
        ctx.DeadLetterQueue.Add(new DeadLetterQueue
        {
            Payload = row.Payload, Reason = reason, Attempts = row.Attempts,
            FirstFailedUtc = row.EnqueuedUtc, LastFailedUtc = DateTimeOffset.UtcNow
        });
        await ctx.SaveChangesAsync(ct);
    }

    public async Task<int> PendingCountAsync(CancellationToken ct)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<CcsDbContext>();
        return await ctx.StoreForwardQueue.CountAsync(x => x.State == ForwardState.Pending, ct);
    }
}
