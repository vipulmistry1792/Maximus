namespace Maximus.Core.Domain.Entities;

/// <summary>
/// Reusable energy meter parameter profile defining which registers/nodes to read,
/// their scaling, SQL column names, and daily summary aggregates.
/// </summary>
public class MeterParameterProfile : EntityBase
{
    public string ProfileName { get; set; } = string.Empty;
    public string Protocol { get; set; } = "ModbusRtu";
    public string WordOrder { get; set; } = "cdab";
    public int DefaultPort { get; set; } = 502;
    /// <summary>JSON array of parameter specifications.</summary>
    public string ParametersJson { get; set; } = "[]";
    public bool IsActive { get; set; } = true;
    public string? ModifiedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
}
