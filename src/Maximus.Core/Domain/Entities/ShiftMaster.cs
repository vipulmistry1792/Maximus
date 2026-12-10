namespace Maximus.Core.Domain.Entities;

/// <summary>
/// Energy Management: customer-configurable shift schedule used for shift-wise energy consumption,
/// average power factor, and average/peak kW reporting.
/// </summary>
public class ShiftMaster : EntityBase
{
    public string ShiftCode { get; set; } = string.Empty;
    public string ShiftName { get; set; } = string.Empty;
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public bool CrossesMidnight { get; set; }
    public decimal RatePerKwh { get; set; } = 0m;
    public decimal Co2KgPerKwh { get; set; } = 0.82m;
    public string CurrencySymbol { get; set; } = "₹";
    public bool IsActive { get; set; } = true;
    public string? ModifiedBy { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
}
