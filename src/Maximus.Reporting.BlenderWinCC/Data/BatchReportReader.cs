using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Maximus.Reporting.BlenderWinCC.Configuration;

namespace Maximus.Reporting.BlenderWinCC.Data
{
    /// <summary>
    /// Reader that opens fresh <see cref="SqlConnection"/>s on the CCS database per
    /// operation (short-lived, pooled). Uses <see cref="SqlHelper"/> so the DLL has
    /// zero external NuGet dependencies — critical when the assembly is loaded
    /// in-process by WinCC, which doesn't apply the DLL's binding redirects.
    /// </summary>
    public sealed class BatchReportReader : IBatchReportReader
    {
        private readonly BatchDataOptions _db;
        private readonly IAuditTrailReader _auditReader;
        private readonly IAlarmReader _alarmReader;
        private readonly ReportingOptions _reporting;

        public BatchReportReader(
            BatchDataOptions db,
            IAuditTrailReader auditReader,
            IAlarmReader alarmReader,
            ReportingOptions reporting)
        {
            _db = db;
            _auditReader = auditReader;
            _alarmReader = alarmReader;
            _reporting = reporting;
        }

        // -------------------------------------------------------- Sign-off
        //        public async Task<bool> MarkBatchCheckedAsync(
        //            long batchId, string username, DateTime checkedDate, CancellationToken ct)
        //        {
        //            using (var conn = new SqlConnection(_db.ConnectionString))
        //            {
        //                await conn.OpenAsync(ct).ConfigureAwait(false);
        //                const string sql = @"
        //UPDATE dbo.Batch_Summary
        //SET    Checked_By      = @Username,
        //       Checked_By_Date = @CheckedDate
        //WHERE  Id = @BatchId
        //  AND (Checked_By IS NULL
        //       OR LTRIM(RTRIM(Checked_By)) = ''
        //       OR UPPER(LTRIM(RTRIM(Checked_By))) = 'PENDING');";
        //                var n = await SqlHelper.ExecuteAsync(conn, sql,
        //                    new { BatchId = batchId, Username = username, CheckedDate = checkedDate },
        //                    _db.CommandTimeoutSeconds, ct).ConfigureAwait(false);
        //                return n > 0;
        //            }
        //        }
        public async Task<bool> MarkBatchCheckedAsync(
            long batchId, string username, string checkedDate, CancellationToken ct)
        {
            using (var conn = new SqlConnection(_db.ConnectionString))
            {
                await conn.OpenAsync(ct).ConfigureAwait(false);

                const string sql = @"
UPDATE dbo.Batch_Summary
SET    Checked_By      = @Username,
       Checked_By_Date = @CheckedDate
WHERE  Id = @BatchId
  AND (Checked_By IS NULL
       OR LTRIM(RTRIM(Checked_By)) = ''
       OR UPPER(LTRIM(RTRIM(Checked_By))) = 'PENDING');";

                var n = await SqlHelper.ExecuteAsync(
                    conn,
                    sql,
                    new
                    {
                        BatchId = batchId,
                        Username = username,
                        CheckedDate = checkedDate
                    },
                    _db.CommandTimeoutSeconds,
                    ct).ConfigureAwait(false);

                return n > 0;
            }
        }
        //        public async Task<bool> MarkBatchApprovedAsync(
        //            long batchId, string username, DateTime approvedDate, CancellationToken ct)
        //        {
        //            using (var conn = new SqlConnection(_db.ConnectionString))
        //            {
        //                await conn.OpenAsync(ct).ConfigureAwait(false);
        //                const string sql = @"
        //UPDATE dbo.Batch_Summary
        //SET    Approved_By      = @Username,
        //       Approved_By_Date = @ApprovedDate
        //WHERE  Id = @BatchId
        //  AND (Approved_By IS NULL
        //       OR LTRIM(RTRIM(Approved_By)) = ''
        //       OR UPPER(LTRIM(RTRIM(Approved_By))) = 'PENDING');";
        //                var n = await SqlHelper.ExecuteAsync(conn, sql,
        //                    new { BatchId = batchId, Username = username, ApprovedDate = approvedDate },
        //                    _db.CommandTimeoutSeconds, ct).ConfigureAwait(false);
        //                return n > 0;
        //            }
        //        }
        public async Task<bool> MarkBatchApprovedAsync(
            long batchId, string username, string approvedDate, CancellationToken ct)
        {
            using (var conn = new SqlConnection(_db.ConnectionString))
            {
                await conn.OpenAsync(ct).ConfigureAwait(false);

                const string sql = @"
UPDATE dbo.Batch_Summary
SET    Approved_By      = @Username,
       Approved_By_Date = @ApprovedDate
WHERE  Id = @BatchId
  AND (Approved_By IS NULL
       OR LTRIM(RTRIM(Approved_By)) = ''
       OR UPPER(LTRIM(RTRIM(Approved_By))) = 'PENDING');";

                var n = await SqlHelper.ExecuteAsync(
                    conn,
                    sql,
                    new
                    {
                        BatchId = batchId,
                        Username = username,
                        ApprovedDate = approvedDate
                    },
                    _db.CommandTimeoutSeconds,
                    ct).ConfigureAwait(false);

                return n > 0;
            }
        }
        // -------------------------------------------------------- Batch list
        public async Task<IReadOnlyList<BatchListItem>> ListBatchesAsync(
            DateTime? fromLocal, DateTime? toLocal,
            string? search, int take, CancellationToken ct)
        {
            using (var conn = new SqlConnection(_db.ConnectionString))
            {
                await conn.OpenAsync(ct).ConfigureAwait(false);
                var p = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
                {
                    ["search"] = string.IsNullOrWhiteSpace(search) ? null : "%" + search!.Trim() + "%",
                };
                var list = (await SqlHelper.QueryAsync<BatchListItem>(
                    conn, _db.BatchListQuery, p, _db.CommandTimeoutSeconds, ct)
                    .ConfigureAwait(false)).ToList();

                if (fromLocal.HasValue)
                    list = list.Where(b => !b.Batch_Start.HasValue || b.Batch_Start >= fromLocal).ToList();
                if (toLocal.HasValue)
                    list = list.Where(b => !b.Batch_Start.HasValue || b.Batch_Start <= toLocal).ToList();

                if (take > 0) list = list.Take(take).ToList();
                return list;
            }
        }

        // -------------------------------------------------------- Load one batch
        public async Task<BatchReportModel?> LoadAsync(
            string batchId, string? lotNo, CancellationToken ct)
        {
            var model = new BatchReportModel { BatchId = batchId, RecipeType = "Batch" };

            using (var conn = new SqlConnection(_db.ConnectionString))
            {
                await conn.OpenAsync(ct).ConfigureAwait(false);
                await LoadHeaderAsync(conn, model, batchId, lotNo, ct).ConfigureAwait(false);
                await LoadRecipeParametersAsync(conn, model, batchId, lotNo, ct).ConfigureAwait(false);
                await LoadBlenderStagesAsync(conn, model, batchId, lotNo, ct).ConfigureAwait(false);
                await LoadDataLogAsync(conn, model, batchId, lotNo, ct).ConfigureAwait(false);
                await LoadEquipmentAndTemplateAsync(conn, model, ct).ConfigureAwait(false);
            }

            var window = ResolveWindow(model);
            await LoadAlarmsAsync(model, window.From, window.To, lotNo, ct).ConfigureAwait(false);
            await LoadAuditAsync(model, window.From, window.To, ct).ConfigureAwait(false);
            await LoadTrendsAsync(model, window.From, window.To, lotNo, ct).ConfigureAwait(false);

            model.DataSet = BatchReportDataSetBuilder.Build(model, _reporting);
            return model;
        }

        private static (DateTime From, DateTime To) ResolveWindow(BatchReportModel m)
        {
            var from = m.StartTime ?? DateTime.Now.Date;
            var to = m.EndTime ?? DateTime.Now;
            if (to < from) to = from;
            return (from, to);
        }

        // -------------------------------------------------------- Header
        private async Task<bool> LoadHeaderAsync(
            SqlConnection conn, BatchReportModel model,
            string batchId, string? lotNo, CancellationToken ct)
        {
            var row = await SqlHelper.QueryFirstOrDefaultAsync(conn, _db.BatchHeaderQuery,
                new { batchId, lotNo }, _db.CommandTimeoutSeconds, ct).ConfigureAwait(false);
            if (row == null) return false;

            var h = row;
            var idObj = Get(h, "Id");
            if (idObj != null)
            {
                try { model.DbId = Convert.ToInt64(idObj); } catch { /* keep 0 */ }
            }
            model.RecipeName = ExternalBatchProjection.ToStringVal(Get(h, "Recipe_Name"));
            model.ProductName = ExternalBatchProjection.ToStringVal(Get(h, "Product_Name"));
            model.StartTime = ExternalBatchProjection.ToDateTime(Get(h, "Batch_Start", "Batch_StartTime", "StartTime", "BatchStart"));
            model.EndTime = ExternalBatchProjection.ToDateTime(Get(h, "Batch_End", "Batch_Stop", "Batch_StopTime", "EndTime", "BatchEnd", "BatchStop"));
            model.StartUser = ExternalBatchProjection.ToStringVal(Get(h, "B_Start_Sec_Name"));
            model.EndUser = ExternalBatchProjection.ToStringVal(Get(h, "B_End_Sec_Name"));
            model.TotalTime = ExternalBatchProjection.ToStringVal(Get(h, "Batch_Total_Time", "Duration", "Total_Time", "TotalTime"));
            model.CheckedBy = ExternalBatchProjection.ToStringVal(Get(h, "Checked_By"));
            model.CheckedOn = ExternalBatchProjection.ToDateTime(Get(h, "Checked_By_Date", "CheckedDateUtc"));
            model.ApprovedBy = ExternalBatchProjection.ToStringVal(Get(h, "Approved_By"));
            model.ApprovedOn = ExternalBatchProjection.ToDateTime(Get(h, "Approved_By_Date", "ApprovedDateUtc"));
            model.LotNo = ExternalBatchProjection.ToStringVal(Get(h, "LotNo"));
            model.BatchSize = ExternalBatchProjection.ToStringVal(Get(h, "Batch_Size"));
            model.Machine = ExternalBatchProjection.ToStringVal(Get(h, "Machine"));
            model.EquipmentId = ExternalBatchProjection.ToStringVal(Get(h, "EquipmentId", "Equipment_ID", "Equipment_Id"));
            model.EquipmentName = ExternalBatchProjection.ToStringVal(Get(h, "EquipmentName", "Equipment_Name"));
            model.ProductCode = ExternalBatchProjection.ToStringVal(Get(h, "ProductCode", "Product_Code"));
            model.PrintIntervalMin = ExternalBatchProjection.ToStringVal(Get(h, "PrintIntervalMin", "Print_Interval", "PrintInterval"));
            var stagesVal = ExternalBatchProjection.ToDouble(Get(h, "NoOfStages", "No_Of_Stages", "StagesCount"));
            if (stagesVal.HasValue) model.NoOfStages = (int)Math.Round(stagesVal.Value);
            model.Duration = !string.IsNullOrWhiteSpace(model.TotalTime)
                ? model.TotalTime
                : ExternalBatchProjection.ToStringVal(Get(h, "Duration", "Total_Time", "TotalTime"));
            if (string.IsNullOrWhiteSpace(model.Duration) && model.StartTime.HasValue && model.EndTime.HasValue)
            {
                var span = model.EndTime.Value - model.StartTime.Value;
                if (span < TimeSpan.Zero) span = TimeSpan.Zero;
                model.Duration = $"{(int)span.TotalHours:00}:{span.Minutes:00}:{span.Seconds:00}";
                model.TotalTime = model.Duration;
            }
            return true;
        }

        // -------------------------------------------------------- DataLog
        private async Task LoadDataLogAsync(
            SqlConnection conn, BatchReportModel model,
            string batchId, string? lotNo, CancellationToken ct)
        {
            IReadOnlyList<IDictionary<string, object?>> rows;
            try
            {
                rows = await SqlHelper.QueryAsync(conn, _db.DataLogQuery,
                    new { batchId, lotNo }, _db.CommandTimeoutSeconds, ct).ConfigureAwait(false);
            }
            catch
            {
                // Fallback: If custom query fails (e.g. invalid column name on database without optional columns),
                // attempt standard fallback query.
                try
                {
                    const string fallbackQuery = "SELECT Date_DT,Time_TM,SampleTimeUtc,HFS_CURRENT,HFS_SPEED,VFS_CURRENT,VFS_SPEED,IFS_CURRENT,IFS_SPEED,SB_CURRENT,SB_SPEED,ROLLS_CURRENT,ROLLS_SPEED,MILL_CURRENT,MILL_SPEED,ROLLS_FORCE,ROLLS_GAP FROM DataLog WHERE Batch_ID=@batchId AND LotNo=@lotNo ORDER BY SampleTimeUtc";
                    rows = await SqlHelper.QueryAsync(conn, fallbackQuery,
                        new { batchId, lotNo }, _db.CommandTimeoutSeconds, ct).ConfigureAwait(false);
                }
                catch
                {
                    return;
                }
            }

            foreach (var d in rows)
            {
                var dt = ExternalBatchProjection.ToDateTime(Get(d, "SampleTimeUtc"));
                var dateTxt = ExternalBatchProjection.ToStringVal(Get(d, "Date_DT", "Date"));
                var timeTxt = ExternalBatchProjection.ToStringVal(Get(d, "Time_TM", "Time"));

                if (!dt.HasValue && !string.IsNullOrWhiteSpace(dateTxt) && !string.IsNullOrWhiteSpace(timeTxt))
                {
                    var combined = $"{dateTxt.Trim()} {timeTxt.Trim()}";
                    if (DateTime.TryParse(combined, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var parsed) ||
                        DateTime.TryParse(combined, System.Globalization.CultureInfo.CurrentCulture, System.Globalization.DateTimeStyles.None, out parsed))
                    {
                        dt = parsed;
                    }
                }

                var row = new DataLogRow
                {
                    TimeStamp = dt,
                    DateText = dateTxt,
                    TimeText = timeTxt,
                    HfsAmp = ExternalBatchProjection.ToDouble(Get(d, "HFS_CURRENT")),
                    VfsAmp = ExternalBatchProjection.ToDouble(Get(d, "VFS_CURRENT")),
                    IfsAmp = ExternalBatchProjection.ToDouble(Get(d, "IFS_CURRENT")),
                    SbAmp = ExternalBatchProjection.ToDouble(Get(d, "SB_CURRENT")),
                    RollsAmp = ExternalBatchProjection.ToDouble(Get(d, "ROLLS_CURRENT")),
                    MillAmp = ExternalBatchProjection.ToDouble(Get(d, "MILL_CURRENT")),
                    HfsRpm = ExternalBatchProjection.ToDouble(Get(d, "HFS_SPEED")),
                    VfsRpm = ExternalBatchProjection.ToDouble(Get(d, "VFS_SPEED")),
                    IfsRpm = ExternalBatchProjection.ToDouble(Get(d, "IFS_SPEED")),
                    SbRpm = ExternalBatchProjection.ToDouble(Get(d, "SB_SPEED")),
                    RollsRpm = ExternalBatchProjection.ToDouble(Get(d, "ROLLS_SPEED")),
                    MillRpm = ExternalBatchProjection.ToDouble(Get(d, "MILL_SPEED")),
                    RollsPressure = ExternalBatchProjection.ToDouble(Get(d, "ROLLS_PRESSURE")),
                    RollsForce = ExternalBatchProjection.ToDouble(Get(d, "ROLLS_FORCE")),
                    RollsGap = ExternalBatchProjection.ToDouble(Get(d, "ROLLS_GAP")),
                    WaterInlet = ExternalBatchProjection.ToDouble(Get(d, "WATER_INLET", "WATER_INLET_TEMP", "Water_Inlet_Temp", "AI_WATER_INLET_TEMPERATURE", "WaterInlet")),
                    WaterOutlet = ExternalBatchProjection.ToDouble(Get(d, "WATER_OUTLET", "WATER_OUTLET_TEMP", "Water_Outlet_Temp", "AI_WATER_OUTLET_TEMPERATURE", "WaterOutlet")),
                    VacuumDeaeration = ExternalBatchProjection.ToDouble(Get(d, "VACUUM_DE_AERATION", "VACUUM_DEAERATION", "VACUUM_DE_AERATION_FLOW", "AI_VACUUM_DE_AERATION_FLOW", "VACUUM", "VacuumDeaeration")),
                    LotNo = ExternalBatchProjection.ToStringVal(Get(d, "LotNo")),
                    BatchName = ExternalBatchProjection.ToStringVal(Get(d, "BatchName")),
                    Machine = ExternalBatchProjection.ToStringVal(Get(d, "Machine")),
                    BatchId = ExternalBatchProjection.ToStringVal(Get(d, "Batch_ID")),
                    SetBlenderSpeed = ExternalBatchProjection.ToDouble(Get(d, "SetBlenderSpeed", "Set_Blender_Speed", "SetSpeed", "SetRPM", "Set_RPM")),
                    ActualRpm = ExternalBatchProjection.ToDouble(Get(d, "ActualRpm", "Actual_RPM", "ActualRPM", "ActualSpeed", "BlenderSpeed", "RPM")),
                    BlendingTime = ExternalBatchProjection.ToStringVal(Get(d, "BlendingTime", "Blending_Time", "ElapsedTime")),
                    ActualTimeMin = ExternalBatchProjection.ToDouble(Get(d, "ActualTimeMin", "Actual_Time_Min", "ActualTime")),
                    ProcessStatus = ExternalBatchProjection.ToStringVal(Get(d, "ProcessStatus", "Process_Status", "Status")),
                    StageName = ExternalBatchProjection.ToStringVal(Get(d, "StageName", "Stage_Name", "Stages", "Stage")),
                    EventDescription = ExternalBatchProjection.ToStringVal(Get(d, "EventDescription", "Event_Description", "Description")),
                };

                foreach (var kvp in d)
                {
                    row.Values[kvp.Key] = kvp.Value;
                }

                model.DataLogs.Add(row);
            }
        }

        // -------------------------------------------------------- Recipe params
        private async Task LoadRecipeParametersAsync(
            SqlConnection conn, BatchReportModel model,
            string batchId, string? lotNo, CancellationToken ct)
        {
            var rows = await SqlHelper.QueryAsync(conn, _db.RecipeParametersQuery,
                new
                {
                    batchId,
                    lotNo,
                    machine = !string.IsNullOrWhiteSpace(model.Machine) ? model.Machine : (_db.Machine ?? "CCS720"),
                    MaxRecipeParameterId = _db.MaxRecipeParameterId
                },
                _db.CommandTimeoutSeconds, ct).ConfigureAwait(false);

            foreach (var d in rows)
            {
                model.RecipeParameters.Add(new RecipeParameterRow
                {
                    Name = ExternalBatchProjection.ToStringVal(Get(d, "Name")) ?? string.Empty,
                    Units = ExternalBatchProjection.ToStringVal(Get(d, "Units")),
                    StartValue = ExternalBatchProjection.ToStringVal(Get(d, "StartValue")),
                    EndValue = ExternalBatchProjection.ToStringVal(Get(d, "EndValue")),
                });
            }
        }

        private async Task LoadBlenderStagesAsync(
            SqlConnection conn, BatchReportModel model,
            string batchId, string? lotNo, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(_db.BlenderStagesQuery)) return;
            try
            {
                var rows = await SqlHelper.QueryAsync(conn, _db.BlenderStagesQuery,
                    new
                    {
                        batchId,
                        lotNo,
                        machine = !string.IsNullOrWhiteSpace(model.Machine) ? model.Machine : (_db.Machine ?? "BLENDER")
                    },
                    _db.CommandTimeoutSeconds, ct).ConfigureAwait(false);

                int idx = 1;
                foreach (var d in rows)
                {
                    model.BlenderStages.Add(new BlenderStageRow
                    {
                        StageNumber = ExternalBatchProjection.ToStringVal(Get(d, "StageNumber", "Stage_No", "StageNo", "Sr")) ?? $"{idx:0.00}",
                        StageName = ExternalBatchProjection.ToStringVal(Get(d, "StageName", "Stage_Name", "Parameter", "SetParameter", "Name")) ?? $"Stage {idx}",
                        SetSpeed = ExternalBatchProjection.ToDouble(Get(d, "SetSpeed", "Set_Speed", "SetRPM", "Set_RPM", "BlenderSpeedSet")),
                        ActualSpeed = ExternalBatchProjection.ToDouble(Get(d, "ActualSpeed", "Actual_Speed", "ActualRPM", "Actual_RPM", "BlenderSpeedActual")),
                        SetTime = ExternalBatchProjection.ToStringVal(Get(d, "SetTime", "Set_Time", "BlenderTimeSet")),
                        ActualTime = ExternalBatchProjection.ToStringVal(Get(d, "ActualTime", "Actual_Time", "BlenderTimeActual")),
                        SetTimeMinutes = ExternalBatchProjection.ToDouble(Get(d, "SetTimeMin", "Set_Time_Min", "SetTimeMinutes")),
                        ActualTimeMinutes = ExternalBatchProjection.ToDouble(Get(d, "ActualTimeMin", "Actual_Time_Min", "ActualTimeMinutes")),
                    });
                    idx++;
                }
            }
            catch
            {
                // Optional table/query — never block batch load if not configured in site DB.
            }
        }

        // -------------------------------------------------------- Delegated sub-loads
        private async Task LoadAlarmsAsync(
            BatchReportModel model, DateTime from, DateTime to,
            string? lotNo, CancellationToken ct)
        {
            model.AlarmOffsetMinutes = _alarmReader.AlarmOffsetMinutes;
            model.AlarmWindowText = WindowText(from, to);

            if (!_alarmReader.HasAlarmQuery)
            {
                model.AlarmSource = "No alarm query configured";
                return;
            }
            try
            {
                model.Alarms.AddRange(
                    await _alarmReader.QueryAlarmsAsync(from, to, model.BatchId, lotNo, ct).ConfigureAwait(false));
                model.AlarmSource = _alarmReader.AlarmSourceDescription;

                if (model.StartTime.HasValue && model.EndTime.HasValue)
                    model.ReasonsForChange.AddRange(
                        await _alarmReader.QueryReasonsAsync(model.StartTime.Value, model.EndTime.Value, ct)
                                          .ConfigureAwait(false));
            }
            catch (Exception ex) { model.AlarmSource = "Alarm query failed: " + Short(ex); }
        }

        private async Task LoadAuditAsync(
            BatchReportModel model, DateTime from, DateTime to, CancellationToken ct)
        {
            model.AuditOffsetMinutes = _auditReader.UtcOffsetMinutes;
            model.AuditWindowText = WindowText(from, to);

            if (!_auditReader.IsConfigured)
            {
                model.AuditSource = "Audit database not configured";
                return;
            }
            try
            {
                model.AuditTrail.AddRange(
                    await _auditReader.QueryAuditAsync(from, to, ct).ConfigureAwait(false));
                model.AuditSource = _auditReader.SourceDescription;
            }
            catch (Exception ex) { model.AuditSource = "Audit query failed: " + Short(ex); }
        }

        private async Task LoadTrendsAsync(
            BatchReportModel model, DateTime from, DateTime to,
            string? lotNo, CancellationToken ct)
        {
            if (!_alarmReader.HasTrendQuery) return;
            try
            {
                model.Trends.AddRange(
                    await _alarmReader.QueryTrendsAsync(from, to, model.BatchId, lotNo, model.RecipeType, ct)
                                      .ConfigureAwait(false));
            }
            catch { /* trend pages simply don't print */ }
        }

        // -------------------------------------------------------- helpers
        private string WindowText(DateTime f, DateTime t)
        {
            var fmt = !string.IsNullOrWhiteSpace(_reporting?.DateTimeFormat) ? _reporting.DateTimeFormat : "dd.MM.yyyy HH:mm:ss";
            return $"{f.ToString(fmt, System.Globalization.CultureInfo.InvariantCulture)} \u2013 {t.ToString(fmt, System.Globalization.CultureInfo.InvariantCulture)}";
        }

        private static string Short(Exception ex) =>
            ex.Message.Length <= 160 ? ex.Message : ex.Message.Substring(0, 160) + "\u2026";

        private static object? Get(IDictionary<string, object?> row, params string[] keys)
        {
            foreach (var key in keys)
                if (row.TryGetValue(key, out var v)) return v;
            return null;
        }

        private async Task LoadEquipmentAndTemplateAsync(
            SqlConnection conn, BatchReportModel model, CancellationToken ct)
        {
            try
            {
                var machine = model.Machine;
                // 1. Try to load EquipmentProfile
                var epRow = await SqlHelper.QueryFirstOrDefaultAsync(
                    conn,
                    "SELECT TOP 1 * FROM dbo.EquipmentProfile WHERE EquipmentCode = @machine OR Name LIKE @search",
                    new { machine = machine ?? "", search = $"%{machine}%" },
                    _db.CommandTimeoutSeconds, ct).ConfigureAwait(false);

                if (epRow != null)
                {
                    model.EquipmentProfile = new EquipmentProfileModel
                    {
                        Id = Convert.ToInt64(epRow["Id"]),
                        EquipmentCode = epRow.TryGetValue("EquipmentCode", out var ec) ? ec?.ToString() ?? "" : "",
                        Name = epRow.TryGetValue("Name", out var nm) ? nm?.ToString() ?? "" : "",
                        Category = epRow.TryGetValue("Category", out var cat) ? cat?.ToString() ?? "RollerCompactor" : "RollerCompactor",
                        Model = epRow.TryGetValue("Model", out var m) ? m?.ToString() : null,
                        SerialNumber = epRow.TryGetValue("SerialNumber", out var sn) ? sn?.ToString() : null,
                        AssetId = epRow.TryGetValue("AssetId", out var a) ? a?.ToString() : null,
                        DefaultTemplateKey = epRow.TryGetValue("DefaultTemplateKey", out var tk) ? tk?.ToString() : null,
                        ProcessLogTableName = epRow.TryGetValue("ProcessLogTableName", out var pt) && pt != null ? pt.ToString()! : "DataLog",
                        BatchSummaryTableName = epRow.TryGetValue("BatchSummaryTableName", out var bt) && bt != null ? bt.ToString()! : "Batch_Summary",
                        SiteConfigurationId = epRow.TryGetValue("SiteConfigurationId", out var sid) && sid != null && !(sid is DBNull) ? Convert.ToInt64(sid) : (long?)null
                    };

                    if (model.EquipmentProfile.SiteConfigurationId.HasValue)
                    {
                        var siteRow = await SqlHelper.QueryFirstOrDefaultAsync(
                            conn,
                            "SELECT TOP 1 * FROM dbo.SiteConfiguration WHERE Id = @id",
                            new { id = model.EquipmentProfile.SiteConfigurationId.Value },
                            _db.CommandTimeoutSeconds, ct).ConfigureAwait(false);

                        if (siteRow != null)
                        {
                            model.SiteConfiguration = new SiteConfigurationModel
                            {
                                Id = Convert.ToInt64(siteRow["Id"]),
                                SiteCode = siteRow.TryGetValue("SiteCode", out var sc) ? sc?.ToString() ?? "" : "",
                                CompanyName = siteRow.TryGetValue("CompanyName", out var cn) ? cn?.ToString() ?? "" : "",
                                SiteName = siteRow.TryGetValue("SiteName", out var snm) ? snm?.ToString() ?? "" : "",
                                FacilityCode = siteRow.TryGetValue("FacilityCode", out var fc) ? fc?.ToString() : null,
                                TimeZoneId = siteRow.TryGetValue("TimeZoneId", out var tz) && tz != null ? tz.ToString()! : "Asia/Kolkata",
                                DateFormat = siteRow.TryGetValue("DateFormat", out var df) && df != null ? df.ToString()! : "dd-MMM-yyyy",
                                TimeFormat = siteRow.TryGetValue("TimeFormat", out var tf) && tf != null ? tf.ToString()! : "HH:mm:ss",
                                FooterText = siteRow.TryGetValue("FooterText", out var ft) ? ft?.ToString() : null
                            };
                        }
                    }
                }

                // Fallback Site if none found
                if (model.SiteConfiguration == null)
                {
                    var siteRow = await SqlHelper.QueryFirstOrDefaultAsync(
                        conn,
                        "SELECT TOP 1 * FROM dbo.SiteConfiguration WHERE IsActive = 1",
                        null, _db.CommandTimeoutSeconds, ct).ConfigureAwait(false);

                    if (siteRow != null)
                    {
                        model.SiteConfiguration = new SiteConfigurationModel
                        {
                            Id = Convert.ToInt64(siteRow["Id"]),
                            SiteCode = siteRow.TryGetValue("SiteCode", out var sc) ? sc?.ToString() ?? "" : "",
                            CompanyName = siteRow.TryGetValue("CompanyName", out var cn) ? cn?.ToString() ?? "" : "",
                            SiteName = siteRow.TryGetValue("SiteName", out var snm) ? snm?.ToString() ?? "" : "",
                            FacilityCode = siteRow.TryGetValue("FacilityCode", out var fc) ? fc?.ToString() : null,
                            TimeZoneId = siteRow.TryGetValue("TimeZoneId", out var tz) && tz != null ? tz.ToString()! : "Asia/Kolkata",
                            DateFormat = siteRow.TryGetValue("DateFormat", out var df) && df != null ? df.ToString()! : "dd-MMM-yyyy",
                            TimeFormat = siteRow.TryGetValue("TimeFormat", out var tf) && tf != null ? tf.ToString()! : "HH:mm:ss",
                            FooterText = siteRow.TryGetValue("FooterText", out var ft) ? ft?.ToString() : null
                        };
                    }
                }

                // 2. Load ReportTemplate (by DefaultTemplateKey, or matching recipeType, or CCS-STANDARD)
                var templateKey = model.EquipmentProfile?.DefaultTemplateKey ?? "CCS-STANDARD";
                var tplRow = await SqlHelper.QueryFirstOrDefaultAsync(
                    conn,
                    "SELECT TOP 1 * FROM dbo.ReportTemplate WHERE (TemplateKey = @key OR RecipeType = @recipe) AND IsActive = 1 ORDER BY Revision DESC",
                    new { key = templateKey, recipe = model.RecipeType },
                    _db.CommandTimeoutSeconds, ct).ConfigureAwait(false);

                if (tplRow != null)
                {
                    var tplId = Convert.ToInt64(tplRow["Id"]);
                    model.Template = new ReportTemplateModel
                    {
                        Id = tplId,
                        TemplateKey = tplRow.TryGetValue("TemplateKey", out var tk) ? tk?.ToString() ?? "" : "",
                        Name = tplRow.TryGetValue("Name", out var nm) ? nm?.ToString() ?? "" : "",
                        Description = tplRow.TryGetValue("Description", out var desc) ? desc?.ToString() : null,
                        RecipeType = tplRow.TryGetValue("RecipeType", out var rt) ? rt?.ToString() ?? "" : "",
                        Status = tplRow.TryGetValue("Status", out var st) && st != null ? st.ToString()! : "Approved",
                        Revision = tplRow.TryGetValue("Revision", out var rev) && rev != null && !(rev is DBNull) ? Convert.ToInt32(rev) : 1,
                        PageSize = tplRow.TryGetValue("PageSize", out var ps) && ps != null ? ps.ToString()! : "A4",
                        Orientation = tplRow.TryGetValue("Orientation", out var ornt) && ornt != null ? ornt.ToString()! : "Portrait",
                        RequireSignOff = !tplRow.TryGetValue("RequireSignOff", out var rso) || rso == null || (rso is DBNull) || Convert.ToBoolean(rso),
                        ShowEmptySections = !tplRow.TryGetValue("ShowEmptySections", out var ses) || ses == null || (ses is DBNull) || Convert.ToBoolean(ses)
                    };

                    // Load sections
                    var secRows = await SqlHelper.QueryAsync(
                        conn,
                        "SELECT * FROM dbo.ReportTemplateSection WHERE ReportTemplateId = @tplId ORDER BY SortOrder",
                        new { tplId }, _db.CommandTimeoutSeconds, ct).ConfigureAwait(false);

                    foreach (var sd in secRows)
                    {
                        var sec = new ReportTemplateSectionModel
                        {
                            Id = Convert.ToInt64(sd["Id"]),
                            ReportTemplateId = tplId,
                            SectionKey = sd.TryGetValue("SectionKey", out var sk) ? sk?.ToString() ?? "" : "",
                            Title = sd.TryGetValue("Title", out var stitle) ? stitle?.ToString() ?? "" : "",
                            SectionType = sd.TryGetValue("SectionType", out var stype) && stype != null ? stype.ToString()! : "ProcessDataLog",
                            SortOrder = sd.TryGetValue("SortOrder", out var so) && so != null && !(so is DBNull) ? Convert.ToInt32(so) : 0,
                            PageBreakBefore = sd.TryGetValue("PageBreakBefore", out var pb) && pb != null && !(pb is DBNull) && Convert.ToBoolean(pb),
                            ShowIfEmpty = !sd.TryGetValue("ShowIfEmpty", out var sie) || sie == null || (sie is DBNull) || Convert.ToBoolean(sie)
                        };
                        model.Template.Sections.Add(sec);
                    }

                    // Load fields
                    var fldRows = await SqlHelper.QueryAsync(
                        conn,
                        "SELECT * FROM dbo.ReportTemplateField WHERE ReportTemplateId = @tplId ORDER BY SortOrder",
                        new { tplId }, _db.CommandTimeoutSeconds, ct).ConfigureAwait(false);

                    foreach (var fd in fldRows)
                    {
                        var fld = new ReportTemplateFieldModel
                        {
                            Id = Convert.ToInt64(fd["Id"]),
                            ReportTemplateId = tplId,
                            ReportTemplateSectionId = fd.TryGetValue("ReportTemplateSectionId", out var rtsId) && rtsId != null && !(rtsId is DBNull) ? Convert.ToInt64(rtsId) : (long?)null,
                            TableSource = fd.TryGetValue("TableSource", out var ts) && ts != null ? ts.ToString()! : "ProcessDataLog",
                            SourceField = fd.TryGetValue("SourceField", out var sf) ? sf?.ToString() ?? "" : "",
                            Label = fd.TryGetValue("Label", out var lbl) ? lbl?.ToString() ?? "" : "",
                            Section = fd.TryGetValue("Section", out var secN) && secN != null ? secN.ToString()! : "",
                            SortOrder = fd.TryGetValue("SortOrder", out var so) && so != null && !(so is DBNull) ? Convert.ToInt32(so) : 0,
                            DataType = fd.TryGetValue("DataType", out var dt) && dt != null ? dt.ToString()! : "Text",
                            FormatString = fd.TryGetValue("FormatString", out var fs) ? fs?.ToString() ?? "0.0" : "0.0",
                            Units = fd.TryGetValue("Units", out var un) ? un?.ToString() : null,
                            Visible = !fd.TryGetValue("Visible", out var vis) || vis == null || (vis is DBNull) || Convert.ToBoolean(vis),
                            Column = fd.TryGetValue("Column", out var col) && col != null && !(col is DBNull) ? Convert.ToInt32(col) : 1,
                            Alignment = fd.TryGetValue("Alignment", out var al) && al != null ? al.ToString()! : "Left",
                            AggregationType = fd.TryGetValue("AggregationType", out var at) && at != null ? at.ToString()! : "None"
                        };
                        model.Template.Fields.Add(fld);
                        var matchingSec = model.Template.Sections.FirstOrDefault(sec => sec.Id == fld.ReportTemplateSectionId);
                        if (matchingSec != null) matchingSec.Fields.Add(fld);
                    }

                    // Load charts and series
                    var chartRows = await SqlHelper.QueryAsync(
                        conn,
                        "SELECT * FROM dbo.ReportTemplateChart WHERE ReportTemplateId = @tplId ORDER BY SortOrder",
                        new { tplId }, _db.CommandTimeoutSeconds, ct).ConfigureAwait(false);

                    foreach (var cd in chartRows)
                    {
                        var chartId = Convert.ToInt64(cd["Id"]);
                        var chart = new ReportTemplateChartModel
                        {
                            Id = chartId,
                            ReportTemplateId = tplId,
                            ReportTemplateSectionId = cd.TryGetValue("ReportTemplateSectionId", out var rtsId) && rtsId != null && !(rtsId is DBNull) ? Convert.ToInt64(rtsId) : (long?)null,
                            Title = cd.TryGetValue("Title", out var ctitle) ? ctitle?.ToString() ?? "" : "",
                            Height = cd.TryGetValue("Height", out var ch) && ch != null && !(ch is DBNull) ? Convert.ToSingle(ch) : 450f,
                            SortOrder = cd.TryGetValue("SortOrder", out var so) && so != null && !(so is DBNull) ? Convert.ToInt32(so) : 0,
                            PrimaryAxisTitle = cd.TryGetValue("PrimaryAxisTitle", out var pat) ? pat?.ToString() : null,
                            SecondaryAxisTitle = cd.TryGetValue("SecondaryAxisTitle", out var sat) ? sat?.ToString() : null,
                            PrimaryAxisMin = cd.TryGetValue("PrimaryAxisMin", out var pmin) && pmin != null && !(pmin is DBNull) ? Convert.ToDouble(pmin) : (double?)null,
                            PrimaryAxisMax = cd.TryGetValue("PrimaryAxisMax", out var pmax) && pmax != null && !(pmax is DBNull) ? Convert.ToDouble(pmax) : (double?)null,
                            PageBreakBefore = !cd.TryGetValue("PageBreakBefore", out var pb) || pb == null || (pb is DBNull) || Convert.ToBoolean(pb)
                        };

                        var seriesRows = await SqlHelper.QueryAsync(
                            conn,
                            "SELECT * FROM dbo.ReportTemplateChartSeries WHERE ReportTemplateChartId = @chartId ORDER BY SortOrder",
                            new { chartId }, _db.CommandTimeoutSeconds, ct).ConfigureAwait(false);

                        foreach (var srd in seriesRows)
                        {
                            var s = new ReportTemplateChartSeriesModel
                            {
                                Id = Convert.ToInt64(srd["Id"]),
                                ReportTemplateChartId = chartId,
                                SourceTag = srd.TryGetValue("SourceTag", out var stag) ? stag?.ToString() ?? "" : "",
                                Title = srd.TryGetValue("Title", out var stitle) ? stitle?.ToString() ?? "" : "",
                                SeriesType = srd.TryGetValue("SeriesType", out var stype) && stype != null ? stype.ToString()! : "Line",
                                ColorHex = srd.TryGetValue("ColorHex", out var chex) && chex != null ? chex.ToString()! : "#1976D2",
                                LineWidth = srd.TryGetValue("LineWidth", out var lw) && lw != null && !(lw is DBNull) ? Convert.ToInt32(lw) : 2,
                                UseSecondaryAxis = srd.TryGetValue("UseSecondaryAxis", out var usa) && usa != null && !(usa is DBNull) && Convert.ToBoolean(usa),
                                SortOrder = srd.TryGetValue("SortOrder", out var sso) && sso != null && !(sso is DBNull) ? Convert.ToInt32(sso) : 0
                            };
                            chart.Series.Add(s);
                        }

                        model.Template.Charts.Add(chart);
                        var matchingSec = model.Template.Sections.FirstOrDefault(sec => sec.Id == chart.ReportTemplateSectionId);
                        if (matchingSec != null) matchingSec.Charts.Add(chart);
                    }
                }
            }
            catch
            {
                // Graceful fallback if dynamic reporting tables (08/09 schema) are not yet present in this SQL Server database
            }
        }
    }
}
