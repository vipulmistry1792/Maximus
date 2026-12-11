using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;

namespace Maximus.Reporting.Engine.Analytics
{
    /// <summary>
    /// Deterministic Shift/Day/Batch Energy and OEE KPI engine shared across WinCC, Desktop, Web, and Worker.
    /// </summary>
    public static class EnergyAndOeeCalculator
    {
        public static (DateTime BusinessDate, ShiftDef? Shift) ResolveShift(DateTime localTs, IReadOnlyList<ShiftDef> shifts)
        {
            var tod = localTs.TimeOfDay;
            foreach (var s in shifts)
            {
                if (!s.CrossesMidnight && s.StartTime <= s.EndTime)
                {
                    if (tod >= s.StartTime && tod <= s.EndTime)
                        return (localTs.Date, s);
                }
                else
                {
                    if (tod >= s.StartTime)
                        return (localTs.Date, s);
                    if (tod <= s.EndTime)
                        return (localTs.Date.AddDays(-1), s);
                }
            }
            return (localTs.Date, null);
        }

        public static IReadOnlyList<ShiftEnergySummaryRow> ComputeShiftEnergy(
            IReadOnlyList<MeterDef> meters,
            IReadOnlyList<ShiftDef> shifts,
            IReadOnlyList<EnergySample> samples,
            DateTime fromDate,
            DateTime toDate)
        {
            if (meters == null || meters.Count == 0 || samples == null || samples.Count == 0)
                return Array.Empty<ShiftEnergySummaryRow>();

            var meterMap = meters.ToDictionary(m => m.MeterCode, StringComparer.OrdinalIgnoreCase);
            var activeShifts = shifts.Count > 0
                ? shifts.ToList()
                : new List<ShiftDef>
                {
                    new() { ShiftCode = "DAY", ShiftName = "Full Day", StartTime = TimeSpan.Zero, EndTime = new TimeSpan(23, 59, 59) }
                };

            var buckets = new Dictionary<(DateTime BizDate, string ShiftCode, string MeterCode), List<EnergySample>>();

            foreach (var sample in samples)
            {
                if (!meterMap.ContainsKey(sample.MeterCode)) continue;
                var (bizDate, shift) = ResolveShift(sample.TimestampLocal, activeShifts);
                if (shift == null) continue;
                if (bizDate < fromDate.Date || bizDate > toDate.Date) continue;

                var key = (bizDate, shift.ShiftCode, sample.MeterCode);
                if (!buckets.TryGetValue(key, out var list))
                {
                    list = new List<EnergySample>();
                    buckets[key] = list;
                }
                list.Add(sample);
            }

            var results = new List<ShiftEnergySummaryRow>();
            foreach (var kv in buckets.OrderBy(b => b.Key.BizDate).ThenBy(b => b.Key.ShiftCode).ThenBy(b => b.Key.MeterCode))
            {
                var meter = meterMap[kv.Key.MeterCode];
                var shift = activeShifts.First(s => s.ShiftCode.Equals(kv.Key.ShiftCode, StringComparison.OrdinalIgnoreCase));
                var pts = kv.Value.OrderBy(p => p.TimestampLocal).ToList();

                var startKwh = pts[0].KwhCumulative;
                var endKwh = pts[pts.Count - 1].KwhCumulative;
                var consumed = Math.Max(0.0, endKwh - startKwh);
                var avgPf = pts.Average(p => p.PowerFactor);
                var avgKw = pts.Average(p => p.Kw);
                var peakKw = pts.Max(p => p.Kw);
                double? loadPct = meter.CapacityKw is > 0
                    ? Math.Round((avgKw / (double)meter.CapacityKw.Value) * 100.0, 2)
                    : null;

                var cost = Math.Round((decimal)consumed * shift.RatePerKwh, 2);
                var co2 = Math.Round(consumed * (double)shift.Co2KgPerKwh, 2);
                bool lowPf = meter.MinPowerFactor.HasValue && avgPf < (double)meter.MinPowerFactor.Value;

                results.Add(new ShiftEnergySummaryRow
                {
                    BusinessDate = kv.Key.BizDate,
                    ShiftCode = shift.ShiftCode,
                    ShiftName = shift.ShiftName,
                    MeterCode = meter.MeterCode,
                    ActualMeterName = meter.ActualMeterName,
                    Department = meter.Department,
                    CapacityKw = meter.CapacityKw,
                    StartKwh = Math.Round(startKwh, 3),
                    EndKwh = Math.Round(endKwh, 3),
                    ConsumptionKwh = Math.Round(consumed, 3),
                    AvgPf = Math.Round(avgPf, 3),
                    AvgKw = Math.Round(avgKw, 3),
                    PeakKw = Math.Round(peakKw, 3),
                    LoadPercent = loadPct,
                    EnergyCost = cost,
                    Co2Kg = co2,
                    CurrencySymbol = shift.CurrencySymbol,
                    LowPowerFactorAlert = lowPf
                });
            }

            return results;
        }

        public static BatchEnergySummary ComputeBatchEnergy(
            string batchId,
            string equipmentCode,
            string meterCode,
            IReadOnlyList<EnergySample> batchWindowSamples,
            double batchWeightKg,
            decimal ratePerKwh,
            decimal co2KgPerKwh = 0.82m)
        {
            var ordered = (batchWindowSamples ?? Array.Empty<EnergySample>())
                .Where(s => s.MeterCode.Equals(meterCode, StringComparison.OrdinalIgnoreCase))
                .OrderBy(s => s.TimestampLocal)
                .ToList();

            double start = ordered.Count > 0 ? ordered[0].KwhCumulative : 0;
            double end = ordered.Count > 0 ? ordered[ordered.Count - 1].KwhCumulative : 0;
            double total = Math.Max(0.0, end - start);

            return new BatchEnergySummary
            {
                BatchId = batchId,
                EquipmentCode = equipmentCode,
                MeterCode = meterCode,
                StartKwh = Math.Round(start, 3),
                EndKwh = Math.Round(end, 3),
                TotalKwh = Math.Round(total, 3),
                BatchWeightKg = batchWeightKg,
                SpecificKwhPerKg = batchWeightKg > 0 ? Math.Round(total / batchWeightKg, 4) : null,
                EnergyCost = Math.Round((decimal)total * ratePerKwh, 2),
                Co2Kg = Math.Round(total * (double)co2KgPerKwh, 2)
            };
        }

        public static OeeCalculationResult ComputeOee(OeeRunInput input)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));

            double planned = Math.Max(0.0, input.PlannedProductionMinutes);
            double down = Clamp(input.DowntimeMinutes, 0.0, planned);
            double operating = Math.Max(0.0, planned - down);

            double availability = planned > 0 ? (operating / planned) * 100.0 : 0.0;
            double operatingSec = operating * 60.0;
            double performance = operatingSec > 0 && input.IdealCycleTimeSeconds > 0
                ? ((input.IdealCycleTimeSeconds * input.TotalCount) / operatingSec) * 100.0
                : 0.0;
            performance = Clamp(performance, 0.0, 100.0);

            long total = Math.Max(0, input.TotalCount);
            long good = ClampLong(input.GoodCount, 0, total);
            double quality = total > 0 ? ((double)good / total) * 100.0 : 0.0;

            double oee = (availability / 100.0) * (performance / 100.0) * (quality / 100.0) * 100.0;

            return new OeeCalculationResult
            {
                EquipmentCode = input.EquipmentCode,
                BatchId = input.BatchId,
                ShiftCode = input.ShiftCode,
                PlannedMinutes = Math.Round(planned, 2),
                OperatingMinutes = Math.Round(operating, 2),
                DowntimeMinutes = Math.Round(down, 2),
                TotalCount = total,
                GoodCount = good,
                RejectCount = total - good,
                AvailabilityPct = Math.Round(availability, 2),
                PerformancePct = Math.Round(performance, 2),
                QualityPct = Math.Round(quality, 2),
                OeePct = Math.Round(oee, 2),
                YieldPct = Math.Round(quality, 2),
                DowntimeReason = input.DowntimeReason,
                KpiRevision = input.KpiRevision
            };
        }

        public static DataTable ToDataTable(IReadOnlyList<ShiftEnergySummaryRow> rows)
        {
            var dt = new DataTable("EnergyShift");
            dt.Columns.Add("BusinessDate", typeof(DateTime));
            dt.Columns.Add("ShiftCode", typeof(string));
            dt.Columns.Add("ShiftName", typeof(string));
            dt.Columns.Add("MeterCode", typeof(string));
            dt.Columns.Add("ActualMeterName", typeof(string));
            dt.Columns.Add("Department", typeof(string));
            dt.Columns.Add("StartKwh", typeof(double));
            dt.Columns.Add("EndKwh", typeof(double));
            dt.Columns.Add("ConsumptionKwh", typeof(double));
            dt.Columns.Add("AvgPf", typeof(double));
            dt.Columns.Add("AvgKw", typeof(double));
            dt.Columns.Add("PeakKw", typeof(double));
            dt.Columns.Add("LoadPercent", typeof(double));
            dt.Columns.Add("EnergyCost", typeof(decimal));
            dt.Columns.Add("Co2Kg", typeof(double));

            foreach (var r in rows)
            {
                dt.Rows.Add(
                    r.BusinessDate, r.ShiftCode, r.ShiftName, r.MeterCode, r.ActualMeterName, r.Department,
                    r.StartKwh, r.EndKwh, r.ConsumptionKwh, r.AvgPf, r.AvgKw, r.PeakKw,
                    r.LoadPercent.HasValue ? (object)r.LoadPercent.Value : DBNull.Value,
                    r.EnergyCost, r.Co2Kg);
            }
            return dt;
        }

        public static DataTable ToDataTable(IReadOnlyList<OeeCalculationResult> rows)
        {
            var dt = new DataTable("OeeSummary");
            dt.Columns.Add("EquipmentCode", typeof(string));
            dt.Columns.Add("BatchId", typeof(string));
            dt.Columns.Add("ShiftCode", typeof(string));
            dt.Columns.Add("PlannedMinutes", typeof(double));
            dt.Columns.Add("OperatingMinutes", typeof(double));
            dt.Columns.Add("DowntimeMinutes", typeof(double));
            dt.Columns.Add("TotalCount", typeof(long));
            dt.Columns.Add("GoodCount", typeof(long));
            dt.Columns.Add("AvailabilityPct", typeof(double));
            dt.Columns.Add("PerformancePct", typeof(double));
            dt.Columns.Add("QualityPct", typeof(double));
            dt.Columns.Add("OeePct", typeof(double));
            dt.Columns.Add("DowntimeReason", typeof(string));

            foreach (var r in rows)
            {
                dt.Rows.Add(
                    r.EquipmentCode, r.BatchId ?? string.Empty, r.ShiftCode ?? string.Empty,
                    r.PlannedMinutes, r.OperatingMinutes, r.DowntimeMinutes,
                    r.TotalCount, r.GoodCount, r.AvailabilityPct, r.PerformancePct,
                    r.QualityPct, r.OeePct, r.DowntimeReason ?? string.Empty);
            }
            return dt;
        }

        private static double Clamp(double val, double min, double max) =>
            val < min ? min : (val > max ? max : val);

        private static long ClampLong(long val, long min, long max) =>
            val < min ? min : (val > max ? max : val);
    }
}
