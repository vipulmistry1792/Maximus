using System.Data;
using Maximus.Configuration;
using Maximus.Core.Abstractions;
using Maximus.Infrastructure.Sql.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Maximus.Infrastructure.Sql.Ha;

/// <summary>
/// Database-backed active/standby leader lease coordinator for redundant Maximus.Worker nodes.
/// When <see cref="ServiceOptions.EnableLeaderElection"/> is false, the node is always active
/// in "Standalone" mode without touching the database.
/// </summary>
public sealed class SqlWorkerLeaseCoordinator : IWorkerLeaseCoordinator
{
    private const string LeaseKey = "primary-worker";

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ServiceOptions _serviceOptions;
    private readonly ILogger<SqlWorkerLeaseCoordinator> _log;
    private volatile bool _tableEnsured;
    private volatile bool _isLeader;
    private string _currentLeaderNodeId;

    public SqlWorkerLeaseCoordinator(
        IServiceScopeFactory scopeFactory,
        CcsOptions options,
        ILogger<SqlWorkerLeaseCoordinator> log)
    {
        _scopeFactory = scopeFactory;
        _serviceOptions = options.Service;
        _log = log;
        _currentLeaderNodeId = string.IsNullOrWhiteSpace(_serviceOptions.NodeId)
            ? Environment.MachineName
            : _serviceOptions.NodeId.Trim();
        _isLeader = !_serviceOptions.EnableLeaderElection;
    }

    public bool IsLeader => _isLeader;
    public string CurrentLeaderNodeId => _currentLeaderNodeId;
    public string HaRole => !_serviceOptions.EnableLeaderElection
        ? "Standalone"
        : (_isLeader ? "Active" : "Standby");

    public async Task<bool> TryAcquireOrRenewAsync(CancellationToken ct = default)
    {
        if (!_serviceOptions.EnableLeaderElection)
        {
            _isLeader = true;
            return true;
        }

        var nodeId = string.IsNullOrWhiteSpace(_serviceOptions.NodeId)
            ? Environment.MachineName
            : _serviceOptions.NodeId.Trim();
        var leaseSeconds = Math.Clamp(_serviceOptions.LeaseDurationSeconds, 5, 300);
        var nowUtc = DateTime.UtcNow;
        var expiresUtc = nowUtc.AddSeconds(leaseSeconds);

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<CcsDbContext>();
            var conn = db.Database.GetDbConnection();
            if (conn.State != ConnectionState.Open)
                await conn.OpenAsync(ct);

            var provider = db.Database.ProviderName ?? "";
            var dialect = DetectDialect(provider);
            if (!_tableEnsured)
            {
                await EnsureLeaseTableAsync((System.Data.Common.DbConnection)conn, dialect, ct);
                _tableEnsured = true;
            }

            var tbl = TableExpr(dialect);
            string P(string n) => dialect == DbDialect.Oracle ? $":{n}" : $"@{n}";

            // 1. Atomic conditional update: acquire if expired OR renew if we already hold it
            using (var upd = CreateCmd(conn, dialect))
            {
                upd.CommandText =
                    $"UPDATE {tbl} SET {Q(dialect, "OwnerNodeId")} = {P("node")}, " +
                    $"{Q(dialect, "AcquiredUtc")} = {P("now")}, {Q(dialect, "ExpiresUtc")} = {P("exp")} " +
                    $"WHERE {Q(dialect, "LeaseKey")} = {P("key")} AND ({Q(dialect, "OwnerNodeId")} = {P("node")} OR {Q(dialect, "ExpiresUtc")} < {P("now")})";
                AddParam(upd, dialect, "node", nodeId);
                AddParam(upd, dialect, "now", dialect == DbDialect.Sqlite ? nowUtc.ToString("O") : nowUtc);
                AddParam(upd, dialect, "exp", dialect == DbDialect.Sqlite ? expiresUtc.ToString("O") : expiresUtc);
                AddParam(upd, dialect, "key", LeaseKey);

                int updated = await upd.ExecuteNonQueryAsync(ct);
                if (updated > 0)
                {
                    _isLeader = true;
                    _currentLeaderNodeId = nodeId;
                    return true;
                }
            }

            // 2. If no row exists yet, try inserting
            using (var sel = CreateCmd(conn, dialect))
            {
                sel.CommandText = dialect switch
                {
                    DbDialect.SqlServer => $"SELECT TOP (1) {Q(dialect, "OwnerNodeId")} FROM {tbl} WHERE {Q(dialect, "LeaseKey")} = {P("key")}",
                    DbDialect.Oracle => $"SELECT {Q(dialect, "OwnerNodeId")} FROM {tbl} WHERE {Q(dialect, "LeaseKey")} = {P("key")} FETCH FIRST 1 ROWS ONLY",
                    _ => $"SELECT {Q(dialect, "OwnerNodeId")} FROM {tbl} WHERE {Q(dialect, "LeaseKey")} = {P("key")} LIMIT 1"
                };
                AddParam(sel, dialect, "key", LeaseKey);
                var owner = await sel.ExecuteScalarAsync(ct) as string;
                if (owner == null)
                {
                    try
                    {
                        using var ins = CreateCmd(conn, dialect);
                        ins.CommandText =
                            $"INSERT INTO {tbl} ({Q(dialect, "LeaseKey")}, {Q(dialect, "OwnerNodeId")}, {Q(dialect, "AcquiredUtc")}, {Q(dialect, "ExpiresUtc")}) " +
                            $"VALUES ({P("key")}, {P("node")}, {P("now")}, {P("exp")})";
                        AddParam(ins, dialect, "key", LeaseKey);
                        AddParam(ins, dialect, "node", nodeId);
                        AddParam(ins, dialect, "now", dialect == DbDialect.Sqlite ? nowUtc.ToString("O") : nowUtc);
                        AddParam(ins, dialect, "exp", dialect == DbDialect.Sqlite ? expiresUtc.ToString("O") : expiresUtc);
                        await ins.ExecuteNonQueryAsync(ct);
                        _isLeader = true;
                        _currentLeaderNodeId = nodeId;
                        return true;
                    }
                    catch
                    {
                        // Concurrent standby node won the insert race — re-read below
                    }
                }
                else
                {
                    _currentLeaderNodeId = owner;
                }
            }

            _isLeader = false;
            return false;
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Leader lease check failed for node '{NodeId}'.", nodeId);
            _isLeader = false;
            return false;
        }
    }

    public async Task ReleaseAsync(CancellationToken ct = default)
    {
        if (!_serviceOptions.EnableLeaderElection)
            return;

        var nodeId = string.IsNullOrWhiteSpace(_serviceOptions.NodeId)
            ? Environment.MachineName
            : _serviceOptions.NodeId.Trim();

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<CcsDbContext>();
            var conn = db.Database.GetDbConnection();
            if (conn.State != ConnectionState.Open)
                await conn.OpenAsync(ct);

            var dialect = DetectDialect(db.Database.ProviderName ?? "");
            var tbl = TableExpr(dialect);
            string P(string n) => dialect == DbDialect.Oracle ? $":{n}" : $"@{n}";
            using var cmd = CreateCmd(conn, dialect);
            cmd.CommandText =
                $"UPDATE {tbl} SET {Q(dialect, "ExpiresUtc")} = {P("past")} " +
                $"WHERE {Q(dialect, "LeaseKey")} = {P("key")} AND {Q(dialect, "OwnerNodeId")} = {P("node")}";
            AddParam(cmd, dialect, "past", dialect == DbDialect.Sqlite ? DateTime.UtcNow.AddMinutes(-1).ToString("O") : DateTime.UtcNow.AddMinutes(-1));
            AddParam(cmd, dialect, "key", LeaseKey);
            AddParam(cmd, dialect, "node", nodeId);
            await cmd.ExecuteNonQueryAsync(ct);
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Failed to release leader lease cleanly.");
        }
        finally
        {
            _isLeader = false;
        }
    }

    private enum DbDialect { SqlServer, Sqlite, Postgres, MySql, Oracle }

    private static DbDialect DetectDialect(string provider)
    {
        if (provider.Contains("Sqlite", StringComparison.OrdinalIgnoreCase)) return DbDialect.Sqlite;
        if (provider.Contains("Npgsql", StringComparison.OrdinalIgnoreCase) || provider.Contains("Postgres", StringComparison.OrdinalIgnoreCase)) return DbDialect.Postgres;
        if (provider.Contains("MySql", StringComparison.OrdinalIgnoreCase)) return DbDialect.MySql;
        if (provider.Contains("Oracle", StringComparison.OrdinalIgnoreCase)) return DbDialect.Oracle;
        return DbDialect.SqlServer;
    }

    private static string TableExpr(DbDialect d) => d switch
    {
        DbDialect.SqlServer => "dbo.WorkerLeaderLease",
        DbDialect.Sqlite => "WorkerLeaderLease",
        DbDialect.MySql => "`WorkerLeaderLease`",
        _ => "\"WorkerLeaderLease\""
    };

    private static string Q(DbDialect d, string ident) => d switch
    {
        DbDialect.SqlServer => $"[{ident}]",
        DbDialect.Sqlite => ident,
        DbDialect.MySql => $"`{ident}`",
        _ => $"\"{ident}\""
    };

    private static async Task EnsureLeaseTableAsync(System.Data.Common.DbConnection conn, DbDialect dialect, CancellationToken ct)
    {
        if (dialect == DbDialect.Oracle)
        {
            using var chk = conn.CreateCommand();
            chk.CommandText = "SELECT COUNT(1) FROM USER_TABLES WHERE UPPER(TABLE_NAME) = 'WORKERLEADERLEASE'";
            if (Convert.ToInt32(await chk.ExecuteScalarAsync(ct)) > 0) return;

            using var ocmd = conn.CreateCommand();
            ocmd.CommandText = @"CREATE TABLE ""WorkerLeaderLease"" (
                    ""LeaseKey"" NVARCHAR2(64) NOT NULL PRIMARY KEY,
                    ""OwnerNodeId"" NVARCHAR2(128) NOT NULL,
                    ""AcquiredUtc"" TIMESTAMP NOT NULL,
                    ""ExpiresUtc"" TIMESTAMP NOT NULL
                )";
            await ocmd.ExecuteNonQueryAsync(ct);
            return;
        }

        using var cmd = conn.CreateCommand();
        cmd.CommandText = dialect switch
        {
            DbDialect.Sqlite => @"CREATE TABLE IF NOT EXISTS WorkerLeaderLease (
                    LeaseKey TEXT PRIMARY KEY,
                    OwnerNodeId TEXT NOT NULL,
                    AcquiredUtc TEXT NOT NULL,
                    ExpiresUtc TEXT NOT NULL
                );",
            DbDialect.Postgres => @"CREATE TABLE IF NOT EXISTS ""WorkerLeaderLease"" (
                    ""LeaseKey"" VARCHAR(64) NOT NULL PRIMARY KEY,
                    ""OwnerNodeId"" VARCHAR(128) NOT NULL,
                    ""AcquiredUtc"" TIMESTAMPTZ NOT NULL,
                    ""ExpiresUtc"" TIMESTAMPTZ NOT NULL
                );",
            DbDialect.MySql => @"CREATE TABLE IF NOT EXISTS `WorkerLeaderLease` (
                    `LeaseKey` VARCHAR(64) NOT NULL PRIMARY KEY,
                    `OwnerNodeId` VARCHAR(128) NOT NULL,
                    `AcquiredUtc` DATETIME(6) NOT NULL,
                    `ExpiresUtc` DATETIME(6) NOT NULL
                );",
            _ => @"IF OBJECT_ID('dbo.WorkerLeaderLease', 'U') IS NULL
                CREATE TABLE dbo.WorkerLeaderLease (
                    LeaseKey NVARCHAR(64) NOT NULL PRIMARY KEY,
                    OwnerNodeId NVARCHAR(128) NOT NULL,
                    AcquiredUtc DATETIME2 NOT NULL,
                    ExpiresUtc DATETIME2 NOT NULL
                );"
        };
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static System.Data.Common.DbCommand CreateCmd(System.Data.Common.DbConnection conn, DbDialect dialect)
    {
        var cmd = conn.CreateCommand();
        if (dialect == DbDialect.Oracle)
            cmd.GetType().GetProperty("BindByName")?.SetValue(cmd, true);
        return cmd;
    }

    private static void AddParam(IDbCommand cmd, DbDialect dialect, string rawName, object value)
    {
        var p = cmd.CreateParameter();
        p.ParameterName = dialect == DbDialect.Oracle ? rawName : $"@{rawName}";
        p.Value = value;
        cmd.Parameters.Add(p);
    }
}
