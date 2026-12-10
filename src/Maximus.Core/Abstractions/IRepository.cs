using System.Linq.Expressions;
using Maximus.Core.Domain.Entities;

namespace Maximus.Core.Abstractions;

/// <summary>Generic repository (repository pattern) over an aggregate/entity.</summary>
public interface IRepository<T> where T : EntityBase
{
    Task<T?> GetByIdAsync(long id, CancellationToken ct);
    Task<IReadOnlyList<T>> ListAsync(Expression<Func<T, bool>>? predicate, CancellationToken ct);
    Task AddAsync(T entity, CancellationToken ct);
    Task AddRangeAsync(IEnumerable<T> entities, CancellationToken ct);
    void Update(T entity);
    void Remove(T entity);
}

/// <summary>Transaction boundary across repositories.</summary>
public interface IUnitOfWork : IAsyncDisposable
{
    IRepository<T> Repository<T>() where T : EntityBase;
    Task<int> SaveChangesAsync(CancellationToken ct);
    Task ExecuteInTransactionAsync(Func<CancellationToken, Task> work, CancellationToken ct);
    /// <summary>Provider-optimised bulk insert for high-rate history.</summary>
    Task BulkInsertAsync<T>(IReadOnlyList<T> rows, CancellationToken ct) where T : EntityBase;
}
