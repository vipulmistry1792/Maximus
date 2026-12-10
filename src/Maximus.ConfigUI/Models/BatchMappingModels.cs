namespace Maximus.ConfigUI.Models;

/// <summary>
/// Information about a target database table column discovered dynamically from SQL schema.
/// </summary>
public sealed class TableColumnInfo
{
    public string ColumnName { get; set; } = string.Empty;
    public string DataType { get; set; } = string.Empty;
    public bool IsNullable { get; set; }
    public int? MaxLength { get; set; }
}

/// <summary>
/// Source tag candidate for batch mapping, enriched with existing mapping status.
/// </summary>
public sealed class BatchMappingTagItem
{
    public string TagKey { get; set; } = string.Empty;
    public string DataType { get; set; } = string.Empty;
    public string ServerId { get; set; } = string.Empty;
    public string DeviceKey { get; set; } = string.Empty;
    public bool IsMapped { get; set; }
    public int MappedCount { get; set; }
}

public sealed class ExistingRowGroupInfo
{
    public string TargetTable { get; set; } = string.Empty;
    public string RowGroup { get; set; } = string.Empty;
    public int ColumnCount { get; set; }
}

/// <summary>
/// ViewModel for the Batch Tag Mapping page.
/// </summary>
public sealed class BatchMappingViewModel
{
    public List<BatchMappingTagItem> Tags { get; set; } = new();
    public List<string> Tables { get; set; } = new();
    public List<string> Servers { get; set; } = new();
    public List<string> Devices { get; set; } = new();
    public List<ExistingRowGroupInfo> ExistingRowGroups { get; set; } = new();
    public IReadOnlyList<string> Operations { get; set; } = Array.Empty<string>();
    public IReadOnlyList<string> Triggers { get; set; } = Array.Empty<string>();
    public IReadOnlyList<string> Aggregates { get; set; } = Array.Empty<string>();
}

/// <summary>
/// Individual tag mapping definition in the batch matrix grid.
/// </summary>
public sealed class BatchMappingRow
{
    public long Id { get; set; }
    public string SourceType { get; set; } = "Tag";
    public string TagKey { get; set; } = string.Empty;
    public string? ConstantValue { get; set; }
    public string? TimestampFormat { get; set; }
    public string TargetColumn { get; set; } = string.Empty;
    public string Aggregate { get; set; } = "Last";
    public double Scale { get; set; } = 1.0;
    public double Offset { get; set; } = 0.0;
    public string? FormatString { get; set; }
}

/// <summary>
/// Payload posted from the interactive batch matrix to commit multiple mappings.
/// </summary>
public sealed class BatchMappingSaveRequest
{
    public string TargetTable { get; set; } = string.Empty;
    public string Operation { get; set; } = "Insert";
    public string? RowGroup { get; set; }
    public string Trigger { get; set; } = "OnChange";
    public string? TriggerTagKey { get; set; }
    public string TriggerEdgeMode { get; set; } = "Rising";
    public int IntervalMs { get; set; } = 60000;
    public string? IntervalTagKey { get; set; }
    public string IntervalTagUnit { get; set; } = "Seconds";
    public string? EnableTagKey { get; set; }
    public double? EnableTagValue { get; set; }
    public string? ConditionsJson { get; set; }
    public string ConditionLogic { get; set; } = "AND";
    public int DwellMs { get; set; }
    public int CooldownMs { get; set; }
    public int HeartbeatIntervalMs { get; set; }
    public bool SuppressStartupEdge { get; set; }
    public string? IdempotencyColumns { get; set; }
    public string? KeyColumn { get; set; }
    public string? KeyTagKey { get; set; }
    public bool GoodQualityOnly { get; set; } = true;
    public bool Enabled { get; set; } = true;
    public bool ReplaceExistingGroup { get; set; }
    public string? OriginalTargetTable { get; set; }
    public string? OriginalRowGroup { get; set; }

    public List<BatchMappingRow> Mappings { get; set; } = new();
    public List<BatchPostActionRow> PostActions { get; set; } = new();
}

/// <summary>
/// Post-write PLC handshake / reset action configured alongside a Batch Mapping RowGroup.
/// </summary>
public sealed class BatchPostActionRow
{
    public long Id { get; set; }
    public string TagKey { get; set; } = string.Empty;
    public string Value { get; set; } = "0";
    public string ValueType { get; set; } = "Int";
    public int Order { get; set; } = 1;
    public bool Enabled { get; set; } = true;
}

/// <summary>
/// Result returned to the UI after executing atomic batch save.
/// </summary>
public sealed class BatchMappingSaveResponse
{
    public bool Success { get; set; }
    public int SavedCount { get; set; }
    public string Message { get; set; } = string.Empty;
    public List<string> Errors { get; set; } = new();
}
