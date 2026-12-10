using Microsoft.Extensions.DependencyInjection;
using Maximus.Core.Abstractions;
using Maximus.Core.Domain;
using Maximus.Core.Domain.Entities;

namespace Maximus.Infrastructure.Sql.Sinks;

/// <summary>
/// Durable sink: maps readings to TagHistory rows and bulk-inserts them. Named "Sql*"
/// so the BatchDispatcher treats it as the system of record (failure => store-and-forward).
/// Resolves a scoped IUnitOfWork per batch because the context is scoped.
/// </summary>
public sealed class SqlTagHistorySink : ITagDataSink
{
    private readonly IServiceScopeFactory _scopeFactory;
    public string Name => "SqlTagHistorySink";

    public SqlTagHistorySink(IServiceScopeFactory scopeFactory) => _scopeFactory = scopeFactory;

    public async Task WriteBatchAsync(IReadOnlyList<TagReading> batch, CancellationToken ct)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var rows = new List<TagHistory>(batch.Count);
        foreach (var r in batch)
        {
            rows.Add(new TagHistory
            {
                Machine = r.Machine,
                TagName = r.TagName,
                Value = r.AsDouble(),
                StringValue = r.Value?.ToString(),
                Quality = r.Quality,
                SourceTimestampUtc = r.SourceTimestamp,
                ServerTimestampUtc = r.ServerTimestamp,
                Status = r.Status
            });
        }
        await uow.BulkInsertAsync(rows, ct);
    }
}
