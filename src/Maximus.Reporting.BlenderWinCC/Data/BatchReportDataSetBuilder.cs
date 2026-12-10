using System;



using System.Collections.Generic;



using System.Linq;



using System.Threading;



using System.Threading.Tasks;



using System.IO;







using System.Data;



using System.Globalization;



using Maximus.Reporting.BlenderWinCC.Configuration;







namespace Maximus.Reporting.BlenderWinCC.Data



{



    /// <summary>



    /// Projects a loaded <see cref="BatchReportModel"/> into the flat



    /// <see cref="BatchReportDataSet"/> that every renderer binds to.



    ///



    /// <para>All formatting decisions are made here, once: dates, numbers, the units



    /// captions on the trend pages, the "SIP Start User" style caption, the Min/Max/Avg



    /// text columns. A renderer therefore never needs a formula — DevExpress binds the



    /// preformatted <c>*Text</c> column and Crystal binds the same one, which is what keeps



    /// the two outputs identical.</para>



    ///



    /// <para>The last thing the builder does is call



    /// <see cref="BatchReportDataSet.AddPlaceholders"/>, so an empty section still renders



    /// in the same format instead of vanishing.</para>



    /// </summary>



    public static class BatchReportDataSetBuilder



    {



        public static BatchReportDataSet Build(BatchReportModel model, ReportingOptions opts)



        {



            if (model == null) throw new ArgumentNullException(nameof(model));



            if (opts == null) throw new ArgumentNullException(nameof(opts));







            var ds = new BatchReportDataSet();







            //FillProcessData(ds, model, opts);



            //FillSetpoints(ds, model);



            //FillParameters(ds, model);



            //FillPhases(ds, model, opts);



            FillAlarms(ds, model, opts);



            FillAuditLogs(ds, model, opts);



            FillTrends(ds, model, opts);



            FillRecipeParameters(ds, model);

            FillBlenderStages(ds, model, opts);



            FillDataLog(ds, model, opts);



            FillHeader(ds, model, opts);



            FillReasonsForChange(ds, model, opts);



            ds.AddPlaceholders(model.BatchId);



            return ds;



        }







        /// <summary>



        /// Builds a dataset holding only the <c>Alarms</c> table plus a minimal header, for



        /// the standalone alarm report on the Alarms ribbon page. It deliberately reuses



        /// <see cref="BatchReportDataSet"/> rather than a bespoke shape, so the alarm rows a



        /// reviewer sees standalone are identical to the ones printed inside a batch record —



        /// and a Crystal alarm layout can be built against the very same schema.



        /// </summary>



        public static BatchReportDataSet BuildAlarmsOnly(



            AlarmReportModel model, ReportingOptions opts, string? alarmSource = null)



        {



            if (model == null) throw new ArgumentNullException(nameof(model));



            if (opts == null) throw new ArgumentNullException(nameof(opts));







            var ds = new BatchReportDataSet();



            var carrier = new BatchReportModel



            {



                BatchId = model.BatchId ?? string.Empty,



                PrintedBy = model.PrintedBy,



                PrintedOn = model.PrintedOn,



                StartTime = model.FromLocal,



                EndTime = model.ToLocal,



                AlarmSource = alarmSource,



                AlarmWindowText = model.WindowText,



            };



            carrier.Alarms.AddRange(model.Rows);







            FillAlarms(ds, carrier, opts);



            FillHeader(ds, carrier, opts);



            ds.AddPlaceholders(carrier.BatchId);



            return ds;



        }



        private static void FillReasonsForChange(



            BatchReportDataSet ds,



            BatchReportModel model,



            ReportingOptions o)



        {



            foreach (var r in model.ReasonsForChange)



            {



                var row = ds.ReasonsForChange.NewRow();







                var stamp = ParseStamp(r.Date, r.Time, o.DateFormat, o.TimeFormat);



                if (stamp.HasValue)



                {



                    row["Date"] = stamp.Value.ToString(o.DateFormat, CultureInfo.InvariantCulture);



                    row["Time"] = stamp.Value.ToString(o.TimeFormat, CultureInfo.InvariantCulture);



                }



                else



                {



                    row["Date"] = S(r.Date);



                    row["Time"] = S(r.Time);



                }



                row["Parameter"] = S(r.Parameter);



                row["Reason"] = S(r.Reason);



                row["OldValue"] = S(r.OldValue);



                row["NewValue"] = S(r.NewValue);



                row["User"] = S(r.User);







                ds.ReasonsForChange.Rows.Add(row);



            }



        }



        // ------------------------------------------------------------------ header



        private static void FillHeader(BatchReportDataSet ds, BatchReportModel m, ReportingOptions o)



        {



            var r = ds.BatchHeader.NewRow();







            r[BatchReportDataSet.Col.BatchId] = S(m.BatchId);



            r["RecipeType"] = S(m.RecipeType);



            r["ReportType"] = S(m.RecipeType);



            r["RecipeName"] = S(m.RecipeName);



            r["ProductName"] = S(m.ProductName);



            Set(r, "BatchNo", m.BatchNo);



            if (double.TryParse(m.LotNo, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var parsedLot))

                Set(r, "LotNo", parsedLot);

            else

                Set(r, "LotNo", DBNull.Value);

            if (r.Table.Columns.Contains("LotNoText"))
                r["LotNoText"] = S(m.LotNo);



            r["BatchSize"] = S(m.BatchSize);



            //Set(r, "ChargeNo", m.ChargeNo);







            Set(r, "StartTime", m.StartTime);



            Set(r, "EndTime", m.EndTime);



            r["StartTimeText"] = Fmt(m.StartTime, o.DateTimeFormat);



            r["EndTimeText"] = Fmt(m.EndTime, o.DateTimeFormat);



            if (r.Table.Columns.Contains("BatchStart"))



                Set(r, "BatchStart", m.StartTime);



            if (r.Table.Columns.Contains("BatchStartText"))



                r["BatchStartText"] = r["StartTimeText"];



            if (r.Table.Columns.Contains("BatchStop"))



                Set(r, "BatchStop", m.EndTime);



            if (r.Table.Columns.Contains("BatchStopText"))



                r["BatchStopText"] = r["EndTimeText"];







            var duration = !string.IsNullOrWhiteSpace(m.Duration)



                ? m.Duration



                : (!string.IsNullOrWhiteSpace(m.TotalTime) ? m.TotalTime : DeriveDuration(m.StartTime, m.EndTime));



            r["Duration"] = duration;



            if (r.Table.Columns.Contains("TotalTime"))



                r["TotalTime"] = duration;







            //r["ExecStatus"] = S(m.ExecStatus);



            //// If the site data does not carry an alarm status, derive it the way the legacy



            //// report does: "Alarms Present" when at least one alarm fell inside the window.



            //r["AlarmStatus"] = string.IsNullOrWhiteSpace(m.AlarmStatus)



            //    ? (m.Alarms.Count > 0 ? "Alarms Present" : "No Alarms")



            //    : m.AlarmStatus!;



            //r["ReportStatus"] = S(m.ReportStatus);







            //r["StartUser"] = S(m.Operator);



            //r["StartUserCaption"] = string.IsNullOrWhiteSpace(m.RecipeType)V("Start User")



            //    ? "Start User"



            //    : $"{m.RecipeType} Start User";



            r["StartUser"] = S(m.StartUser);



            r["EndUser"] = S(m.EndUser);







            r["StartUserCaption"] = string.IsNullOrWhiteSpace(m.RecipeType)



                ? "Start User"



                : $"{m.RecipeType} Start User";







            var printedBy = !string.IsNullOrWhiteSpace(m.PrintedBy)

                ? m.PrintedBy

                : Environment.UserName;



            r["PrintedBy"] = printedBy;



            r["PrintDate"] = m.PrintedOn;



            r["PrintDateText"] = m.PrintedOn.ToString(o.DateTimeFormat, CultureInfo.InvariantCulture);







            r["CheckedBy"] = string.IsNullOrWhiteSpace(m.CheckedBy) ? "Pending" : m.CheckedBy!;



            Set(r, "CheckedDate", m.CheckedOn);



            r["CheckedDateText"] = Fmt(m.CheckedOn, o.DateTimeFormat);



            r["ApprovedBy"] = string.IsNullOrWhiteSpace(m.ApprovedBy) ? "Pending" : m.ApprovedBy!;



            Set(r, "ApprovedDate", m.ApprovedOn);



            r["ApprovedDateText"] = Fmt(m.ApprovedOn, o.DateTimeFormat);







            r["CompanyName"] = o.CompanyName;



            r["EquipmentName"] = !string.IsNullOrWhiteSpace(o.EquipmentName)
                ? o.EquipmentName
                : (!string.IsNullOrWhiteSpace(m.EquipmentName) ? m.EquipmentName : o.EquipmentNameFor(m.RecipeType));
            r["EquipmentId"] = !string.IsNullOrWhiteSpace(o.EquipmentId)
                ? o.EquipmentId
                : (!string.IsNullOrWhiteSpace(m.EquipmentId) ? m.EquipmentId : string.Empty);
            r["ProductCode"] = !string.IsNullOrWhiteSpace(m.ProductCode)
                ? m.ProductCode
                : (!string.IsNullOrWhiteSpace(o.ProductCode) ? o.ProductCode : string.Empty);
            r["PrintIntervalMin"] = !string.IsNullOrWhiteSpace(m.PrintIntervalMin)
                ? m.PrintIntervalMin
                : (!string.IsNullOrWhiteSpace(o.PrintIntervalMin) ? o.PrintIntervalMin : "1");
            var stageCount = m.NoOfStages ?? (m.BlenderStages.Count > 0 ? m.BlenderStages.Count : m.RecipeParameters.Count);
            r["NoOfStages"] = stageCount > 0 ? stageCount.ToString(CultureInfo.InvariantCulture) : "0";



            r["MachineModel"] = o.MachineModel;



            r["ModelCaption"] = o.PageHeaderModelCaption;



            r["SerialNumber"] = o.SerialNumber;



            r["SystemName"] = o.SystemName;



            r["SiteName"] = o.SiteName;



            r["ReportTitle"] = !string.IsNullOrWhiteSpace(o.ReportTitle)
                ? o.ReportTitle
                : string.Equals(o.BlenderReportFormat, "Aurobindo", StringComparison.OrdinalIgnoreCase)
                    ? "PRODUCTION REPORT"
                    : string.Equals(o.BlenderReportFormat, "IbcBlender", StringComparison.OrdinalIgnoreCase)
                        ? "IBC BLENDER BATCH REPORT"
                        : (string.Equals(o.BlenderReportFormat, "CcsStandard", StringComparison.OrdinalIgnoreCase) ||
                           string.Equals(o.BlenderReportFormat, "CCS", StringComparison.OrdinalIgnoreCase))
                            ? "BATCH REPORT"
                            : "PRODUCTION REPORT";







            r["TemperatureUnits"] = o.TemperatureUnits;



            r["PressureUnits"] = o.PressureUnits;



            r["FlowUnits"] = o.FlowUnits;



            r["DurationUnits"] = o.DurationUnits;



            r["SpeedUnits"] = o.SpeedUnits;



            r["CurrentUnits"] = o.CurrentUnits;



            r["ForceUnits"] = o.ForceUnits;



            r["GapUnits"] = o.GapUnits;







            r["ProcessDataCount"] = ds.ProcessData.Rows.Count;



            r["SetpointCount"] = ds.Setpoints.Rows.Count;



            r["ParameterCount"] = ds.Parameters.Rows.Count;



            r["PhaseCount"] = ds.Phases.Rows.Count;



            r["AlarmCount"] = ds.Alarms.Rows.Count;



            r["AuditCount"] = ds.AuditLogs.Rows.Count;



            r["TrendSeriesCount"] = ds.TrendSeries.Rows.Count;



            r["TrendPointCount"] = ds.TrendPoints.Rows.Count;



            r["RecipeParameterCount"] = ds.RecipeParameters.Rows.Count;



            r["DataLogCount"] = ds.DataLog.Rows.Count;







            r["AlarmSource"] = S(m.AlarmSource);



            r["AlarmWindowText"] = S(m.AlarmWindowText);



            r["AlarmOffsetMinutes"] = m.AlarmOffsetMinutes;



            r["AuditSource"] = S(m.AuditSource);



            r["AuditWindowText"] = S(m.AuditWindowText);



            r["AuditOffsetMinutes"] = m.AuditOffsetMinutes;



            r["HasExternalRow"] = m.HasExternalRow;



            r["GeneratedBy"] = printedBy;



            r["GeneratedOn"] = m.PrintedOn;







            ds.BatchHeader.Rows.Add(r);



        }







        // ------------------------------------------------------------------ process data



        /// <summary>



        /// The "Mode / Device Path / Start Time / Min / Max / Avg / Units" table — the first



        /// data page of every legacy report. Sourced from BatchSummary, one row per



        /// device per running mode, ordered by start time so the sequence reads



        /// chronologically exactly as the WinCC report does.



        /// </summary>



        //private static void FillProcessData(BatchReportDataSet ds, BatchReportModel m, ReportingOptions o)



        //{



        //    var ordered = m.Summaries



        //        .OrderBy(s => s.StartTime ?? DateTime.MaxValue)



        //        .ThenBy(s => s.Mode, StringComparer.OrdinalIgnoreCase)



        //        .ThenBy(s => s.Device, StringComparer.OrdinalIgnoreCase)



        //        .ToList();







        //    var sr = 0;



        //    foreach (var s in ordered)



        //    {



        //        var r = ds.ProcessData.NewRow();



        //        r[BatchReportDataSet.Col.Sr] = ++sr;



        //        r[BatchReportDataSet.Col.BatchId] = S(m.BatchId);



        //        r["Mode"] = S(string.IsNullOrWhiteSpace(s.Mode) ? m.RecipeType : s.Mode);



        //        r["DevicePath"] = S(s.Device);



        //        Set(r, "StartTime", s.StartTime);



        //        r["StartTimeText"] = Fmt(s.StartTime, o.DateTimeFormat);



        //        Set(r, "Minimum", s.Minimum);



        //        Set(r, "Maximum", s.Maximum);



        //        Set(r, "Average", s.Average);



        //        r["MinimumText"] = Num(s.Minimum, o.NumberFormat);



        //        r["MaximumText"] = Num(s.Maximum, o.NumberFormat);



        //        r["AverageText"] = Num(s.Average, o.NumberFormat);



        //        r["Units"] = S(s.Units);



        //        ds.ProcessData.Rows.Add(r);



        //    }



        //}







        //// ------------------------------------------------------------------ setpoints



        //private static void FillSetpoints(BatchReportDataSet ds, BatchReportModel m)



        //{



        //    var sr = 0;



        //    foreach (var sp in m.Setpoints)



        //    {



        //        var r = ds.Setpoints.NewRow();



        //        r[BatchReportDataSet.Col.Sr] = ++sr;



        //        r[BatchReportDataSet.Col.BatchId] = S(m.BatchId);



        //        r["Phase"] = S(sp.Phase);



        //        r["Label"] = S(sp.Label);



        //        r["Value"] = S(sp.Value);



        //        r["Group"] = string.IsNullOrWhiteSpace(sp.Phase) ? "General" : sp.Phase;



        //        ds.Setpoints.Rows.Add(r);



        //    }



        //}







        // ------------------------------------------------------------------ parameters



        //private static void FillParameters(BatchReportDataSet ds, BatchReportModel m)



        //{



        //    var sr = 0;



        //    foreach (var p in m.Parameters)



        //    {



        //        var r = ds.Parameters.NewRow();



        //        r[BatchReportDataSet.Col.Sr] = ++sr;



        //        r[BatchReportDataSet.Col.BatchId] = S(m.BatchId);



        //        r["Phase"] = S(p.Phase);



        //        r["Name"] = S(p.Name);



        //        r["Units"] = S(p.Units);



        //        Set(r, "SetPoint", p.SetPoint);



        //        Set(r, "LowLow", p.LowLow);



        //        Set(r, "Low", p.Low);



        //        Set(r, "High", p.High);



        //        Set(r, "HighHigh", p.HighHigh);



        //        Set(r, "Minimum", p.Minimum);



        //        Set(r, "Maximum", p.Maximum);



        //        Set(r, "Average", p.Average);



        //        r["OutOfLimits"] = p.OutOfLimits;



        //        ds.Parameters.Rows.Add(r);



        //    }



        //}







        // ------------------------------------------------------------------ phases



        //private static void FillPhases(BatchReportDataSet ds, BatchReportModel m, ReportingOptions o)



        //{



        //    var sr = 0;



        //    foreach (var p in m.Phases)



        //    {



        //        var r = ds.Phases.NewRow();



        //        r[BatchReportDataSet.Col.Sr] = ++sr;



        //        r[BatchReportDataSet.Col.BatchId] = S(m.BatchId);



        //        r["Name"] = S(p.Name);



        //        Set(r, "StartTime", p.StartTime);



        //        Set(r, "EndTime", p.EndTime);



        //        r["StartTimeText"] = Fmt(p.StartTime, o.DateTimeFormat);



        //        r["EndTimeText"] = Fmt(p.EndTime, o.DateTimeFormat);



        //        r["ElapsedTime"] = S(p.ElapsedTime);



        //        r["ProcessTime"] = S(p.ProcessTime);



        //        r["Duration"] = S(p.Duration);



        //        ds.Phases.Rows.Add(r);



        //    }



        //}







        // ------------------------------------------------------------------ alarms



        /// <summary>



        /// Batch alarms, sourced from the <b>CCS database</b>. The Date/Time strings are



        /// produced by the SQL projection already on the operator's local clock, so nothing



        /// is re-shifted here; the parsed <c>TimeStamp</c> is only a sort key for Crystal.



        /// </summary>



        private static void FillAlarms(BatchReportDataSet ds, BatchReportModel m, ReportingOptions o)



        {



            var sr = 0;



            foreach (var a in m.Alarms)



            {



                var r = ds.Alarms.NewRow();



                r[BatchReportDataSet.Col.Sr] = ++sr;



                r[BatchReportDataSet.Col.BatchId] = S(m.BatchId);



                var stamp = ParseStamp(a.DateText, a.TimeText, o.DateFormat, o.TimeFormat);



                Set(r, "TimeStamp", stamp);



                if (stamp.HasValue)



                {



                    r["Date"] = stamp.Value.ToString(o.DateFormat, CultureInfo.InvariantCulture);



                    r["Time"] = stamp.Value.ToString(o.TimeFormat, CultureInfo.InvariantCulture);



                }



                else



                {



                    r["Date"] = S(a.DateText);



                    r["Time"] = S(a.TimeText);



                }



                r["Type"] = S(string.IsNullOrWhiteSpace(a.AlarmType) ? "Alarm" : a.AlarmType);



                r["Status"] = S(a.State);



                r["MessageText"] = S(a.Message);



                r["Source"] = S(a.Source);



                r["Priority"] = S(a.Priority);



                r["User"] = S(a.UserName);
                r["ClearedText"] = S(a.ClearedText);
                r["DurationText"] = S(a.DurationText);



                ds.Alarms.Rows.Add(r);



            }







        }







        // ------------------------------------------------------------------ audit



        /// <summary>



        /// Audit trail, sourced from the <b>separate WinCC audit database</b>



        /// (<c>cl_traildata</c>). <c>Legacy_FieldName</c> lands in <c>Event</c> and



        /// <c>Reason</c> lands in <c>Action</c>, which is the mapping the legacy "Audit Logs"



        /// page prints (e.g. Event = "VBScripting Runtime", Action = "Home Button Pressed").



        /// </summary>



        private static void FillAuditLogs(BatchReportDataSet ds, BatchReportModel m, ReportingOptions o)



        {



            var sr = 0;



            foreach (var a in m.AuditTrail)



            {



                var r = ds.AuditLogs.NewRow();



                r[BatchReportDataSet.Col.Sr] = ++sr;



                r[BatchReportDataSet.Col.BatchId] = S(m.BatchId);



                var stamp = ParseStamp(a.DateText, a.TimeText, o.DateFormat, o.TimeFormat);



                Set(r, "TimeStamp", stamp);



                if (stamp.HasValue)



                {



                    r["Date"] = stamp.Value.ToString(o.DateFormat, CultureInfo.InvariantCulture);



                    r["Time"] = stamp.Value.ToString(o.TimeFormat, CultureInfo.InvariantCulture);



                }



                else



                {



                    r["Date"] = S(a.DateText);



                    r["Time"] = S(a.TimeText);



                }



                r["DateText"] = r["Date"];



                r["TimeText"] = r["Time"];



                r["Event"] = S(a.Event);



                r["OldValue"] = S(a.OldValue);



                r["NewValue"] = S(a.NewValue);
                r["Parameter"] = S(!string.IsNullOrWhiteSpace(a.Parameter) ? a.Parameter : (!string.IsNullOrWhiteSpace(a.TargetName) ? a.TargetName : a.Event));
                r["Message"] = S(a.Message);
                r["Tags"] = S(a.Tags);



                r["User"] = S(a.User);



                r["UserName"] = S(a.User);
                // Populate 33 cl_traildata columns
                r["ID"] = S(a.ID);
                r["ProjectID"] = S(a.ProjectID);
                r["ProjectName"] = S(a.ProjectName);
                r["DateTime"] = S(a.DateTime);
                r["TimeZoneOffset"] = S(a.TimeZoneOffset);
                r["WindowsUser"] = S(a.WindowsUser);
                r["ApplicationUser"] = S(a.ApplicationUser);
                r["ComputerName"] = S(a.ComputerName);
                r["CategoryID"] = S(a.CategoryID);
                r["SubCategoryID"] = S(a.SubCategoryID);
                r["TargetID"] = S(a.TargetID);
                r["TargetName"] = S(a.TargetName);
                r["SpecificChangeID"] = S(a.SpecificChangeID);
                r["ModificationID"] = S(a.ModificationID);
                r["OperatorMsgID"] = S(a.OperatorMsgID);
                r["Reason"] = S(a.Reason);
                r["AuditType"] = S(a.AuditType);
                r["Legacy_ProjectGUID"] = S(a.Legacy_ProjectGUID);
                r["Legacy_DatabaseName"] = S(a.Legacy_DatabaseName);
                r["Legacy_ApplicationName"] = S(a.Legacy_ApplicationName);
                r["Legacy_TableName"] = S(a.Legacy_TableName);
                r["Legacy_FieldName"] = S(a.Legacy_FieldName);
                r["Legacy_EventType"] = S(a.Legacy_EventType);
                r["Legacy_EventItem"] = S(a.Legacy_EventItem);
                r["LocalIPAddress"] = S(a.LocalIPAddress);
                r["RemoteIPAddress"] = S(a.RemoteIPAddress);
                r["ProductName"] = S(a.ProductName);
                r["ApplicationName"] = S(a.ApplicationName);
                r["TrackingCheckSum"] = S(a.TrackingCheckSum);
                r["TrailID"] = S(a.TrailID);
                r["Misc"] = S(a.Misc);



                ds.AuditLogs.Rows.Add(r);



            }



        }







        // ------------------------------------------------------------------ recipe parameters



        /// <summary>The Recipe Parameters (Start/End) page — docs/10 §1.</summary>



        private static void FillRecipeParameters(BatchReportDataSet ds, BatchReportModel m)



        {



            var sr = 0;



            foreach (var p in m.RecipeParameters)



            {



                var r = ds.RecipeParameters.NewRow();



                r[BatchReportDataSet.Col.Sr] = ++sr;



                r[BatchReportDataSet.Col.BatchId] = S(m.BatchId);



                r["Name"] = S(p.Name);



                r["Units"] = S(p.Units);



                r["StartValue"] = S(p.StartValue);



                r["EndValue"] = S(p.EndValue);



                ds.RecipeParameters.Rows.Add(r);



            }



        }







        private static void FillBlenderStages(BatchReportDataSet ds, BatchReportModel m, ReportingOptions o)
        {
            var sr = 1;
            foreach (var st in m.BlenderStages)
            {
                var r = ds.BlenderStages.NewRow();
                r[BatchReportDataSet.Col.Sr] = sr++;
                r[BatchReportDataSet.Col.BatchId] = m.BatchId;
                r[BatchReportDataSet.Col.IsPlaceholder] = false;
                r["StageNumber"] = S(!string.IsNullOrWhiteSpace(st.StageNumber) ? st.StageNumber : $"{sr - 1:0.00}");
                r["StageName"] = S(st.StageName);
                r["SetSpeedText"] = st.SetSpeed.HasValue
                    ? st.SetSpeed.Value.ToString("0.00", CultureInfo.InvariantCulture)
                    : string.Empty;
                r["ActualSpeedText"] = st.ActualSpeed.HasValue
                    ? st.ActualSpeed.Value.ToString("0.00", CultureInfo.InvariantCulture)
                    : string.Empty;
                r["SetTimeText"] = S(!string.IsNullOrWhiteSpace(st.SetTime)
                    ? st.SetTime
                    : (st.SetTimeMinutes.HasValue ? st.SetTimeMinutes.Value.ToString("0.##", CultureInfo.InvariantCulture) : string.Empty));
                r["ActualTimeText"] = S(!string.IsNullOrWhiteSpace(st.ActualTime)
                    ? st.ActualTime
                    : (st.ActualTimeMinutes.HasValue ? st.ActualTimeMinutes.Value.ToString("0.##", CultureInfo.InvariantCulture) : string.Empty));
                r["SetTimeMinText"] = st.SetTimeMinutes.HasValue
                    ? st.SetTimeMinutes.Value.ToString("0.##", CultureInfo.InvariantCulture)
                    : S(st.SetTime);
                r["ActualTimeMinText"] = st.ActualTimeMinutes.HasValue
                    ? st.ActualTimeMinutes.Value.ToString("0.##", CultureInfo.InvariantCulture)
                    : S(st.ActualTime);
                ds.BlenderStages.Rows.Add(r);
            }
        }

        // ------------------------------------------------------------------ data log



        /// <summary>



        /// The Batch DataLog table — docs/10 §3. Every drive's columns are always filled (so



        /// the same rows feed the fixed trend chart pages for every machine); which columns a



        /// given machine's report actually prints is decided in <c>BatchReportDocument</c> via



        /// <c>ReportingOptions.DataLogColumnsFor</c>. Currents/speeds print as whole numbers,



        /// force/gap to one decimal, matching the legacy WinCC report.



        ///// </summary>



        //private static void FillDataLog(BatchReportDataSet ds, BatchReportModel m, ReportingOptions o)



        //{



        //    var sr = 0;



        //    foreach (var d in m.DataLogs.OrderBy(x => x.TimeStamp ?? DateTime.MaxValue))



        //    {



        //        var r = ds.DataLog.NewRow();



        //        r[BatchReportDataSet.Col.Sr] = ++sr;



        //        r[BatchReportDataSet.Col.BatchId] = S(m.BatchId);



        //        r["Date"] = S(d.DateText);



        //        r["Time"] = S(d.TimeText);



        //        Set(r, "TimeStamp", d.TimeStamp);







        //        Drive(r, "HFS", d.HfsAmp, d.HfsRpm);



        //        Drive(r, "VFS", d.VfsAmp, d.VfsRpm);



        //        Drive(r, "IFS", d.IfsAmp, d.IfsRpm);



        //        Drive(r, "SB", d.SbAmp, d.SbRpm);



        //        Drive(r, "ROLLS", d.RollsAmp, d.RollsRpm);



        //        Drive(r, "MILL", d.MillAmp, d.MillRpm);







        //        Set(r, "ROLLS_FORCE", d.RollsForce);



        //        r["ROLLS_FORCE_TXT"] = Num(d.RollsForce, "0.0");



        //        Set(r, "ROLLS_GAP", d.RollsGap);



        //        r["ROLLS_GAP_TXT"] = Num(d.RollsGap, "0.0");



        //        Set(r, "ROLL_GAP_CONTROL", d.RollGapControl);







        //        ds.DataLog.Rows.Add(r);



        //    }







        //    void Drive(DataRow r, string drive, double? amp, double? rpm)



        //    {



        //        Set(r, $"{drive}_AMP", amp);



        //        r[$"{drive}_AMP_TXT"] = Num(amp, "0");



        //        Set(r, $"{drive}_RPM", rpm);



        //        r[$"{drive}_RPM_TXT"] = Num(rpm, "0");



        //    }



        //}



        //private static void FillDataLog(BatchReportDataSet ds, BatchReportModel m, ReportingOptions o)



        //{



        //    var sr = 0;



        //    foreach (var d in m.DataLogs.OrderBy(x => x.TimeStamp ?? DateTime.MaxValue))



        //    {



        //        var r = ds.DataLog.NewRow();



        //        r[BatchReportDataSet.Col.Sr] = ++sr;



        //        r[BatchReportDataSet.Col.BatchId] = S(m.BatchId);



        //        r["Date"] = S(d.DateText);



        //        r["Time"] = S(d.TimeText);







        //        // Chart X-axis (RebuildCcsTrendCharts) binds to this TimeStamp column.



        //        // d.TimeStamp comes from SampleTimeUtc (UTC), but DateText/TimeText are already



        //        // local wall-clock — same source the DataLog table itself prints from. Derive



        //        // TimeStamp from the local text instead so the table and the trend charts agree.



        //        var localStamp = ParseStamp(d.DateText, d.TimeText, o.DateFormat, o.TimeFormat);



        //        Set(r, "TimeStamp", localStamp ?? d.TimeStamp);







        //        Drive(r, "HFS", d.HfsAmp, d.HfsRpm);



        //        Drive(r, "VFS", d.VfsAmp, d.VfsRpm);



        //        Drive(r, "IFS", d.IfsAmp, d.IfsRpm);



        //        Drive(r, "SB", d.SbAmp, d.SbRpm);



        //        Drive(r, "ROLLS", d.RollsAmp, d.RollsRpm);



        //        Drive(r, "MILL", d.MillAmp, d.MillRpm);







        //        Set(r, "ROLLS_FORCE", d.RollsForce);



        //        r["ROLLS_FORCE_TXT"] = Num(d.RollsForce, "0.0");



        //        Set(r, "ROLLS_GAP", d.RollsGap);



        //        r["ROLLS_GAP_TXT"] = Num(d.RollsGap, "0.0");



        //        Set(r, "ROLL_GAP_CONTROL", d.RollGapControl);







        //        ds.DataLog.Rows.Add(r);



        //    }







        //    void Drive(DataRow r, string drive, double? amp, double? rpm)



        //    {



        //        Set(r, $"{drive}_AMP", amp);



        //        r[$"{drive}_AMP_TXT"] = Num(amp, "0");



        //        Set(r, $"{drive}_RPM", rpm);



        //        r[$"{drive}_RPM_TXT"] = Num(rpm, "0");



        //    }



        //}



        private static void FillDataLog(BatchReportDataSet ds, BatchReportModel m, ReportingOptions o)



        {



            var sr = 0;



            foreach (var d in m.DataLogs.OrderBy(x => x.TimeStamp ?? DateTime.MaxValue))



            {



                var r = ds.DataLog.NewRow();



                r[BatchReportDataSet.Col.Sr] = ++sr;



                r[BatchReportDataSet.Col.BatchId] = S(m.BatchId);







                var localStamp = ParseStamp(d.DateText, d.TimeText, o.DateFormat, o.TimeFormat) ?? d.TimeStamp;



                Set(r, "TimeStamp", localStamp);



                if (localStamp.HasValue)



                {



                    r["Date"] = localStamp.Value.ToString(o.DateFormat, CultureInfo.InvariantCulture);



                    r["Time"] = localStamp.Value.ToString(o.TimeFormat, CultureInfo.InvariantCulture);



                }



                else



                {



                    r["Date"] = S(d.DateText);



                    r["Time"] = S(d.TimeText);



                }







                Drive(r, "HFS", d.HfsAmp, d.HfsRpm);



                Drive(r, "VFS", d.VfsAmp, d.VfsRpm);



                Drive(r, "IFS", d.IfsAmp, d.IfsRpm);



                Drive(r, "SB", d.SbAmp, d.SbRpm);



                Drive(r, "ROLLS", d.RollsAmp, d.RollsRpm);



                Drive(r, "MILL", d.MillAmp, d.MillRpm);







                Set(r, "ROLLS_FORCE", d.RollsForce);



                r["ROLLS_FORCE_TXT"] = Num(d.RollsForce, o.DataLogNumberFormats.RollForce);



                Set(r, "ROLLS_GAP", d.RollsGap);



                r["ROLLS_GAP_TXT"] = Num(d.RollsGap, o.DataLogNumberFormats.RollGap);



                Set(r, "ROLL_GAP_CONTROL", d.RollGapControl);

                Set(r, "SetBlenderSpeed", d.SetBlenderSpeed);
                r["SetBlenderSpeedText"] = d.SetBlenderSpeed.HasValue
                    ? d.SetBlenderSpeed.Value.ToString("0.00", CultureInfo.InvariantCulture)
                    : string.Empty;
                Set(r, "ActualRpm", d.ActualRpm);
                r["ActualRpmText"] = d.ActualRpm.HasValue
                    ? d.ActualRpm.Value.ToString("0.##", CultureInfo.InvariantCulture)
                    : string.Empty;
                r["BlendingTime"] = S(d.BlendingTime);
                r["ActualTimeMinText"] = d.ActualTimeMin.HasValue
                    ? d.ActualTimeMin.Value.ToString("0.##", CultureInfo.InvariantCulture)
                    : S(d.BlendingTime);
                r["ProcessStatus"] = S(d.ProcessStatus);
                r["StageName"] = S(d.StageName);
                r["EventDescription"] = S(d.EventDescription);







                Set(r, "WATER_INLET", d.WaterInlet);



                r["WATER_INLET_TXT"] = Num(d.WaterInlet, o.DataLogNumberFormats.WaterInlet);



                Set(r, "WATER_OUTLET", d.WaterOutlet);



                r["WATER_OUTLET_TXT"] = Num(d.WaterOutlet, o.DataLogNumberFormats.WaterOutlet);



                Set(r, "VACUUM_DE_AERATION", d.VacuumDeaeration);



                r["VACUUM_DE_AERATION_TXT"] = Num(d.VacuumDeaeration, o.DataLogNumberFormats.VacuumDeaeration);







                if (o.DataLogColumns.CustomColumns != null)



                {



                    foreach (var cc in o.DataLogColumns.CustomColumns)



                    {



                        ds.EnsureDataLogColumn(cc.Name);



                        var rawVal = d.GetValue(cc.Name);



                        double? numVal = rawVal != null ? ExternalBatchProjection.ToDouble(rawVal) : null;



                        Set(r, cc.Name, numVal);



                        r[$"{cc.Name}_TXT"] = Num(numVal, cc.Format);



                    }



                }







                ds.DataLog.Rows.Add(r);



            }







            void Drive(DataRow r, string drive, double? amp, double? rpm)



            {



                Set(r, $"{drive}_AMP", amp);



                r[$"{drive}_AMP_TXT"] = Num(amp, o.DataLogNumberFormats.Amp);



                Set(r, $"{drive}_RPM", rpm);



                r[$"{drive}_RPM_TXT"] = Num(rpm, o.DataLogNumberFormats.Rpm);



            }



        }



        // ------------------------------------------------------------------ trends



        /// <summary>



        /// Groups the sampled trend points per tag into one <c>TrendSeries</c> row (which



        /// drives one chart page) plus the raw <c>TrendPoints</c> behind it. Axis bounds are



        /// computed here so the DevExpress chart and a future Crystal chart scale identically.



        /// </summary>



        private static void FillTrends(BatchReportDataSet ds, BatchReportModel m, ReportingOptions o)



        {



            var byTag = m.Trends



                .Where(t => !string.IsNullOrWhiteSpace(t.Tag))



                .GroupBy(t => t.Tag!, StringComparer.OrdinalIgnoreCase)



                .ToList();







            var sr = 0;



            var pointSr = 0;







            foreach (var grp in byTag)



            {



                var points = grp.ToList();



                var values = points.Where(p => p.Value.HasValue).Select(p => p.Value!.Value).ToList();



                if (values.Count == 0) continue;







                var min = values.Min();



                var max = values.Max();



                var avg = values.Average();



                var units = points.Select(p => p.Units).FirstOrDefault(u => !string.IsNullOrWhiteSpace(u)) ?? string.Empty;



                var desc = points.Select(p => p.Description).FirstOrDefault(d => !string.IsNullOrWhiteSpace(d))



                           ?? o.DescriptionFor(grp.Key);







                var (axisMin, axisMax) = AxisBounds(min, max);







                var s = ds.TrendSeries.NewRow();



                s[BatchReportDataSet.Col.Sr] = ++sr;



                s[BatchReportDataSet.Col.BatchId] = S(m.BatchId);



                s["Tag"] = grp.Key;



                s["Description"] = S(desc);



                s["Title"] = string.IsNullOrWhiteSpace(desc) ? grp.Key : $"{grp.Key} {desc}";



                s["Units"] = units;



                s["UnitsCaption"] = UnitsCaption(units, o);



                s["Minimum"] = min;



                s["Maximum"] = max;



                s["Average"] = avg;



                s["Peak"] = max;



                s["AxisMinimum"] = axisMin;



                s["AxisMaximum"] = axisMax;



                s["PointCount"] = points.Count;



                ds.TrendSeries.Rows.Add(s);







                foreach (var p in points)



                {



                    var r = ds.TrendPoints.NewRow();



                    r[BatchReportDataSet.Col.Sr] = ++pointSr;



                    r[BatchReportDataSet.Col.BatchId] = S(m.BatchId);



                    r["Tag"] = grp.Key;



                    var stamp = ParseStamp(p.TimeText, null, o.DateFormat, o.TimeFormat) ?? ParseIso(p.TimeText);



                    Set(r, "TimeStamp", stamp);



                    r["TimeText"] = stamp.HasValue ? stamp.Value.ToString(o.DateTimeFormat, CultureInfo.InvariantCulture) : S(p.TimeText);



                    Set(r, "Value", p.Value);



                    r["Units"] = units;



                    ds.TrendPoints.Rows.Add(r);



                }



            }



        }







        /// <summary>



        /// Rounds the observed range outward to a readable axis, mirroring the legacy report



        /// where a 0–150 °C temperature chart is drawn on fixed 7-unit gridlines and a



        /// pressure chart is scaled to the peak.



        /// </summary>



        private static (double Min, double Max) AxisBounds(double min, double max)



        {



            if (Math.Abs(max - min) < double.Epsilon)



            {



                var pad = Math.Abs(max) < 1 ? 1 : Math.Abs(max) * 0.1;



                return (min - pad, max + pad);



            }







            var span = max - min;



            var step = Math.Pow(10, Math.Floor(Math.Log10(span))) / 2d;



            if (step <= 0) step = 1;



            var lo = Math.Floor(min / step) * step;



            var hi = Math.Ceiling(max / step) * step;



            return (lo, hi);



        }







        private static string UnitsCaption(string units, ReportingOptions o)



        {



            if (string.IsNullOrWhiteSpace(units)) return string.Empty;



            if (units.Equals(o.TemperatureUnits, StringComparison.OrdinalIgnoreCase) ||



                (units.IndexOf("C", StringComparison.OrdinalIgnoreCase) >= 0 && units.Contains("°")))



                return $"Temperature Units: {units}";



            if (units.Equals(o.PressureUnits, StringComparison.OrdinalIgnoreCase) ||



                units.Equals("PSI", StringComparison.OrdinalIgnoreCase))



                return $"Pressure Units: {units}";



            if (units.Equals(o.FlowUnits, StringComparison.OrdinalIgnoreCase))



                return $"Flow Units: {units}";



            return $"Units: {units}";



        }







        // ------------------------------------------------------------------ helpers



        private static string S(string? v) => v ?? string.Empty;







        private static void Set(DataRow r, string col, object? value)



        {



            r[col] = value ?? (object)DBNull.Value;



        }







        private static string Fmt(DateTime? v, string format) =>



            v is { } d ? d.ToString(format, CultureInfo.InvariantCulture) : string.Empty;







        private static string Num(double? v, string format) =>



            v is { } d ? d.ToString(format, CultureInfo.InvariantCulture) : string.Empty;







        private static string DeriveDuration(DateTime? from, DateTime? to)



        {



            if (from is not { } f || to is not { } t || t < f) return string.Empty;



            var span = t - f;



            return $"{(int)span.TotalHours:00}:{span.Minutes:00}:{span.Seconds:00}";



        }







        /// <summary>Best-effort parse of the SQL-projected Date + Time text back into a



        /// sortable value. Failure is not an error — the printed columns are the text ones.</summary>



        private static DateTime? ParseStamp(string? date, string? time, string dateFormat, string timeFormat)



        {



            if (string.IsNullOrWhiteSpace(date)) return null;



            var combined = $"{date!.Trim()} {(time ?? string.Empty).Trim()}".Trim();



            var formats = new[]



            {



                $"{dateFormat} {timeFormat}", dateFormat,



                "dd.MM.yyyy HH:mm:ss", "dd.MM.yyyy HH:mm", "dd.MM.yyyy",



                "dd/MM/yyyy HH:mm:ss", "dd/MM/yyyy HH:mm", "dd/MM/yyyy",



                "dd-MM-yyyy HH:mm:ss", "dd-MM-yyyy HH:mm", "dd-MM-yyyy",



                "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd HH:mm", "yyyy-MM-dd",



                "yyyy.MM.dd HH:mm:ss", "yyyy.MM.dd",



                "yyyy/MM/dd HH:mm:ss", "yyyy/MM/dd",



                "MM/dd/yyyy HH:mm:ss", "MM/dd/yyyy",



            };



            if (DateTime.TryParseExact(combined, formats, CultureInfo.InvariantCulture,



                    DateTimeStyles.None, out var parsed))



                return parsed;



            return DateTime.TryParse(combined, CultureInfo.InvariantCulture, DateTimeStyles.None, out var loose)



                ? loose



                : (DateTime.TryParse(combined, CultureInfo.CurrentCulture, DateTimeStyles.None, out var loose2) ? loose2 : null);



        }







        private static DateTime? ParseIso(string? text)



        {



            if (string.IsNullOrWhiteSpace(text)) return null;



            return DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var v)



                ? v



                : null;



        }



    }



}



