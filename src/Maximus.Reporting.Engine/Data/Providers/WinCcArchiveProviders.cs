using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Maximus.Reporting.Engine.Abstractions;

#if NETFRAMEWORK
using System.Data.SqlClient;
#else
using Microsoft.Data.SqlClient;
#endif

namespace Maximus.Reporting.Engine.Data.Providers
{
    /// <summary>
    /// Queries Siemens WinCC rotating alarm archives (<c>%_ALG_%</c> databases containing <c>MsArcLong</c>).
    /// Connects to <c>master</c> (or configured instance), discovers matching online catalogs, and merges rows chronologically.
    /// </summary>
    public sealed class WinCcAlarmArchiveProvider : IDataSourceProvider
    {
        private static readonly Regex SafeDbName = new(@"^[A-Za-z0-9_#\-\.\$ ]+$", RegexOptions.Compiled);

        public bool CanHandle(DataSourceProviderType providerType) =>
            providerType == DataSourceProviderType.WinCcAlarmArchive;

        public async Task<DataSourceHealthResult> TestConnectionAsync(DataSourceDefinition source, CancellationToken ct = default)
        {
            var sw = Stopwatch.StartNew();
            try
            {
                var pattern = source.Properties.TryGetValue("DatabasePattern", out var p) && !string.IsNullOrWhiteSpace(p) ? p : "%_ALG_%";
                using var conn = new SqlConnection(source.ConnectionString);
                await conn.OpenAsync(ct).ConfigureAwait(false);
                using var cmd = new SqlCommand("SELECT COUNT(1) FROM sys.databases WHERE state = 0 AND name LIKE @pattern", conn) { CommandTimeout = 10 };
                cmd.Parameters.AddWithValue("@pattern", pattern);
                var count = Convert.ToInt32(await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false));

                return new DataSourceHealthResult
                {
                    DataSourceKey = source.DataSourceKey,
                    IsHealthy = true,
                    LatencyMs = sw.ElapsedMilliseconds,
                    Message = $"Connected. Found {count} online alarm archive catalog(s) matching '{pattern}'."
                };
            }
            catch (Exception ex)
            {
                return new DataSourceHealthResult
                {
                    DataSourceKey = source.DataSourceKey,
                    IsHealthy = false,
                    LatencyMs = sw.ElapsedMilliseconds,
                    Message = ex.Message
                };
            }
        }

        public async Task<QueryExecutionResult> ExecuteQueryAsync(
            DataSourceDefinition source,
            QueryExecutionRequest request,
            CancellationToken ct = default)
        {
            if (source.IsReadOnly)
            {
                var check = ReadOnlySqlValidator.Validate(request.QueryText);
                if (!check.IsValid)
                    throw new InvalidOperationException($"DataSource '{source.DataSourceKey}': {check.ErrorMessage}");
            }

            var sw = Stopwatch.StartNew();
            var pattern = source.Properties.TryGetValue("DatabasePattern", out var p) && !string.IsNullOrWhiteSpace(p) ? p : "%_ALG_%";
            var timeout = request.TimeoutSecondsOverride ?? source.CommandTimeoutSeconds;
            if (timeout <= 0) timeout = 60;

            var merged = new DataTable(source.DataSourceKey);
            using var conn = new SqlConnection(source.ConnectionString);
            await conn.OpenAsync(ct).ConfigureAwait(false);

            var dbs = new List<string>();
            using (var listCmd = new SqlCommand("SELECT name FROM sys.databases WHERE state = 0 AND name LIKE @pattern ORDER BY create_date ASC", conn) { CommandTimeout = 15 })
            {
                listCmd.Parameters.AddWithValue("@pattern", pattern);
                using var r = await listCmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
                while (await r.ReadAsync(ct).ConfigureAwait(false))
                    dbs.Add(r.GetString(0));
            }

            foreach (var dbName in dbs)
            {
                if (!SafeDbName.IsMatch(dbName)) continue;
                var escaped = dbName.Replace("]", "]]");
                var sql = $"USE [{escaped}]; {request.QueryText}";
                try
                {
                    using var cmd = new SqlCommand(sql, conn) { CommandTimeout = timeout };
                    SqlServerDataSourceProvider.BindParameters(cmd, request.Parameters, source.UtcOffsetMinutes);
                    using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
                    var chunk = new DataTable();
                    chunk.Load(reader);
                    merged.Merge(chunk, preserveChanges: false, MissingSchemaAction.Add);
                }
                catch
                {
                    // Skip archive catalogs that do not contain the target table (e.g. partial rotation)
                }
            }

            return new QueryExecutionResult
            {
                DataSourceKey = source.DataSourceKey,
                Table = merged,
                ElapsedMs = sw.ElapsedMilliseconds
            };
        }

        public Task<IReadOnlyList<SchemaTableInfo>> DiscoverTablesAsync(DataSourceDefinition source, CancellationToken ct = default)
        {
            IReadOnlyList<SchemaTableInfo> list = new[]
            {
                new SchemaTableInfo { SchemaName = "dbo", TableName = "MsArcLong" },
                new SchemaTableInfo { SchemaName = "dbo", TableName = "AlgRtTextsENU" },
                new SchemaTableInfo { SchemaName = "dbo", TableName = "AlgCSDataENU" }
            };
            return Task.FromResult(list);
        }

        public Task<IReadOnlyList<SchemaColumnInfo>> DiscoverColumnsAsync(DataSourceDefinition source, string tableName, CancellationToken ct = default)
        {
            IReadOnlyList<SchemaColumnInfo> cols = new[]
            {
                new SchemaColumnInfo { ColumnName = "DateTime", DataType = "datetime", OrdinalPosition = 1 },
                new SchemaColumnInfo { ColumnName = "State", DataType = "int", OrdinalPosition = 2 },
                new SchemaColumnInfo { ColumnName = "Priority", DataType = "int", OrdinalPosition = 3 },
                new SchemaColumnInfo { ColumnName = "MsgNr", DataType = "int", OrdinalPosition = 4 },
                new SchemaColumnInfo { ColumnName = "Instance", DataType = "nvarchar", OrdinalPosition = 5 },
                new SchemaColumnInfo { ColumnName = "Username", DataType = "nvarchar", OrdinalPosition = 6 },
                new SchemaColumnInfo { ColumnName = "Comment", DataType = "nvarchar", OrdinalPosition = 7 }
            };
            return Task.FromResult(cols);
        }
    }

    /// <summary>
    /// Queries Siemens WinCC Process Tag Archives (<c>dbo.Archive</c> and <c>dbo.CC_SP_ReadTags</c>).
    /// </summary>
    public sealed class WinCcTagArchiveProvider : IDataSourceProvider
    {
        public bool CanHandle(DataSourceProviderType providerType) =>
            providerType == DataSourceProviderType.WinCcTagArchive;

        public async Task<DataSourceHealthResult> TestConnectionAsync(DataSourceDefinition source, CancellationToken ct = default)
        {
            var sw = Stopwatch.StartNew();
            try
            {
                using var conn = new SqlConnection(source.ConnectionString);
                await conn.OpenAsync(ct).ConfigureAwait(false);
                using var cmd = new SqlCommand(
                    "SELECT CASE WHEN OBJECT_ID('dbo.Archive') IS NOT NULL THEN (SELECT COUNT(1) FROM dbo.Archive) ELSE 0 END",
                    conn) { CommandTimeout = 10 };
                var tagCount = Convert.ToInt32(await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false));
                return new DataSourceHealthResult
                {
                    DataSourceKey = source.DataSourceKey,
                    IsHealthy = true,
                    LatencyMs = sw.ElapsedMilliseconds,
                    Message = $"WinCC Tag Archive connected ({tagCount} archived ValueIDs)."
                };
            }
            catch (Exception ex)
            {
                return new DataSourceHealthResult
                {
                    DataSourceKey = source.DataSourceKey,
                    IsHealthy = false,
                    LatencyMs = sw.ElapsedMilliseconds,
                    Message = ex.Message
                };
            }
        }

        public async Task<QueryExecutionResult> ExecuteQueryAsync(
            DataSourceDefinition source,
            QueryExecutionRequest request,
            CancellationToken ct = default)
        {
            if (source.IsReadOnly)
            {
                var check = ReadOnlySqlValidator.Validate(request.QueryText, allowWinCcReadTagsProc: true);
                if (!check.IsValid)
                    throw new InvalidOperationException($"DataSource '{source.DataSourceKey}': {check.ErrorMessage}");
            }

            var sw = Stopwatch.StartNew();
            var timeout = request.TimeoutSecondsOverride ?? source.CommandTimeoutSeconds;
            if (timeout <= 0) timeout = 60;

            using var conn = new SqlConnection(source.ConnectionString);
            await conn.OpenAsync(ct).ConfigureAwait(false);
            using var cmd = new SqlCommand(request.QueryText, conn) { CommandTimeout = timeout };
            SqlServerDataSourceProvider.BindParameters(cmd, request.Parameters, source.UtcOffsetMinutes);
            using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            var dt = new DataTable(source.DataSourceKey);
            dt.Load(reader);

            return new QueryExecutionResult
            {
                DataSourceKey = source.DataSourceKey,
                Table = dt,
                ElapsedMs = sw.ElapsedMilliseconds
            };
        }

        public async Task<IReadOnlyList<SchemaTableInfo>> DiscoverTablesAsync(DataSourceDefinition source, CancellationToken ct = default)
        {
            using var conn = new SqlConnection(source.ConnectionString);
            await conn.OpenAsync(ct).ConfigureAwait(false);
            var list = new List<SchemaTableInfo>();
            using var cmd = new SqlCommand("SELECT TABLE_SCHEMA, TABLE_NAME FROM INFORMATION_SCHEMA.TABLES ORDER BY TABLE_NAME", conn) { CommandTimeout = 15 };
            using var r = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
            while (await r.ReadAsync(ct).ConfigureAwait(false))
                list.Add(new SchemaTableInfo { SchemaName = r.GetString(0), TableName = r.GetString(1) });
            return list;
        }

        public Task<IReadOnlyList<SchemaColumnInfo>> DiscoverColumnsAsync(DataSourceDefinition source, string tableName, CancellationToken ct = default)
        {
            IReadOnlyList<SchemaColumnInfo> cols = new[]
            {
                new SchemaColumnInfo { ColumnName = "ValueID", DataType = "int", OrdinalPosition = 1 },
                new SchemaColumnInfo { ColumnName = "TagName", DataType = "nvarchar", OrdinalPosition = 2 },
                new SchemaColumnInfo { ColumnName = "TimeStamp", DataType = "datetime", OrdinalPosition = 3 },
                new SchemaColumnInfo { ColumnName = "RealValue", DataType = "float", OrdinalPosition = 4 }
            };
            return Task.FromResult(cols);
        }
    }
}
