using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Maximus.Reporting.Engine.Abstractions;
using Maximus.Reporting.Engine.Configuration;

namespace Maximus.Reporting.Engine.Data.Providers
{
    /// <summary>
    /// Thread-safe multi-datasource registry dispatching queries, schema discovery,
    /// and health checks to the matching <see cref="IDataSourceProvider"/>.
    /// </summary>
    public sealed class DataSourceRegistry : IDataSourceRegistry
    {
        private readonly ConcurrentDictionary<string, DataSourceDefinition> _sources =
            new ConcurrentDictionary<string, DataSourceDefinition>(StringComparer.OrdinalIgnoreCase);

        private readonly IReadOnlyList<IDataSourceProvider> _providers;

        public DataSourceRegistry()
            : this(new IDataSourceProvider[]
            {
                new SqlServerDataSourceProvider(),
                new OdbcDataSourceProvider(),
                new WinCcAlarmArchiveProvider(),
                new WinCcTagArchiveProvider(),
                new CsvFolderDataSourceProvider(),
                new RestJsonDataSourceProvider()
            })
        {
        }

        public DataSourceRegistry(IEnumerable<IDataSourceProvider> providers)
        {
            _providers = providers?.ToList() ?? throw new ArgumentNullException(nameof(providers));
        }

        public static DataSourceRegistry FromConfig(UnifiedReportingConfig config)
        {
            var reg = new DataSourceRegistry();
            if (config?.DataSources != null)
            {
                foreach (var ds in config.DataSources)
                    reg.Register(ds);
            }
            return reg;
        }

        public void Register(DataSourceDefinition definition)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            if (string.IsNullOrWhiteSpace(definition.DataSourceKey))
                throw new ArgumentException("DataSourceKey is required.", nameof(definition));

            _sources[definition.DataSourceKey] = definition;
        }

        public bool TryGet(string dataSourceKey, out DataSourceDefinition? definition)
        {
            if (_sources.TryGetValue(dataSourceKey, out var found))
            {
                definition = found;
                return true;
            }
            definition = null;
            return false;
        }

        public IReadOnlyCollection<DataSourceDefinition> GetAll() => _sources.Values.ToList();

        public Task<DataSourceHealthResult> TestAsync(string dataSourceKey, CancellationToken ct = default)
        {
            var def = GetRequired(dataSourceKey);
            var provider = ResolveProvider(def.ProviderType);
            return provider.TestConnectionAsync(def, ct);
        }

        public Task<QueryExecutionResult> ExecuteAsync(QueryExecutionRequest request, CancellationToken ct = default)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            var def = GetRequired(request.DataSourceKey);
            if (!def.IsActive)
                throw new InvalidOperationException($"DataSource '{def.DataSourceKey}' is disabled.");

            var provider = ResolveProvider(def.ProviderType);
            return provider.ExecuteQueryAsync(def, request, ct);
        }

        public Task<IReadOnlyList<SchemaTableInfo>> DiscoverTablesAsync(string dataSourceKey, CancellationToken ct = default)
        {
            var def = GetRequired(dataSourceKey);
            return ResolveProvider(def.ProviderType).DiscoverTablesAsync(def, ct);
        }

        public Task<IReadOnlyList<SchemaColumnInfo>> DiscoverColumnsAsync(string dataSourceKey, string tableName, CancellationToken ct = default)
        {
            var def = GetRequired(dataSourceKey);
            return ResolveProvider(def.ProviderType).DiscoverColumnsAsync(def, tableName, ct);
        }

        private DataSourceDefinition GetRequired(string key)
        {
            if (!_sources.TryGetValue(key, out var def))
                throw new KeyNotFoundException($"DataSource '{key}' is not registered.");
            return def;
        }

        private IDataSourceProvider ResolveProvider(DataSourceProviderType type)
        {
            var provider = _providers.FirstOrDefault(p => p.CanHandle(type));
            if (provider == null)
                throw new NotSupportedException($"No IDataSourceProvider registered for '{type}'.");
            return provider;
        }
    }
}
