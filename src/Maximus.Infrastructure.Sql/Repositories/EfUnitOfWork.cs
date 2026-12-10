using Microsoft.EntityFrameworkCore;
using Maximus.Core.Abstractions;
using Maximus.Core.Domain.Entities;
using Maximus.Infrastructure.Sql.Context;

namespace Maximus.Infrastructure.Sql.Repositories;

/// <summary>
/// Unit of work over the EF Core context. Provides per-entity repositories, a
/// transaction helper, and a provider-aware bulk insert used by the high-rate
/// history path (AddRange + single SaveChanges with AutoDetectChanges disabled;
/// swap in a bulk-copy extension for extreme throughput).
/// </summary>
public sealed class EfUnitOfWork : IUnitOfWork
{
    private readonly CcsDbContext _ctx;
    private readonly Dictionary<Type, object> _repos = new();
    public EfUnitOfWork(CcsDbContext ctx) { _ctx = ctx; }

    public IRepository<T> Repository<T>() where T : EntityBase
    {
        if (!_repos.TryGetValue(typeof(T), out var repo))
        {
            repo = new EfRepository<T>(_ctx);
            _repos[typeof(T)] = repo;
        }
        return (IRepository<T>)repo;
    }

    public Task<int> SaveChangesAsync(CancellationToken ct) => _ctx.SaveChangesAsync(ct);

    public async Task ExecuteInTransactionAsync(Func<CancellationToken, Task> work, CancellationToken ct)
    {
        // SQLite in tests may not support ambient transactions identically; guard.
        await using var tx = await _ctx.Database.BeginTransactionAsync(ct);
        try { await work(ct); await _ctx.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch { await tx.RollbackAsync(ct); throw; }
    }

    public async Task BulkInsertAsync<T>(IReadOnlyList<T> rows, CancellationToken ct) where T : EntityBase
    {
        if (rows.Count == 0) return;
        var auto = _ctx.ChangeTracker.AutoDetectChangesEnabled;
        _ctx.ChangeTracker.AutoDetectChangesEnabled = false;
        try
        {
            await _ctx.Set<T>().AddRangeAsync(rows, ct);
            await _ctx.SaveChangesAsync(ct);
        }
        finally
        {
            _ctx.ChangeTracker.AutoDetectChangesEnabled = auto;
            _ctx.ChangeTracker.Clear(); // keep the tracker small on the hot path
        }
    }

    public ValueTask DisposeAsync() => _ctx.DisposeAsync();
}
