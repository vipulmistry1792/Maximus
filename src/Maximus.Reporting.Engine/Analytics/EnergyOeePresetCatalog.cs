using System.Collections.Generic;
using Maximus.Reporting.Engine.Configuration;
using Maximus.Reporting.Engine.Models;

namespace Maximus.Reporting.Engine.Analytics
{
    public static class EnergyOeePresetCatalog
    {
        public static IReadOnlyList<ReportCatalogEntry> GetCatalogEntries() => new[]
        {
            new ReportCatalogEntry
            {
                ReportKey = "EMS_SHIFT",
                DisplayName = "Shift & Day Energy Report",
                Category = "Energy",
                ScopeMode = ReportScopeMode.TimeRangeScoped,
                ListDataSourceKey = "Maximus_Primary",
                ListQuerySql = @"
SELECT MeterCode, ActualMeterName, Department, CapacityKw, MinPowerFactor, TargetTable
FROM dbo.MeterMaster
WHERE IsActive = 1
ORDER BY MeterCode",
                DefaultTemplateKey = "TPL-EMS-SHIFT",
                SortOrder = 30
            },
            new ReportCatalogEntry
            {
                ReportKey = "OEE_SHIFT",
                DisplayName = "OEE & Production Yield Report",
                Category = "OEE",
                ScopeMode = ReportScopeMode.TimeRangeScoped,
                ListDataSourceKey = "Maximus_Primary",
                ListQuerySql = @"
SELECT Id, EquipmentCode, BatchId, ShiftCode, RunStartUtc, RunEndUtc, PlannedProductionMinutes, DowntimeMinutes, TotalCount, GoodCount, DowntimeReason
FROM dbo.OeeProductionRun
WHERE (@from IS NULL OR RunStartUtc >= @from)
  AND (@to IS NULL OR RunEndUtc <= @to)
ORDER BY RunStartUtc DESC",
                DefaultTemplateKey = "TPL-OEE-SHIFT",
                SortOrder = 31
            }
        };

        public static ReportTemplateModel CreateEnergyShiftTemplate() => new()
        {
            TemplateKey = "TPL-EMS-SHIFT",
            Name = "SHIFT & DAY ENERGY CONSUMPTION REPORT",
            RecipeType = "Energy",
            PageSize = "A4",
            Orientation = "Landscape",
            RequireSignOff = false,
            Sections = new List<ReportTemplateSectionModel>
            {
                new() { SectionKey = "Cover", Title = "SHIFT & DAY ENERGY MANAGEMENT REPORT", SectionType = "CoverPage", SortOrder = 1 },
                new()
                {
                    SectionKey = "EnergyShift",
                    TableSource = "EnergyShift",
                    Title = "METER-WISE CONSUMPTION & POWER QUALITY",
                    SectionType = "GroupTable",
                    SectionConfigJson = "{\"GroupBy\":\"ShiftCode\"}",
                    SortOrder = 2,
                    Fields = new List<ReportTemplateFieldModel>
                    {
                        new() { SourceField = "MeterCode", Label = "Meter", SortOrder = 1, WidthPercentage = 14 },
                        new() { SourceField = "ActualMeterName", Label = "Feeder / Name", SortOrder = 2, WidthPercentage = 20 },
                        new() { SourceField = "Department", Label = "Dept", SortOrder = 3, WidthPercentage = 14 },
                        new() { SourceField = "ConsumptionKwh", Label = "Consumed", Units = "kWh", SortOrder = 4, WidthPercentage = 14, Alignment = "Right", FormatString = "0.00", AggregationType = "Sum" },
                        new() { SourceField = "AvgPf", Label = "Avg PF", SortOrder = 5, WidthPercentage = 10, Alignment = "Right", FormatString = "0.000", AggregationType = "Average", OutOfSpecRule = "< 0.90" },
                        new() { SourceField = "PeakKw", Label = "Peak", Units = "kW", SortOrder = 6, WidthPercentage = 10, Alignment = "Right", FormatString = "0.00", AggregationType = "Max" },
                        new() { SourceField = "EnergyCost", Label = "Cost", SortOrder = 7, WidthPercentage = 10, Alignment = "Right", FormatString = "0.00", AggregationType = "Sum" },
                        new() { SourceField = "Co2Kg", Label = "CO2", Units = "kg", SortOrder = 8, WidthPercentage = 8, Alignment = "Right", FormatString = "0.0", AggregationType = "Sum" }
                    }
                }
            }
        };
    }
}
