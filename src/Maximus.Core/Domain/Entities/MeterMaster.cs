namespace Maximus.Core.Domain.Entities;

/// <summary>
/// Energy Management: maps technical meter identifiers (e.g. Meter_001 .. Meter_1000) to
/// customer-facing meter names, rated capacity, panel/department location, and RS-485/Modbus address metadata.
/// </summary>
public class MeterMaster : EntityBase
{
    public string MeterCode { get; set; } = string.Empty;
    public string ActualMeterName { get; set; } = string.Empty;
    public decimal? CapacityKw { get; set; }
    public decimal? CapacityKva { get; set; }
    public string? Department { get; set; }
    public string? PanelLocation { get; set; }
    public string? ConverterIp { get; set; }
    public int? SlaveId { get; set; }
    public string? CtRatio { get; set; }
    public string? TargetTable { get; set; }
    public string? ProfileName { get; set; }
    public decimal? MinPowerFactor { get; set; } = 0.90m;
    public decimal? MaxLoadPercent { get; set; } = 85.0m;
    public bool IsActive { get; set; } = true;
    public string? ModifiedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
}
