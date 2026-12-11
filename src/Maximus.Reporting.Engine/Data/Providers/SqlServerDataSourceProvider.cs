using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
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
    /// SQL Server & WinCC Audit (cl_traildata) datasource provider with automatic failover.
    /// Uses <c>System.Data.SqlClient</c> on .NET Framework 4.8 (WinCC-safe) and
    /// <c>Microsoft.Data.SqlClient</c> on .NET 8+.
    /// </summary>
    public sealed class SqlServerDataSourceProvider : IDataSourceProvider
    {
        public bool CanHandle(DataSourceProviderType providerType) =>
            providerType == DataSourceProviderType.SqlServer ||
            providerType == DataSourceProviderType.WinCcAudit;

        public async Task<DataSourceHealthResult> TestConnectionAsync(DataSourceDefinition source, CancellationToken ct = default)
        {
            var sw = Stopwatch.StartNew();
            try
            {
                await ExecuteWithFailoverAsync(source, async (conn, usedFailover) =>
                {
                    using var cmd = new SqlCommand("SELECT 1", conn) { CommandTimeout = 10 };
                    await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
                    return usedFailover;
                }).ConfigureAwait(false);

                return new DataSourceHealthResult
                {
                    DataSourceKey = source.DataSourceKey,
                    IsHealthy = true,
                    UsedFailover = false,
                    LatencyMs = sw.ElapsedMilliseconds,
                    Message = "Connected successfully."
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
            var timeout = request.TimeoutSecondsOverride ?? source.CommandTimeoutSeconds;
            if (timeout <= 0) timeout = 60;

            var (table, usedFailover) = await ExecuteWithFailoverAsync(source, async (conn, failover) =>
            {
                using var cmd = new SqlCommand(request.QueryText, conn) { CommandTimeout = timeout };
                BindParameters(cmd, request.Parameters, source.UtcOffsetMinutes);
                using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
                var dt = new DataTable(source.DataSourceKey);
                dt.Load(reader);
                return (dt, failover);
            }).ConfigureAwait(false);

            return new QueryExecutionResult
            {
                DataSourceKey = source.DataSourceKey,
                Table = table,
                UsedFailover = usedFailover,
                ElapsedMs = sw.ElapsedMilliseconds
            };
        }

        public async Task<IReadOnlyList<SchemaTableInfo>> DiscoverTablesAsync(DataSourceDefinition source, CancellationToken ct = default)
        {
            const string sql = @"
SELECT TABLE_SCHEMA, TABLE_NAME
FROM INFORMATION_SCHEMA.TABLES
WHERE TABLE_TYPE IN ('BASE TABLE', 'VIEW')
ORDER BY TABLE_SCHEMA, TABLE_NAME";

            var (list, _) = await ExecuteWithFailoverAsync(source, async (conn, _) =>
            {
                var tables = new List<SchemaTableInfo>();
                using var cmd = new SqlCommand(sql, conn) { CommandTimeout = 15 };
                using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
                while (await reader.ReadAsync(ct).ConfigureAwait(false))
                {
                    tables.Add(new SchemaTableInfo
                    {
                        SchemaName = reader.GetString(0),
                        TableName = reader.GetString(1)
                    });
                }
                return (tables, false);
            }).ConfigureAwait(false);

            return list;
        }

        public async Task<IReadOnlyList<SchemaColumnInfo>> DiscoverColumnsAsync(
            DataSourceDefinition source,
            string tableName,
            CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(tableName))
                return Array.Empty<SchemaColumnInfo>();

            var schema = "dbo";
            var table = tableName.Trim();
            var dot = table.IndexOf('.');
            if (dot > 0)
            {
                schema = table.Substring(0, dot).Trim('[', ']', ' ');
                table = table.Substring(dot + 1).Trim('[', ']', ' ');
            }
            else
            {
                table = table.Trim('[', ']', ' ');
            }

            const string sql = @"
SELECT COLUMN_NAME, DATA_TYPE, IS_NULLABLE, ORDINAL_POSITION
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_SCHEMA = @schema AND TABLE_NAME = @table
ORDER BY ORDINAL_POSITION";

            var (cols, _) = await ExecuteWithFailoverAsync(source, async (conn, _) =>
            {
                var items = new List<SchemaColumnInfo>();
                using var cmd = new SqlCommand(sql, conn) { CommandTimeout = 15 };
                cmd.Parameters.AddWithValue("@schema", schema);
                cmd.Parameters.AddWithValue("@table", table);
                using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
                while (await reader.ReadAsync(ct).ConfigureAwait(false))
                {
                    items.Add(new SchemaColumnInfo
                    {
                        ColumnName = reader.GetString(0),
                        DataType = reader.GetString(1),
                        IsNullable = string.Equals(reader.GetString(2), "YES", StringComparison.OrdinalIgnoreCase),
                        OrdinalPosition = Convert.ToInt32(reader.GetValue(3))
                    });
                }
                return (items, false);
            }).ConfigureAwait(false);

            return cols;
        }

        internal static void BindParameters(
            SqlCommand cmd,
            IReadOnlyDictionary<string, object?> parameters,
            int defaultOffsetMinutes)
        {
            bool hasOffset = false;
            if (parameters != null)
            {
                foreach (var kv in parameters)
                {
                    var name = kv.Key.StartsWith("@") ? kv.Key : "@" + kv.Key;
                    if (string.Equals(name, "@OffsetMinutes", StringComparison.OrdinalIgnoreCase))
                        hasOffset = true;
                    cmd.Parameters.AddWithValue(name, kv.Value ?? DBNull.Value);
                }
            }

            if (!hasOffset && cmd.CommandText.IndexOf("@OffsetMinutes", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                cmd.Parameters.AddWithValue("@OffsetMinutes", defaultOffsetMinutes);
            }
        }

        private static async Task<T> ExecuteWithFailoverAsync<T>(
            DataSourceDefinition source,
            Func<SqlConnection, bool, Task<T>> action)
        {
            if (string.IsNullOrWhiteSpace(source.ConnectionString))
                throw new InvalidOperationException($"DataSource '{source.DataSourceKey}' has an empty ConnectionString.");

            try
            {
                using var primary = new SqlConnection(source.ConnectionString);
                await primary.OpenAsync().ConfigureAwait(false);
                return await action(primary, false).ConfigureAwait(false);
            }
            catch (Exception primaryEx) when (!string.IsNullOrWhiteSpace(source.FailoverConnectionString))
            {
                try
                {
                    using var secondary = new SqlConnection(source.FailoverConnectionString!);
                    await secondary.OpenAsync().ConfigureAwait(false);
                    return await action(secondary, true).ConfigureAwait(false);
                }
                catch (Exception secondaryEx)
                {
                    throw new AggregateException(
                        $"Both primary and failover connections failed for DataSource '{source.DataSourceKey}'.",
                        primaryEx, secondaryEx);
                }
            }
        }
    }
}
