using System;



using System.Collections.Generic;



using System.Linq;



using System.Threading;



using System.Threading.Tasks;



using System.IO;







using System.Data;







namespace Maximus.Reporting.BlenderWinCC.Data



{



    /// <summary>



    /// The single, renderer-agnostic container for everything a batch report prints.



    ///



    /// <para><b>Why a DataSet.</b> The built-in DevExpress layout, any end-user <c>.repx</c>



    /// override, and the planned SAP Crystal Reports layouts must all print byte-identical



    /// content. Binding all three to one <see cref="System.Data.DataSet"/> guarantees that:



    /// the readers fill the tables once, and each renderer is a pure view over them. Crystal



    /// consumes it as an ADO.NET "DataSet" datasource straight off the XSD emitted by



    /// <see cref="WriteSchema"/>; DevExpress binds each band to a table by name.</para>



    ///



    /// <para><b>Every table is guaranteed non-empty.</b> After



    /// <see cref="AddPlaceholders"/> runs, a table that legitimately returned zero rows



    /// carries exactly one row with <see cref="Col.IsPlaceholder"/> = <c>true</c> and blank



    /// values. That is what lets an empty section still print its title, its column headers



    /// and one "no data" line — the behaviour of the legacy WinCC reports, where the Batch



    /// Alarms page prints its header even on a batch that raised no alarms. Renderers must



    /// therefore always test <c>IsPlaceholder</c> before treating a row as real data.</para>



    ///



    /// <para><b>Table inventory</b> (see docs/03-DataSet-Schema.md for the full column list):</para>



    /// <list type="table">



    ///   <item><term>BatchHeader</term><description>Exactly one row: identity, timing, attribution, counts.</description></item>



    ///   <item><term>ProcessData</term><description>The Mode / Device Path / Start Time / Min / Max / Avg / Units table.</description></item>



    ///   <item><term>Setpoints</term><description>Flattened recipe setpoints and deviation limits.</description></item>



    ///   <item><term>Parameters</term><description>Structured per-parameter SP/limit/measured view.</description></item>



    ///   <item><term>Phases</term><description>Sequence phases with their timings.</description></item>



    ///   <item><term>Alarms</term><description>Batch alarms — sourced from the CCS database.</description></item>



    ///   <item><term>AuditLogs</term><description>Audit trail — sourced from the WinCC audit database.</description></item>



    ///   <item><term>TrendSeries</term><description>One row per trended tag (drives one chart page each).</description></item>



    ///   <item><term>TrendPoints</term><description>The sampled points behind those charts.</description></item>



    /// </list>



    /// </summary>



    public sealed class BatchReportDataSet : DataSet



    {



        // ------------------------------------------------------------------ names



        /// <summary>Canonical table names. Renderers and Crystal layouts bind by these strings.</summary>



        public static class Tbl



        {



            public const string BatchHeader = "BatchHeader";



            public const string ProcessData = "ProcessData";



            public const string Setpoints = "Setpoints";



            public const string Parameters = "Parameters";



            public const string Phases = "Phases";



            public const string Alarms = "Alarms";



            public const string AuditLogs = "AuditLogs";



            public const string TrendSeries = "TrendSeries";



            public const string TrendPoints = "TrendPoints";



            /// <summary>Recipe Start/End value table (docs/10 §1) — from EquipmentSettings/Parameters.</summary>



            public const string RecipeParameters = "RecipeParameters";

            /// <summary>Blender stage / parameter details (set &amp; actual speed/time per stage).</summary>
            public const string BlenderStages = "BlenderStages";



            /// <summary>Batch DataLog per-sample table (docs/10 §3) — one row per DataLog sample.</summary>



            public const string DataLog = "DataLog";



            public const string ReasonsForChange = "ReasonsForChange";



        }







        /// <summary>Column names shared across tables.</summary>



        public static class Col



        {



            public const string Sr = "Sr";



            public const string BatchId = "BatchId";



            public const string IsPlaceholder = "IsPlaceholder";



        }



        private void BuildReasonsForChange()



        {



            var t = NewTable(Tbl.ReasonsForChange);







            AddCommon(t);







            C(t, "Date", typeof(string));



            C(t, "Time", typeof(string));



            C(t, "Parameter", typeof(string));



            C(t, "Reason", typeof(string));



            C(t, "OldValue", typeof(string));



            C(t, "NewValue", typeof(string));



            C(t, "User", typeof(string));



        }



        public const string DataSetNamespace = "http://velox.local/ccs/batchreport.xsd";







        // ------------------------------------------------------------------ tables



        public DataTable BatchHeader => Tables[Tbl.BatchHeader]!;



        public DataTable ProcessData => Tables[Tbl.ProcessData]!;



        public DataTable Setpoints => Tables[Tbl.Setpoints]!;



        public DataTable Parameters => Tables[Tbl.Parameters]!;



        public DataTable Phases => Tables[Tbl.Phases]!;



        public DataTable Alarms => Tables[Tbl.Alarms]!;



        public DataTable AuditLogs => Tables[Tbl.AuditLogs]!;



        public DataTable TrendSeries => Tables[Tbl.TrendSeries]!;



        public DataTable TrendPoints => Tables[Tbl.TrendPoints]!;



        public DataTable RecipeParameters => Tables[Tbl.RecipeParameters]!;



        public DataTable DataLog => Tables[Tbl.DataLog]!;



        public DataTable ReasonsForChange => Tables[Tbl.ReasonsForChange]!;

        public DataTable BlenderStages => Tables[Tbl.BlenderStages]!;



        public BatchReportDataSet()



        {



            DataSetName = "BatchReportDataSet";



            Namespace = DataSetNamespace;



            Locale = System.Globalization.CultureInfo.InvariantCulture;



            EnforceConstraints = false;   // placeholder rows deliberately carry blank keys







            BuildBatchHeader();



            BuildProcessData();



            BuildSetpoints();



            BuildParameters();



            BuildPhases();



            BuildAlarms();



            BuildAuditLogs();



            BuildTrendSeries();



            BuildTrendPoints();



            BuildRecipeParameters();

            BuildBlenderStages();



            BuildDataLog();



            BuildRelations();



            BuildReasonsForChange();



        }







        // ------------------------------------------------------------------ schema



        private static DataColumn C(DataTable t, string name, Type type)



        {



            var c = new DataColumn(name, type) { AllowDBNull = true };



            t.Columns.Add(c);



            return c;



        }







        private DataTable NewTable(string name)



        {



            var t = new DataTable(name) { Namespace = DataSetNamespace, Locale = System.Globalization.CultureInfo.InvariantCulture };



            Tables.Add(t);



            return t;



        }







        /// <summary>Adds the two housekeeping columns every detail table carries.</summary>



        private static void AddCommon(DataTable t)



        {



            C(t, Col.Sr, typeof(int));



            C(t, Col.BatchId, typeof(string));



            var flag = C(t, Col.IsPlaceholder, typeof(bool));



            flag.AllowDBNull = false;



            flag.DefaultValue = false;



        }







        private void BuildBatchHeader()



        {



            var t = NewTable(Tbl.BatchHeader);



            C(t, Col.BatchId, typeof(string));







            // ---- recipe / product identity ----



            C(t, "RecipeType", typeof(string));       // Production | CIP | SIP | Drain



            C(t, "ReportType", typeof(string));       // printed as "Report Type:"



            C(t, "RecipeName", typeof(string));



            C(t, "ProductName", typeof(string));



            C(t, "BatchNo", typeof(int));



            C(t, "LotNo", typeof(double));

            C(t, "LotNoText", typeof(string));



            C(t, "ChargeNo", typeof(double));



            C(t, "BatchSize", typeof(string));



            // ---- timing (typed + preformatted, so Crystal needs no formulas) ----



            C(t, "StartTime", typeof(DateTime));



            C(t, "EndTime", typeof(DateTime));



            C(t, "StartTimeText", typeof(string));



            C(t, "EndTimeText", typeof(string));



            C(t, "BatchStart", typeof(DateTime));



            C(t, "BatchStartText", typeof(string));



            C(t, "BatchStop", typeof(DateTime));



            C(t, "BatchStopText", typeof(string));



            C(t, "Duration", typeof(string));



            C(t, "TotalTime", typeof(string));







            // ---- status ----



            C(t, "ExecStatus", typeof(string));



            C(t, "AlarmStatus", typeof(string));



            C(t, "ReportStatus", typeof(string));







            // ---- attribution (21 CFR Part 11) ----



            C(t, "StartUser", typeof(string));



            C(t, "EndUser", typeof(string));



            C(t, "StartUserCaption", typeof(string));   // e.g. "SIP Start User"



            C(t, "PrintedBy", typeof(string));



            C(t, "PrintDate", typeof(DateTime));



            C(t, "PrintDateText", typeof(string));



            C(t, "CheckedBy", typeof(string));



            C(t, "CheckedDate", typeof(DateTime));



            C(t, "CheckedDateText", typeof(string));



            C(t, "ApprovedBy", typeof(string));



            C(t, "ApprovedDate", typeof(DateTime));



            C(t, "ApprovedDateText", typeof(string));







            // ---- equipment identity (cover page + repeating page header) ----



            C(t, "CompanyName", typeof(string));



            C(t, "EquipmentName", typeof(string));



            C(t, "MachineModel", typeof(string));



            C(t, "ModelCaption", typeof(string));       // "Machine Model" or "Equipement ID"



            C(t, "SerialNumber", typeof(string));



            C(t, "SystemName", typeof(string));



            C(t, "SiteName", typeof(string));



            C(t, "ReportTitle", typeof(string));        // "Batch Report"
            C(t, "EquipmentId", typeof(string));
            C(t, "ProductCode", typeof(string));
            C(t, "PrintIntervalMin", typeof(string));
            C(t, "NoOfStages", typeof(string));







            // ---- legend / units strip on the setpoints page ----



            C(t, "TemperatureUnits", typeof(string));



            C(t, "PressureUnits", typeof(string));



            C(t, "FlowUnits", typeof(string));



            C(t, "DurationUnits", typeof(string));



            C(t, "SpeedUnits", typeof(string));



            C(t, "CurrentUnits", typeof(string));



            C(t, "ForceUnits", typeof(string));



            C(t, "GapUnits", typeof(string));







            // ---- section counts: let a renderer decide what to hide without re-counting ----



            C(t, "ProcessDataCount", typeof(int));



            C(t, "SetpointCount", typeof(int));



            C(t, "ParameterCount", typeof(int));



            C(t, "PhaseCount", typeof(int));



            C(t, "AlarmCount", typeof(int));



            C(t, "AuditCount", typeof(int));



            C(t, "TrendSeriesCount", typeof(int));



            C(t, "TrendPointCount", typeof(int));



            C(t, "RecipeParameterCount", typeof(int));



            C(t, "DataLogCount", typeof(int));







            // ---- provenance: which window hit which database, for the QA reviewer ----



            C(t, "AlarmSource", typeof(string));



            C(t, "AlarmWindowText", typeof(string));



            C(t, "AlarmOffsetMinutes", typeof(int));



            C(t, "AuditSource", typeof(string));



            C(t, "AuditWindowText", typeof(string));



            C(t, "AuditOffsetMinutes", typeof(int));



            C(t, "HasExternalRow", typeof(bool));



            C(t, "GeneratedBy", typeof(string));



            C(t, "GeneratedOn", typeof(DateTime));



        }







        private void BuildProcessData()



        {



            var t = NewTable(Tbl.ProcessData);



            AddCommon(t);



            C(t, "Mode", typeof(string));          // "SIP WARMUP", "PRODUCTION - RUN", "CIP PATH 1"



            C(t, "DevicePath", typeof(string));    // "TT-02"



            C(t, "StartTime", typeof(DateTime));



            C(t, "StartTimeText", typeof(string));



            C(t, "Minimum", typeof(double));



            C(t, "Maximum", typeof(double));



            C(t, "Average", typeof(double));



            C(t, "MinimumText", typeof(string));



            C(t, "MaximumText", typeof(string));



            C(t, "AverageText", typeof(string));



            C(t, "Units", typeof(string));



        }







        private void BuildSetpoints()



        {



            var t = NewTable(Tbl.Setpoints);



            AddCommon(t);



            C(t, "Phase", typeof(string));



            C(t, "Label", typeof(string));      // "P1 - Duration", "Outlet Temp SP", ...



            C(t, "Value", typeof(string));      // preformatted, units included where relevant



            C(t, "Group", typeof(string));      // logical grouping key for the wrapped grid



        }







        private void BuildParameters()



        {



            var t = NewTable(Tbl.Parameters);



            AddCommon(t);



            C(t, "Phase", typeof(string));



            C(t, "Name", typeof(string));



            C(t, "Units", typeof(string));



            C(t, "SetPoint", typeof(double));



            C(t, "LowLow", typeof(double));



            C(t, "Low", typeof(double));



            C(t, "High", typeof(double));



            C(t, "HighHigh", typeof(double));



            C(t, "Minimum", typeof(double));



            C(t, "Maximum", typeof(double));



            C(t, "Average", typeof(double));



            var ool = C(t, "OutOfLimits", typeof(bool));



            ool.AllowDBNull = false;



            ool.DefaultValue = false;



        }







        private void BuildPhases()



        {



            var t = NewTable(Tbl.Phases);



            AddCommon(t);



            C(t, "Name", typeof(string));



            C(t, "StartTime", typeof(DateTime));



            C(t, "EndTime", typeof(DateTime));



            C(t, "StartTimeText", typeof(string));



            C(t, "EndTimeText", typeof(string));



            C(t, "ElapsedTime", typeof(string));



            C(t, "ProcessTime", typeof(string));



            C(t, "Duration", typeof(string));



        }







        private void BuildAlarms()



        {



            var t = NewTable(Tbl.Alarms);



            AddCommon(t);



            C(t, "Date", typeof(string));



            C(t, "Time", typeof(string));



            C(t, "Type", typeof(string));          // "Alarm", "Warning", ...



            C(t, "Status", typeof(string));        // "+" came in, "-" went out



            C(t, "MessageText", typeof(string));



            C(t, "Source", typeof(string));        // carried for Crystal; not printed by the WinCC layout



            C(t, "Priority", typeof(string));



            C(t, "User", typeof(string));



            C(t, "TimeStamp", typeof(DateTime));   // parsed Date+Time, for sorting in Crystal
            C(t, "ClearedText", typeof(string));
            C(t, "DurationText", typeof(string));



        }







        private void BuildAuditLogs()
        {
            var t = NewTable(Tbl.AuditLogs);
            AddCommon(t);
            C(t, "Date", typeof(string));
            C(t, "Time", typeof(string));
            C(t, "DateText", typeof(string));
            C(t, "TimeText", typeof(string));
            C(t, "Event", typeof(string));         // cl_traildata.Legacy_FieldName
            C(t, "Action", typeof(string));        // cl_traildata.Reason
            C(t, "OldValue", typeof(string));
            C(t, "NewValue", typeof(string));
            C(t, "Parameter", typeof(string));
            C(t, "Message", typeof(string));
            C(t, "Tags", typeof(string));
            C(t, "User", typeof(string));          // cl_traildata.ApplicationUser
            C(t, "UserName", typeof(string));
            C(t, "TimeStamp", typeof(DateTime));

            // All 33 cl_traildata audit columns
            C(t, "ID", typeof(string));
            C(t, "ProjectID", typeof(string));
            C(t, "ProjectName", typeof(string));
            C(t, "DateTime", typeof(string));
            C(t, "TimeZoneOffset", typeof(string));
            C(t, "WindowsUser", typeof(string));
            C(t, "ApplicationUser", typeof(string));
            C(t, "ComputerName", typeof(string));
            C(t, "CategoryID", typeof(string));
            C(t, "SubCategoryID", typeof(string));
            C(t, "TargetID", typeof(string));
            C(t, "TargetName", typeof(string));
            C(t, "SpecificChangeID", typeof(string));
            C(t, "ModificationID", typeof(string));
            C(t, "OperatorMsgID", typeof(string));
            C(t, "Reason", typeof(string));
            C(t, "AuditType", typeof(string));
            C(t, "Legacy_ProjectGUID", typeof(string));
            C(t, "Legacy_DatabaseName", typeof(string));
            C(t, "Legacy_ApplicationName", typeof(string));
            C(t, "Legacy_TableName", typeof(string));
            C(t, "Legacy_FieldName", typeof(string));
            C(t, "Legacy_EventType", typeof(string));
            C(t, "Legacy_EventItem", typeof(string));
            C(t, "LocalIPAddress", typeof(string));
            C(t, "RemoteIPAddress", typeof(string));
            C(t, "ProductName", typeof(string));
            C(t, "ApplicationName", typeof(string));
            C(t, "TrackingCheckSum", typeof(string));
            C(t, "TrailID", typeof(string));
            C(t, "Misc", typeof(string));
        }







        private void BuildTrendSeries()



        {



            var t = NewTable(Tbl.TrendSeries);



            AddCommon(t);



            C(t, "Tag", typeof(string));           // "TT-02"



            C(t, "Description", typeof(string));   // "Outlet Temperature"



            C(t, "Title", typeof(string));         // "TT-02 Outlet Temperature"



            C(t, "Units", typeof(string));



            C(t, "UnitsCaption", typeof(string));  // "Temperature Units: °C"



            C(t, "Minimum", typeof(double));



            C(t, "Maximum", typeof(double));



            C(t, "Average", typeof(double));



            C(t, "Peak", typeof(double));



            C(t, "AxisMinimum", typeof(double));



            C(t, "AxisMaximum", typeof(double));



            C(t, "PointCount", typeof(int));



        }







        private void BuildTrendPoints()



        {



            var t = NewTable(Tbl.TrendPoints);



            AddCommon(t);



            C(t, "Tag", typeof(string));



            C(t, "TimeText", typeof(string));



            C(t, "TimeStamp", typeof(DateTime));



            C(t, "Value", typeof(double));



            C(t, "Units", typeof(string));



        }







        /// <summary>Every drive whose current/speed pair can appear in <see cref="DataLog"/>,



        /// in print order. Which ones a given machine actually shows is decided by



        /// <c>ReportingOptions.MachineProfiles</c>, not by this list — this is the full



        /// superset the table schema has room for.</summary>



        public static readonly string[] Drives = { "HFS", "VFS", "IFS", "SB", "ROLLS", "MILL" };







        private void BuildRecipeParameters()



        {



            var t = NewTable(Tbl.RecipeParameters);



            AddCommon(t);



            C(t, "Name", typeof(string));



            C(t, "Units", typeof(string));



            C(t, "StartValue", typeof(string));



            C(t, "EndValue", typeof(string));



        }







        private void BuildDataLog()



        {



            var t = NewTable(Tbl.DataLog);



            AddCommon(t);



            C(t, "Date", typeof(string));



            C(t, "Time", typeof(string));



            C(t, "TimeStamp", typeof(DateTime));







            foreach (var d in Drives)



            {



                C(t, $"{d}_AMP", typeof(double));



                C(t, $"{d}_AMP_TXT", typeof(string));



                C(t, $"{d}_RPM", typeof(double));



                C(t, $"{d}_RPM_TXT", typeof(string));



            }







            C(t, "ROLLS_FORCE", typeof(double));



            C(t, "ROLLS_FORCE_TXT", typeof(string));



            C(t, "ROLLS_GAP", typeof(double));



            C(t, "ROLLS_GAP_TXT", typeof(string));



            C(t, "ROLL_GAP_CONTROL", typeof(double));







            C(t, "WATER_INLET", typeof(double));



            C(t, "WATER_INLET_TXT", typeof(string));



            C(t, "WATER_OUTLET", typeof(double));



            C(t, "WATER_OUTLET_TXT", typeof(string));



            C(t, "VACUUM_DE_AERATION", typeof(double));



            C(t, "VACUUM_DE_AERATION_TXT", typeof(string));

            // Blender process detail / datalog columns
            C(t, "SetBlenderSpeed", typeof(double));
            C(t, "SetBlenderSpeedText", typeof(string));
            C(t, "ActualRpm", typeof(double));
            C(t, "ActualRpmText", typeof(string));
            C(t, "BlendingTime", typeof(string));
            C(t, "ActualTimeMinText", typeof(string));
            C(t, "ProcessStatus", typeof(string));
            C(t, "StageName", typeof(string));
            C(t, "EventDescription", typeof(string));

        }

        private void BuildBlenderStages()
        {
            var t = NewTable(Tbl.BlenderStages);
            AddCommon(t);
            C(t, "StageNumber", typeof(string));
            C(t, "StageName", typeof(string));
            C(t, "SetSpeedText", typeof(string));
            C(t, "ActualSpeedText", typeof(string));
            C(t, "SetTimeText", typeof(string));
            C(t, "ActualTimeText", typeof(string));
            C(t, "SetTimeMinText", typeof(string));
            C(t, "ActualTimeMinText", typeof(string));
        }







        /// <summary>



        /// Dynamically ensures numeric and formatted text columns exist in DataLog table.



        /// </summary>



        public void EnsureDataLogColumn(string name)



        {



            if (string.IsNullOrWhiteSpace(name)) return;



            var clean = name.Trim();



            if (!DataLog.Columns.Contains(clean))



            {



                DataLog.Columns.Add(clean, typeof(double));



            }



            var txtCol = $"{clean}_TXT";



            if (!DataLog.Columns.Contains(txtCol))



            {



                DataLog.Columns.Add(txtCol, typeof(string));



            }



        }







        /// <summary>



        /// Header -&gt; detail relations on BatchId. They are not required by the DevExpress



        /// layout (every band binds to a table directly) but Crystal Reports uses them to



        /// pre-link the tables in the Database Expert, which removes a manual step and a



        /// whole class of "records multiplied by 40" join mistakes.



        /// Constraints are switched off so placeholder rows with a blank BatchId are legal.



        /// </summary>



        private void BuildRelations()



        {



            void Relate(string child)



            {



                Relations.Add(new DataRelation(



                    $"FK_{Tbl.BatchHeader}_{child}",



                    BatchHeader.Columns[Col.BatchId]!,



                    Tables[child]!.Columns[Col.BatchId]!,



                    createConstraints: false)



                { Nested = false });



            }







            Relate(Tbl.ProcessData);



            Relate(Tbl.Setpoints);



            Relate(Tbl.Parameters);



            Relate(Tbl.Phases);



            Relate(Tbl.Alarms);



            Relate(Tbl.AuditLogs);



            Relate(Tbl.TrendSeries);



            Relate(Tbl.TrendPoints);



            Relate(Tbl.RecipeParameters);



            Relate(Tbl.DataLog);



        }







        // ------------------------------------------------------------------ behaviour



        /// <summary>



        /// Guarantees every detail table has at least one row so that an empty section still



        /// prints in the same format (title + column headers + one "no data" line). The



        /// injected row has <c>IsPlaceholder = true</c>, <c>Sr = 0</c> and blank values;



        /// renderers switch on that flag rather than counting rows.



        /// </summary>



        public void AddPlaceholders(string batchId)



        {



            foreach (DataTable t in Tables)



            {



                if (t.TableName == Tbl.BatchHeader) continue;



                if (t.Rows.Count > 0) continue;







                var row = t.NewRow();



                row[Col.Sr] = 0;



                row[Col.BatchId] = batchId ?? string.Empty;



                row[Col.IsPlaceholder] = true;



                t.Rows.Add(row);



            }



            AcceptChanges();



        }







        /// <summary>Row count excluding the injected placeholder, i.e. genuine data rows.</summary>



        public int RealRowCount(string tableName)



        {



            var t = Tables[tableName];



            if (t is null) return 0;



            var n = 0;



            foreach (DataRow r in t.Rows)



                if (r[Col.IsPlaceholder] is not bool b || !b) n++;



            return n;



        }







        /// <summary>True when the named table holds no genuine rows.</summary>



        public bool IsEmpty(string tableName) => RealRowCount(tableName) == 0;







        /// <summary>The single header row (never null once the builder has run).</summary>



        public DataRow? Header => BatchHeader.Rows.Count > 0 ? BatchHeader.Rows[0] : null;







        public string? HeaderString(string column) =>



            Header is { } h && h.Table.Columns.Contains(column) && h[column] != DBNull.Value



                ? Convert.ToString(h[column], System.Globalization.CultureInfo.CurrentCulture)



                : null;







        // ------------------------------------------------------------------ Crystal hand-off



        /// <summary>



        /// Writes the XSD that SAP Crystal Reports consumes as an ADO.NET DataSet



        /// datasource (Database Expert &gt; Create New Connection &gt; ADO.NET (XML) &gt;



        /// point at this file). The schema is stable: adding a column is additive and does



        /// not invalidate existing .rpt layouts.



        /// </summary>



        public void WriteSchema(string path)



        {



            var dir = System.IO.Path.GetDirectoryName(path);



            if (!string.IsNullOrEmpty(dir)) System.IO.Directory.CreateDirectory(dir);



            WriteXmlSchema(path);



        }







        /// <summary>Writes the populated data as XML next to the schema — used to preview a



        /// real batch inside the Crystal designer without a live database connection.</summary>



        public void WriteData(string path)



        {



            var dir = System.IO.Path.GetDirectoryName(path);



            if (!string.IsNullOrEmpty(dir)) System.IO.Directory.CreateDirectory(dir);



            WriteXml(path, XmlWriteMode.WriteSchema);



        }



    }



}



