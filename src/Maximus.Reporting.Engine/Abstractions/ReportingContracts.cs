using System;
using System.Collections.Generic;
using System.Data;
using System.Threading;
using System.Threading.Tasks;

namespace Maximus.Reporting.Engine.Abstractions
{
    public enum DataSourceProviderType
    {
        SqlServer,
        WinCcAlarmArchive,
        WinCcTagArchive,
        WinCcAudit,
        Odbc,
        PostgreSql,
        MySql,
        Sqlite,
        CsvFolder,
        RestJson
    }

    public sealed class DataSourceDefinition
    {
        public string DataSourceKey { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public DataSourceProviderType ProviderType { get; set; } = DataSourceProviderType.SqlServer;
        public string ConnectionString { get; set; } = string.Empty;
        public string? FailoverConnectionString { get; set; }
        public int UtcOffsetMinutes { get; set; }
        public int CommandTimeoutSeconds { get; set; } = 60;
        public long? OrganizationId { get; set; }
        public long? SiteConfigurationId { get; set; }
        public bool IsReadOnly { get; set; } = true;
        public bool IsActive { get; set; } = true;
        public Dictionary<string, string> Properties { get; set; } =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    public sealed class DataSourceHealthResult
    {
        public string DataSourceKey { get; set; } = string.Empty;
        public bool IsHealthy { get; set; }
        public bool UsedFailover { get; set; }
        public long LatencyMs { get; set; }
        public string Message { get; set; } = string.Empty;
        public DateTimeOffset CheckedUtc { get; set; } = DateTimeOffset.UtcNow;
    }

    public sealed class SchemaTableInfo
    {
        public string SchemaName { get; set; } = "dbo";
        public string TableName { get; set; } = string.Empty;
        public string FullName => string.IsNullOrWhiteSpace(SchemaName) ? TableName : $"{SchemaName}.{TableName}";
    }

    public sealed class SchemaColumnInfo
    {
        public string ColumnName { get; set; } = string.Empty;
        public string DataType { get; set; } = string.Empty;
        public bool IsNullable { get; set; }
        public int OrdinalPosition { get; set; }
    }

    public sealed class QueryExecutionRequest
    {
        public string DataSourceKey { get; set; } = "Maximus_Primary";
        public string QueryText { get; set; } = string.Empty;
        public Dictionary<string, object?> Parameters { get; set; } =
            new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        public int? TimeoutSecondsOverride { get; set; }
    }

    public sealed class QueryExecutionResult
    {
        public string DataSourceKey { get; set; } = string.Empty;
        public DataTable Table { get; set; } = new DataTable();
        public bool UsedFailover { get; set; }
        public long ElapsedMs { get; set; }
        public int RowCount => Table.Rows.Count;
    }

    public interface IDataSourceProvider
    {
        bool CanHandle(DataSourceProviderType providerType);

        Task<DataSourceHealthResult> TestConnectionAsync(
            DataSourceDefinition source,
            CancellationToken ct = default);

        Task<QueryExecutionResult> ExecuteQueryAsync(
            DataSourceDefinition source,
            QueryExecutionRequest request,
            CancellationToken ct = default);

        Task<IReadOnlyList<SchemaTableInfo>> DiscoverTablesAsync(
            DataSourceDefinition source,
            CancellationToken ct = default);

        Task<IReadOnlyList<SchemaColumnInfo>> DiscoverColumnsAsync(
            DataSourceDefinition source,
            string tableName,
            CancellationToken ct = default);
    }

    public interface IDataSourceRegistry
    {
        void Register(DataSourceDefinition definition);
        bool TryGet(string dataSourceKey, out DataSourceDefinition? definition);
        IReadOnlyCollection<DataSourceDefinition> GetAll();
        Task<DataSourceHealthResult> TestAsync(string dataSourceKey, CancellationToken ct = default);
        Task<QueryExecutionResult> ExecuteAsync(QueryExecutionRequest request, CancellationToken ct = default);
        Task<IReadOnlyList<SchemaTableInfo>> DiscoverTablesAsync(string dataSourceKey, CancellationToken ct = default);
        Task<IReadOnlyList<SchemaColumnInfo>> DiscoverColumnsAsync(string dataSourceKey, string tableName, CancellationToken ct = default);
    }
}
