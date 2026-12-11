using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Maximus.Reporting.Engine.Abstractions;

namespace Maximus.Reporting.Engine.Dashboards
{
    /// <summary>
    /// Executes all widgets in a <see cref="DashboardDefinition"/> against their respective
    /// <see cref="IDataSourceRegistry"/> entries in parallel, isolating per-widget failures.
    /// </summary>
    public sealed class DashboardDataExecutor
    {
        private readonly IDataSourceRegistry _registry;

        public DashboardDataExecutor(IDataSourceRegistry registry)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        }

        public async Task<DashboardExecutionResult> ExecuteAsync(
            DashboardDefinition dashboard,
            IDictionary<string, object?>? parameters = null,
            CancellationToken ct = default)
        {
            if (dashboard == null) throw new ArgumentNullException(nameof(dashboard));

            var sharedParams = parameters != null
                ? new Dictionary<string, object?>(parameters, StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

            var tasks = new List<Task<DashboardWidgetResult>>(dashboard.Widgets.Count);
            foreach (var widget in dashboard.Widgets)
                tasks.Add(ExecuteWidgetAsync(widget, sharedParams, ct));

            var widgetResults = await Task.WhenAll(tasks).ConfigureAwait(false);

            return new DashboardExecutionResult
            {
                DashboardKey = dashboard.DashboardKey,
                Title = dashboard.Title,
                ExecutedUtc = DateTimeOffset.UtcNow,
                Widgets = new List<DashboardWidgetResult>(widgetResults)
            };
        }

        private async Task<DashboardWidgetResult> ExecuteWidgetAsync(
            DashboardWidgetDefinition widget,
            Dictionary<string, object?> parameters,
            CancellationToken ct)
        {
            var sw = Stopwatch.StartNew();
            var result = new DashboardWidgetResult
            {
                WidgetKey = widget.WidgetKey,
                Title = widget.Title,
                WidgetType = widget.WidgetType
            };

            if (string.IsNullOrWhiteSpace(widget.QuerySql))
            {
                result.Error = "Widget has no QuerySql configured.";
                return result;
            }

            try
            {
                var exec = await _registry.ExecuteAsync(new QueryExecutionRequest
                {
                    DataSourceKey = string.IsNullOrWhiteSpace(widget.DataSourceKey) ? "Maximus_Primary" : widget.DataSourceKey,
                    QueryText = widget.QuerySql,
                    Parameters = new Dictionary<string, object?>(parameters, StringComparer.OrdinalIgnoreCase)
                }, ct).ConfigureAwait(false);

                result.Data = exec.Table;
                result.ElapsedMs = exec.ElapsedMs;
                result.UsedFailover = exec.UsedFailover;
            }
            catch (Exception ex)
            {
                result.Error = ex.Message;
                result.ElapsedMs = sw.ElapsedMilliseconds;
            }

            return result;
        }
    }
}
