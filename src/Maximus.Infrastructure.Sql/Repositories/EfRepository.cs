using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Maximus.Core.Abstractions;
using Maximus.Core.Domain.Entities;
using Maximus.Infrastructure.Sql.Context;

namespace Maximus.Infrastructure.Sql.Repositories;

/// <summary>Generic EF Core repository (repository pattern) for any entity.</summary>
public sealed class EfRepository<T> : IRepository<T> where T : EntityBase
{
    private readonly CcsDbContext _ctx;
    private readonly DbSet<T> _set;
    public EfRepository(CcsDbContext ctx) { _ctx = ctx; _set = ctx.Set<T>(); }

    public async Task<T?> GetByIdAsync(long id, CancellationToken ct) => await _set.FindAsync([id], ct);

    public async Task<IReadOnlyList<T>> ListAsync(Expression<Func<T, bool>>? predicate, CancellationToken ct)
        => await (predicate is null ? _set : _set.Where(predicate)).AsNoTracking().ToListAsync(ct);

    public async Task AddAsync(T entity, CancellationToken ct) => await _set.AddAsync(entity, ct);
    public async Task AddRangeAsync(IEnumerable<T> entities, CancellationToken ct) => await _set.AddRangeAsync(entities, ct);
    public void Update(T entity) => _set.Update(entity);
    public void Remove(T entity) => _set.Remove(entity);
}
