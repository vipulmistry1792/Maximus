using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Maximus.Reporting.Engine.Abstractions;
using Maximus.Reporting.Engine.Configuration;

namespace Maximus.Reporting.Engine.Data.Providers
{
    /// <summary>
    /// Reads CSV files from a configured folder (<c>ConnectionString</c> = folder path).
    /// Supports <c>QueryText</c> as file name or pattern (e.g. <c>lab_qc.csv</c> or <c>{batchId}.csv</c>).
    /// </summary>
    public sealed class CsvFolderDataSourceProvider : IDataSourceProvider
    {
        public bool CanHandle(DataSourceProviderType providerType) =>
            providerType == DataSourceProviderType.CsvFolder;

        public Task<DataSourceHealthResult> TestConnectionAsync(DataSourceDefinition source, CancellationToken ct = default)
        {
            var exists = !string.IsNullOrWhiteSpace(source.ConnectionString) && Directory.Exists(source.ConnectionString);
            return Task.FromResult(new DataSourceHealthResult
            {
                DataSourceKey = source.DataSourceKey,
                IsHealthy = exists,
                Message = exists
                    ? $"Folder accessible ({Directory.GetFiles(source.ConnectionString, "*.csv").Length} CSV file(s))."
                    : $"Folder not found: '{source.ConnectionString}'."
            });
        }

        public Task<QueryExecutionResult> ExecuteQueryAsync(
            DataSourceDefinition source,
            QueryExecutionRequest request,
            CancellationToken ct = default)
        {
            var sw = Stopwatch.StartNew();
            if (!Directory.Exists(source.ConnectionString))
                throw new DirectoryNotFoundException($"CSV folder '{source.ConnectionString}' does not exist.");

            var pattern = ResolveFileToken(request.QueryText, request.Parameters);
            var candidate = Path.IsPathRooted(pattern) ? pattern : Path.Combine(source.ConnectionString, pattern);
            var fullFolder = Path.GetFullPath(source.ConnectionString).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var fullCandidate = Path.GetFullPath(candidate);

            if (!fullCandidate.StartsWith(fullFolder, StringComparison.OrdinalIgnoreCase))
                throw new UnauthorizedAccessException("CSV path escapes the configured datasource folder.");

            var dt = File.Exists(fullCandidate) ? ParseCsv(fullCandidate, source.DataSourceKey) : new DataTable(source.DataSourceKey);
            return Task.FromResult(new QueryExecutionResult
            {
                DataSourceKey = source.DataSourceKey,
                Table = dt,
                ElapsedMs = sw.ElapsedMilliseconds
            });
        }

        public Task<IReadOnlyList<SchemaTableInfo>> DiscoverTablesAsync(DataSourceDefinition source, CancellationToken ct = default)
        {
            if (!Directory.Exists(source.ConnectionString))
                return Task.FromResult<IReadOnlyList<SchemaTableInfo>>(Array.Empty<SchemaTableInfo>());

            var list = new List<SchemaTableInfo>();
            foreach (var file in Directory.GetFiles(source.ConnectionString, "*.csv"))
            {
                list.Add(new SchemaTableInfo { SchemaName = "csv", TableName = Path.GetFileName(file) });
            }
            return Task.FromResult<IReadOnlyList<SchemaTableInfo>>(list);
        }

        public Task<IReadOnlyList<SchemaColumnInfo>> DiscoverColumnsAsync(DataSourceDefinition source, string tableName, CancellationToken ct = default)
        {
            var file = tableName.StartsWith("csv.", StringComparison.OrdinalIgnoreCase) ? tableName.Substring(4) : tableName;
            var path = Path.Combine(source.ConnectionString, file);
            if (!File.Exists(path)) return Task.FromResult<IReadOnlyList<SchemaColumnInfo>>(Array.Empty<SchemaColumnInfo>());

            using var sr = new StreamReader(path);
            var header = sr.ReadLine();
            if (string.IsNullOrWhiteSpace(header)) return Task.FromResult<IReadOnlyList<SchemaColumnInfo>>(Array.Empty<SchemaColumnInfo>());

            var cols = SplitCsvLine(header!);
            var list = new List<SchemaColumnInfo>(cols.Count);
            for (int i = 0; i < cols.Count; i++)
                list.Add(new SchemaColumnInfo { ColumnName = cols[i], DataType = "string", IsNullable = true, OrdinalPosition = i + 1 });
            return Task.FromResult<IReadOnlyList<SchemaColumnInfo>>(list);
        }

        private static string ResolveFileToken(string queryText, IReadOnlyDictionary<string, object?> parameters)
        {
            var result = string.IsNullOrWhiteSpace(queryText) ? "*.csv" : queryText.Trim();
            if (parameters != null)
            {
                foreach (var kv in parameters)
                {
                    result = result.Replace("{" + kv.Key + "}", kv.Value?.ToString() ?? string.Empty);
                }
            }
            return result;
        }

        private static DataTable ParseCsv(string filePath, string tableName)
        {
            var dt = new DataTable(tableName);
            using var sr = new StreamReader(filePath, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            var headerLine = sr.ReadLine();
            if (string.IsNullOrWhiteSpace(headerLine)) return dt;

            var headers = SplitCsvLine(headerLine!);
            foreach (var h in headers)
            {
                var colName = string.IsNullOrWhiteSpace(h) ? $"Col{dt.Columns.Count + 1}" : h.Trim();
                if (dt.Columns.Contains(colName)) colName += "_" + (dt.Columns.Count + 1);
                dt.Columns.Add(colName, typeof(string));
            }

            string? line;
            while ((line = sr.ReadLine()) != null)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                var cells = SplitCsvLine(line);
                var row = dt.NewRow();
                for (int i = 0; i < dt.Columns.Count && i < cells.Count; i++)
                    row[i] = cells[i];
                dt.Rows.Add(row);
            }

            return dt;
        }

        private static List<string> SplitCsvLine(string line)
        {
            var list = new List<string>();
            var sb = new StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (inQuotes)
                {
                    if (c == '"' && i + 1 < line.Length && line[i + 1] == '"')
                    {
                        sb.Append('"');
                        i++;
                    }
                    else if (c == '"')
                    {
                        inQuotes = false;
                    }
                    else
                    {
                        sb.Append(c);
                    }
                }
                else
                {
                    if (c == '"')
                    {
                        inQuotes = true;
                    }
                    else if (c == ',')
                    {
                        list.Add(sb.ToString());
                        sb.Clear();
                    }
                    else
                    {
                        sb.Append(c);
                    }
                }
            }
            list.Add(sb.ToString());
            return list;
        }
    }

    /// <summary>
    /// Connects to external REST/JSON APIs (MES, LIMS, ERP, Cloud Historians) and projects JSON arrays into <see cref="DataTable"/>.
    /// </summary>
    public sealed class RestJsonDataSourceProvider : IDataSourceProvider
    {
        private static readonly HttpClient SharedHttp = new HttpClient();

        public bool CanHandle(DataSourceProviderType providerType) =>
            providerType == DataSourceProviderType.RestJson;

        public async Task<DataSourceHealthResult> TestConnectionAsync(DataSourceDefinition source, CancellationToken ct = default)
        {
            var sw = Stopwatch.StartNew();
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Head, source.ConnectionString);
                ApplyAuth(req, source);
                using var resp = await SharedHttp.SendAsync(req, ct).ConfigureAwait(false);
                return new DataSourceHealthResult
                {
                    DataSourceKey = source.DataSourceKey,
                    IsHealthy = (int)resp.StatusCode < 500,
                    LatencyMs = sw.ElapsedMilliseconds,
                    Message = $"HTTP {(int)resp.StatusCode} ({resp.ReasonPhrase})."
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
            var sw = Stopwatch.StartNew();
            var baseUrl = source.ConnectionString.TrimEnd('/');
            var path = (request.QueryText ?? string.Empty).Trim();
            if (request.Parameters != null)
            {
                foreach (var kv in request.Parameters)
                    path = path.Replace("{" + kv.Key + "}", Uri.EscapeDataString(kv.Value?.ToString() ?? string.Empty));
            }

            var url = path.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                ? path
                : $"{baseUrl}/{path.TrimStart('/')}";

            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            ApplyAuth(req, source);
            using var resp = await SharedHttp.SendAsync(req, ct).ConfigureAwait(false);
            resp.EnsureSuccessStatusCode();
            var json = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);

            var dt = JsonToDataTable(json, source.DataSourceKey);
            return new QueryExecutionResult
            {
                DataSourceKey = source.DataSourceKey,
                Table = dt,
                ElapsedMs = sw.ElapsedMilliseconds
            };
        }

        public Task<IReadOnlyList<SchemaTableInfo>> DiscoverTablesAsync(DataSourceDefinition source, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<SchemaTableInfo>>(Array.Empty<SchemaTableInfo>());

        public Task<IReadOnlyList<SchemaColumnInfo>> DiscoverColumnsAsync(DataSourceDefinition source, string tableName, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<SchemaColumnInfo>>(Array.Empty<SchemaColumnInfo>());

        private static void ApplyAuth(HttpRequestMessage req, DataSourceDefinition source)
        {
            if (source.Properties.TryGetValue("BearerToken", out var token) && !string.IsNullOrWhiteSpace(token))
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            if (source.Properties.TryGetValue("ApiKeyHeader", out var header) &&
                source.Properties.TryGetValue("ApiKeyValue", out var val) &&
                !string.IsNullOrWhiteSpace(header))
            {
                req.Headers.TryAddWithoutValidation(header, val ?? string.Empty);
            }
        }

        private static DataTable JsonToDataTable(string json, string tableName)
        {
            var dt = new DataTable(tableName);
            if (string.IsNullOrWhiteSpace(json)) return dt;

            var trimmed = json.Trim();
            List<object?>? rows = null;

            if (trimmed.StartsWith("["))
            {
                rows = JsonHelper.Deserialize<List<object?>>(trimmed);
            }
            else if (trimmed.StartsWith("{"))
            {
                var root = JsonHelper.DeserializeObject(trimmed);
                if (root != null)
                {
                    if (root.TryGetValue("rows", out var r) && r is List<object?> listRows) rows = listRows;
                    else if (root.TryGetValue("data", out var d) && d is List<object?> listData) rows = listData;
                    else rows = new List<object?> { root };
                }
            }

            if (rows == null || rows.Count == 0) return dt;

            foreach (var item in rows)
            {
                if (item is not IDictionary<string, object?> dict) continue;
                foreach (var key in dict.Keys)
                {
                    if (!dt.Columns.Contains(key))
                        dt.Columns.Add(key, typeof(string));
                }

                var row = dt.NewRow();
                foreach (var kv in dict)
                    row[kv.Key] = kv.Value?.ToString() ?? string.Empty;
                dt.Rows.Add(row);
            }

            return dt;
        }
    }
}
