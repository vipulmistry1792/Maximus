using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Maximus.Reporting.Engine.Abstractions;

namespace Maximus.Reporting.Engine.Security
{
    /// <summary>
    /// Site- and tenant-enforcing decorator around <see cref="IDataSourceRegistry"/>.
    /// Blocks cross-site DataSource queries and automatically injects @orgId/@siteId/@deptId/@currentUser parameters.
    /// </summary>
    public sealed class TenantAwareDataSourceRegistry : IDataSourceRegistry
    {
        private readonly IDataSourceRegistry _inner;
        private readonly TenantIsolationService _isolation;
        private readonly Func<TenantContext> _contextAccessor;

        public TenantAwareDataSourceRegistry(
            IDataSourceRegistry inner,
            TenantIsolationService isolation,
            Func<TenantContext> contextAccessor)
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
            _isolation = isolation ?? throw new ArgumentNullException(nameof(isolation));
            _contextAccessor = contextAccessor ?? throw new ArgumentNullException(nameof(contextAccessor));
        }

        public void Register(DataSourceDefinition definition) => _inner.Register(definition);

        public bool TryGet(string dataSourceKey, out DataSourceDefinition? definition)
        {
            if (!_inner.TryGet(dataSourceKey, out definition) || definition == null)
            {
                definition = null;
                return false;
            }
            var decision = _isolation.AuthorizeDataSourceAccess(_contextAccessor(), definition);
            if (!decision.Allowed)
            {
                definition = null;
                return false;
            }
            return true;
        }

        public IReadOnlyCollection<DataSourceDefinition> GetAll()
        {
            var ctx = _contextAccessor();
            return _inner.GetAll()
                .Where(d => _isolation.AuthorizeDataSourceAccess(ctx, d).Allowed)
                .ToList();
        }

        public Task<DataSourceHealthResult> TestAsync(string dataSourceKey, CancellationToken ct = default)
        {
            EnsureAuthorized(dataSourceKey);
            return _inner.TestAsync(dataSourceKey, ct);
        }

        public Task<QueryExecutionResult> ExecuteAsync(QueryExecutionRequest request, CancellationToken ct = default)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            EnsureAuthorized(request.DataSourceKey);
            _isolation.BindTenantParameters(_contextAccessor(), request.Parameters);
            return _inner.ExecuteAsync(request, ct);
        }

        public Task<IReadOnlyList<SchemaTableInfo>> DiscoverTablesAsync(string dataSourceKey, CancellationToken ct = default)
        {
            EnsureAuthorized(dataSourceKey);
            return _inner.DiscoverTablesAsync(dataSourceKey, ct);
        }

        public Task<IReadOnlyList<SchemaColumnInfo>> DiscoverColumnsAsync(string dataSourceKey, string tableName, CancellationToken ct = default)
        {
            EnsureAuthorized(dataSourceKey);
            return _inner.DiscoverColumnsAsync(dataSourceKey, tableName, ct);
        }

        private void EnsureAuthorized(string dataSourceKey)
        {
            if (!_inner.TryGet(dataSourceKey, out var def) || def == null)
                throw new KeyNotFoundException($"DataSource '{dataSourceKey}' is not registered.");

            var decision = _isolation.AuthorizeDataSourceAccess(_contextAccessor(), def);
            if (!decision.Allowed)
                throw new UnauthorizedAccessException(decision.Reason);
        }
    }
}
