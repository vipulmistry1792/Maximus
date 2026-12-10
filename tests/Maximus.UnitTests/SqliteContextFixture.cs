using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Maximus.Infrastructure.Sql.Context;

namespace Maximus.UnitTests;

/// <summary>
/// Provides a real CcsDbContext backed by an open in-memory SQLite connection.
/// The connection is kept open for the fixture lifetime so the schema persists.
/// </summary>
public sealed class SqliteContextFixture : IDisposable
{
    private readonly SqliteConnection _conn;
    public SqliteContextFixture()
    {
        _conn = new SqliteConnection("Filename=:memory:");
        _conn.Open();
        using var ctx = CreateContext();
        ctx.Database.EnsureCreated();
    }

    public CcsDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<CcsDbContext>().UseSqlite(_conn).Options;
        return new CcsDbContext(options);
    }

    public void Dispose() => _conn.Dispose();
}
