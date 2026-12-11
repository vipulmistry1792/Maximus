using System;
using System.Collections.Generic;
using System.Data;

namespace Maximus.Reporting.Engine.Dashboards
{
    public enum DashboardWidgetType
    {
        KpiCard,
        LineChart,
        BarChart,
        PieChart,
        Gauge,
        DataGrid,
        AlarmTicker,
        StatusCard
    }

    public sealed class DashboardWidgetDefinition
    {
        public string WidgetKey { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public DashboardWidgetType WidgetType { get; set; } = DashboardWidgetType.KpiCard;
        public string DataSourceKey { get; set; } = "Maximus_Primary";
        public string QuerySql { get; set; } = string.Empty;
        public int Row { get; set; }
        public int Column { get; set; }
        public int ColSpan { get; set; } = 4;
        public int RowSpan { get; set; } = 1;
        public string? ValueField { get; set; }
        public string? LabelField { get; set; }
        public string? SeriesFieldsCsv { get; set; }
        public string? FormatString { get; set; }
        public string? Units { get; set; }
        public string? DrillThroughReportKey { get; set; }
    }

    public sealed class DashboardDefinition
    {
        public string DashboardKey { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Category { get; set; } = "Operations";
        public string? Description { get; set; }
        public int RefreshIntervalSeconds { get; set; } = 30;
        public bool IsDefault { get; set; }
        public bool IsActive { get; set; } = true;
        public List<DashboardWidgetDefinition> Widgets { get; set; } = new();
    }

    public sealed class DashboardWidgetResult
    {
        public string WidgetKey { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public DashboardWidgetType WidgetType { get; set; }
        public DataTable Data { get; set; } = new DataTable();
        public long ElapsedMs { get; set; }
        public bool UsedFailover { get; set; }
        public string? Error { get; set; }
    }

    public sealed class DashboardExecutionResult
    {
        public string DashboardKey { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public DateTimeOffset ExecutedUtc { get; set; } = DateTimeOffset.UtcNow;
        public List<DashboardWidgetResult> Widgets { get; set; } = new();
    }
}
