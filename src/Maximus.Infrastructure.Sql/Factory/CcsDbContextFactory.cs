//using Microsoft.EntityFrameworkCore;
//using Maximus.Configuration;
//using Maximus.Infrastructure.Sql.Context;

//namespace Maximus.Infrastructure.Sql.Factory;

///// <summary>
///// Factory pattern for the DbContext options: selects the EF Core provider from
///// configuration (SqlServer | PostgreSql | Sqlite | MySql). Adding a provider is a
///// single case here — the repositories, context and model are untouched.
///// </summary>
//public static class CcsDbContextFactory
//{
//    public static void Configure(DbContextOptionsBuilder builder, DatabaseOptions db)
//    {
//        switch (db.Provider.Trim().ToLowerInvariant())
//        {
//            case "sqlserver" or "mssql":
//                builder.UseSqlServer(db.ConnectionString, o => o.CommandTimeout(db.CommandTimeoutSeconds));
//                break;
//            case "postgresql" or "postgres" or "npgsql":
//                builder.UseNpgsql(db.ConnectionString, o => o.CommandTimeout(db.CommandTimeoutSeconds));
//                break;
//            case "sqlite":
//                builder.UseSqlite(db.ConnectionString);
//                break;
//            case "mysql" or "mariadb":
//                builder.UseMySql(db.ConnectionString, ServerVersion.AutoDetect(db.ConnectionString),
//                    o => o.CommandTimeout(db.CommandTimeoutSeconds));
//                break;
//            default:
//                throw new NotSupportedException($"Unsupported database provider '{db.Provider}'. " +
//                    "Supported: SqlServer, PostgreSql, Sqlite, MySql.");
//        }
//    }
//}
using Microsoft.EntityFrameworkCore;
using Maximus.Configuration;
using Maximus.Infrastructure.Security;
using Maximus.Infrastructure.Sql.Context;

namespace Maximus.Infrastructure.Sql.Factory;

/// <summary>
/// Factory pattern for the DbContext options: selects the EF Core provider from
/// configuration (SqlServer | PostgreSql | Sqlite | MySql). Adding a provider is a
/// single case here — the repositories, context and model are untouched.
///
/// <para><b>Revised 2026-07-23 — transient SQL failures were not being retried.</b>
/// The 22-07 log at 05:41 shows a burst of forty
/// "An error occurred using the connection to database 'CCS' on server '.\WINCC'", each carrying
/// EF Core's own advice: <i>"Consider enabling transient error resiliency by adding
/// 'EnableRetryOnFailure'"</i>. It was not enabled, so a two-second SQL Server hiccup surfaced as
/// a hard sink failure, tripped the Polly circuit breaker and pushed live batch traffic into
/// store-and-forward. EnableRetryOnFailure handles the class of error Polly cannot — it knows
/// which SQL error numbers are genuinely transient and reopens the connection correctly.</para>
///
/// <para><b>Interaction with Polly.</b> Both layers now retry. That is intentional and safe here
/// because every statement the mapping sink issues is a single INSERT or a scoped UPDATE, and the
/// idempotency guard covers the duplicate case. Note that EF's execution strategy forbids
/// user-initiated transactions without ExecuteAsync — the sink opens none, so nothing changes.</para>
/// </summary>
public static class CcsDbContextFactory
{
    private static readonly SecretProtectionService SecretResolver = new();

    public static void Configure(DbContextOptionsBuilder builder, DatabaseOptions db)
    {
        string connStr = SecretResolver.ResolveConnectionString(db.ConnectionString);
        switch (db.Provider.Trim().ToLowerInvariant())
        {
            case "sqlserver" or "mssql":
                builder.UseSqlServer(connStr, o =>
                {
                    o.CommandTimeout(db.CommandTimeoutSeconds);
                    o.EnableRetryOnFailure(
                        maxRetryCount: 5,
                        maxRetryDelay: TimeSpan.FromSeconds(10),
                        errorNumbersToAdd: null);
                });
                break;

            case "postgresql" or "postgres" or "npgsql":
                builder.UseNpgsql(connStr, o =>
                {
                    o.CommandTimeout(db.CommandTimeoutSeconds);
                    o.EnableRetryOnFailure(
                        maxRetryCount: 5,
                        maxRetryDelay: TimeSpan.FromSeconds(10),
                        errorCodesToAdd: null);
                });
                break;

            case "sqlite":
                builder.UseSqlite(connStr);
                break;

            case "mysql" or "mariadb":
                builder.UseMySql(connStr, ServerVersion.AutoDetect(connStr), o =>
                {
                    o.CommandTimeout(db.CommandTimeoutSeconds);
                    o.EnableRetryOnFailure(
                        maxRetryCount: 5,
                        maxRetryDelay: TimeSpan.FromSeconds(10),
                        errorNumbersToAdd: null);
                });
                break;

            case "oracle":
                builder.UseOracle(connStr, o =>
                {
                    o.CommandTimeout(db.CommandTimeoutSeconds);
                });
                break;

            default:
                throw new NotSupportedException($"Unsupported database provider '{db.Provider}'. " +
                    "Supported: SqlServer, PostgreSql, Sqlite, MySql, Oracle.");
        }
    }
}
