using System;
using System.Collections.Generic;

namespace Maximus.Reporting.Engine.Analytics
{
    public sealed class MeterDef
    {
        public string MeterCode { get; set; } = string.Empty;
        public string ActualMeterName { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public decimal? CapacityKw { get; set; }
        public decimal? MinPowerFactor { get; set; } = 0.90m;
    }

    public sealed class ShiftDef
    {
        public string ShiftCode { get; set; } = string.Empty;
        public string ShiftName { get; set; } = string.Empty;
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public bool CrossesMidnight { get; set; }
        public decimal RatePerKwh { get; set; }
        public decimal Co2KgPerKwh { get; set; } = 0.82m;
        public string CurrencySymbol { get; set; } = "₹";
    }

    public sealed class EnergySample
    {
        public string MeterCode { get; set; } = string.Empty;
        public DateTime TimestampLocal { get; set; }
        public double KwhCumulative { get; set; }
        public double Kw { get; set; }
        public double PowerFactor { get; set; } = 1.0;
    }

    public sealed class ShiftEnergySummaryRow
    {
        public DateTime BusinessDate { get; set; }
        public string ShiftCode { get; set; } = string.Empty;
        public string ShiftName { get; set; } = string.Empty;
        public string MeterCode { get; set; } = string.Empty;
        public string ActualMeterName { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public decimal? CapacityKw { get; set; }
        public double StartKwh { get; set; }
        public double EndKwh { get; set; }
        public double ConsumptionKwh { get; set; }
        public double AvgPf { get; set; }
        public double AvgKw { get; set; }
        public double PeakKw { get; set; }
        public double? LoadPercent { get; set; }
        public decimal EnergyCost { get; set; }
        public double Co2Kg { get; set; }
        public string CurrencySymbol { get; set; } = "₹";
        public bool LowPowerFactorAlert { get; set; }
    }

    public sealed class BatchEnergySummary
    {
        public string BatchId { get; set; } = string.Empty;
        public string EquipmentCode { get; set; } = string.Empty;
        public string MeterCode { get; set; } = string.Empty;
        public double StartKwh { get; set; }
        public double EndKwh { get; set; }
        public double TotalKwh { get; set; }
        public double BatchWeightKg { get; set; }
        public double? SpecificKwhPerKg { get; set; }
        public decimal EnergyCost { get; set; }
        public double Co2Kg { get; set; }
    }

    public sealed class OeeRunInput
    {
        public string EquipmentCode { get; set; } = string.Empty;
        public string? BatchId { get; set; }
        public string? ShiftCode { get; set; }
        public double PlannedProductionMinutes { get; set; }
        public double DowntimeMinutes { get; set; }
        public double IdealCycleTimeSeconds { get; set; }
        public long TotalCount { get; set; }
        public long GoodCount { get; set; }
        public string? DowntimeReason { get; set; }
        public int KpiRevision { get; set; } = 1;
    }

    public sealed class OeeCalculationResult
    {
        public string EquipmentCode { get; set; } = string.Empty;
        public string? BatchId { get; set; }
        public string? ShiftCode { get; set; }
        public double PlannedMinutes { get; set; }
        public double OperatingMinutes { get; set; }
        public double DowntimeMinutes { get; set; }
        public long TotalCount { get; set; }
        public long GoodCount { get; set; }
        public long RejectCount { get; set; }
        public double AvailabilityPct { get; set; }
        public double PerformancePct { get; set; }
        public double QualityPct { get; set; }
        public double OeePct { get; set; }
        public double YieldPct { get; set; }
        public string? DowntimeReason { get; set; }
        public int KpiRevision { get; set; } = 1;
    }
}
