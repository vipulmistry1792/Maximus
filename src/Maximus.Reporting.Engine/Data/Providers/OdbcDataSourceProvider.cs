using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Odbc;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Maximus.Reporting.Engine.Abstractions;

namespace Maximus.Reporting.Engine.Data.Providers
{
    /// <summary>
    /// Cross-runtime ODBC provider supporting PostgreSQL, MySQL, SQLite, Oracle, and legacy DSNs
    /// across both .NET Framework 4.8 (WinCC) and .NET 8 (Desktop/Web) with no extra native dependencies.
    /// Converts named <c>@param</c> tokens into ODBC positional <c>?</c> parameters safely.
    /// </summary>
    public sealed class OdbcDataSourceProvider : IDataSourceProvider
    {
        private static readonly Regex NamedParamRegex = new(@"@([A-Za-z_][A-Za-z0-9_]*)", RegexOptions.Compiled);

        public bool CanHandle(DataSourceProviderType providerType) =>
            providerType is DataSourceProviderType.Odbc
                or DataSourceProviderType.PostgreSql
                or DataSourceProviderType.MySql
                or DataSourceProviderType.Sqlite;

        public async Task<DataSourceHealthResult> TestConnectionAsync(DataSourceDefinition source, CancellationToken ct = default)
        {
            var sw = Stopwatch.StartNew();
            try
            {
                using var conn = new OdbcConnection(source.ConnectionString);
                await conn.OpenAsync(ct).ConfigureAwait(false);
                using var cmd = new OdbcCommand("SELECT 1", conn) { CommandTimeout = 10 };
                await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false);

                return new DataSourceHealthResult
                {
                    DataSourceKey = source.DataSourceKey,
                    IsHealthy = true,
                    LatencyMs = sw.ElapsedMilliseconds,
                    Message = "ODBC connection succeeded."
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

            using var conn = new OdbcConnection(source.ConnectionString);
            await conn.OpenAsync(ct).ConfigureAwait(false);

            var orderedValues = new List<object?>();
            var positionalSql = NamedParamRegex.Replace(request.QueryText, m =>
            {
                var key = m.Groups[1].Value;
                if (request.Parameters != null && request.Parameters.TryGetValue(key, out var val))
                    orderedValues.Add(val);
                else if (string.Equals(key, "OffsetMinutes", StringComparison.OrdinalIgnoreCase))
                    orderedValues.Add(source.UtcOffsetMinutes);
                else
                    orderedValues.Add(null);
                return "?";
            });

            using var cmd = new OdbcCommand(positionalSql, conn) { CommandTimeout = timeout };
            for (int i = 0; i < orderedValues.Count; i++)
            {
                cmd.Parameters.AddWithValue($"@p{i}", orderedValues[i] ?? DBNull.Value);
            }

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
            using var conn = new OdbcConnection(source.ConnectionString);
            await conn.OpenAsync(ct).ConfigureAwait(false);
            var schema = conn.GetSchema("Tables");
            var list = new List<SchemaTableInfo>();
            foreach (DataRow row in schema.Rows)
            {
                var type = row["TABLE_TYPE"]?.ToString() ?? string.Empty;
                if (type.Equals("SYSTEM TABLE", StringComparison.OrdinalIgnoreCase)) continue;
                list.Add(new SchemaTableInfo
                {
                    SchemaName = row["TABLE_SCHEM"]?.ToString() ?? string.Empty,
                    TableName = row["TABLE_NAME"]?.ToString() ?? string.Empty
                });
            }
            return list;
        }

        public async Task<IReadOnlyList<SchemaColumnInfo>> DiscoverColumnsAsync(
            DataSourceDefinition source,
            string tableName,
            CancellationToken ct = default)
        {
            using var conn = new OdbcConnection(source.ConnectionString);
            await conn.OpenAsync(ct).ConfigureAwait(false);
            var pureTable = tableName.Contains(".") ? tableName.Substring(tableName.IndexOf('.') + 1) : tableName;
            var schema = conn.GetSchema("Columns", new[] { null, null, pureTable, null });
            var list = new List<SchemaColumnInfo>();
            int idx = 1;
            foreach (DataRow row in schema.Rows)
            {
                list.Add(new SchemaColumnInfo
                {
                    ColumnName = row["COLUMN_NAME"]?.ToString() ?? string.Empty,
                    DataType = row["TYPE_NAME"]?.ToString() ?? "varchar",
                    IsNullable = string.Equals(row["IS_NULLABLE"]?.ToString(), "YES", StringComparison.OrdinalIgnoreCase),
                    OrdinalPosition = int.TryParse(row["ORDINAL_POSITION"]?.ToString(), out var pos) ? pos : idx++
                });
            }
            return list;
        }
    }
}
