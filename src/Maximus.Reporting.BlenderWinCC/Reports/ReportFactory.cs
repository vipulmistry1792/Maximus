using System;

using System.Collections.Generic;

using System.IO;

using System.Linq;

using System.Threading;

using System.Threading.Tasks;

using Maximus.Reporting.BlenderWinCC.Configuration;

using Maximus.Reporting.BlenderWinCC.Data;

using DevExpress.XtraReports.UI;



namespace Maximus.Reporting.BlenderWinCC.Reports

{

    /// <summary>

    /// Creates the XtraReport to preview / print / export / design. Resolution order for a

    /// batch report:

    /// <list type="number">

    ///   <item><description>If <c>{TemplateDirectory}/{RecipeType}.repx</c> exists, load that

    ///   end-user-designed layout and bind the batch's <see cref="BatchReportDataSet"/> to it

    ///   (designers iterate with no rebuild).</description></item>

    ///   <item><description>Otherwise use the built-in, validated

    ///   <see cref="BatchReportDocument"/>.</description></item>

    /// </list>

    /// </summary>

    public sealed class ReportFactory

    {

        private readonly ReportingOptions _opts;



        public ReportFactory(ReportingOptions opts) => _opts = opts;

        public void PreviewBlenderSample(BatchReportModel model, ReportOptions? reportOptions = null)
        {
            var doc = CreateBatchReport(model, reportOptions ?? ReportOptions.Default);
            using (var tool = new ReportPrintTool(doc))
            {
                tool.ShowRibbonPreviewDialog();
            }
        }

        public void ExportBlenderSamplePdf(BatchReportModel model, string pdfPath, ReportOptions? reportOptions = null)
        {
            var doc = CreateBatchReport(model, reportOptions ?? ReportOptions.Default);
            doc.ExportToPdf(pdfPath);
        }



        private string ResolveDir(string configured) =>

            Path.IsPathRooted(configured) ? configured : Path.Combine(AppContext.BaseDirectory, configured);



        public string TemplateDirectory => ResolveDir(_opts.TemplateDirectory);

        public string DataSetDirectory => ResolveDir(_opts.DataSetDirectory);



        public string RepxPathFor(string? recipeType) =>

            Path.Combine(TemplateDirectory, $"{(string.IsNullOrWhiteSpace(recipeType) ? "Batch" : recipeType.Trim())}.repx");



        public string RepxPathForAlarm() => Path.Combine(TemplateDirectory, "Alarm.repx");

        public string RepxPathForAudit() => Path.Combine(TemplateDirectory, "Audit.repx");



        public bool HasRepxOverride(string? recipeType) => File.Exists(RepxPathFor(recipeType));

        public bool HasAlarmRepxOverride => File.Exists(RepxPathForAlarm());

        public bool HasAuditRepxOverride => File.Exists(RepxPathForAudit());



        public void EnsureTemplateDirectory()

        {

            if (!Directory.Exists(TemplateDirectory))

                Directory.CreateDirectory(TemplateDirectory);

        }



        public void EnsureDataSetDirectory()

        {

            if (!Directory.Exists(DataSetDirectory))

                Directory.CreateDirectory(DataSetDirectory);

        }



        // ---------------------------------------------------------------- batch report

        public XtraReport CreateBatchReport(BatchReportModel model, ReportOptions reportOptions)

        {

            var printedBy = !string.IsNullOrWhiteSpace(model.PrintedBy)

                ? model.PrintedBy

                : Environment.UserName;

            model.PrintedBy = printedBy;



            var ds = BatchReportDataSetBuilder.Build(model, _opts);

            model.DataSet = ds;



            if (ds.BatchHeader.Rows.Count > 0)

            {

                var r = ds.BatchHeader.Rows[0];

                r["PrintedBy"] = printedBy;

                r["GeneratedBy"] = printedBy;

            }



            if (_opts.ExportDataSetOnGenerate)

            {

                try { ExportDataSet(ds, model.RecipeType, model.BatchId); }

                catch { /* hand-off convenience; never block report */ }

            }



            var recipe = string.IsNullOrWhiteSpace(model.RecipeType) ? "Batch" : model.RecipeType.Trim();

            var repx = RepxPathFor(recipe);

            if (File.Exists(repx))

            {

                var custom = XtraReport.FromFile(repx, true);

                custom.DataSource = ds;

                custom.DataMember = BatchReportDataSet.Tbl.BatchHeader;

                return custom;

            }



            // Dynamic Reporting: If dynamic reporting is enabled and a template or custom equipment profile is resolved

            if (_opts.EnableDynamicReporting && (model.Template != null || (model.EquipmentProfile != null && !string.Equals(model.EquipmentProfile.Category, "RollerCompactor", StringComparison.OrdinalIgnoreCase))))

            {

                return new DynamicReportDocument(model, _opts, reportOptions);

            }



            var doc = new BatchReportDocument(recipe, _opts, reportOptions);

            doc.Bind(ds);

            return doc;

        }



        /// <summary>Explicitly create dynamic metadata-driven report document.</summary>

        public XtraReport CreateDynamicBatchReport(BatchReportModel model, ReportOptions reportOptions) =>

            new DynamicReportDocument(model, _opts, reportOptions);



        // ---------------------------------------------------------------- audit report

        public XtraReport CreateAuditReport(AuditReportModel model)

        {

            if (model != null) model.DateTimeFormat = _opts.DateTimeFormat;

            var repx = RepxPathForAudit();

            if (File.Exists(repx))

            {

                var custom = XtraReport.FromFile(repx, true);

                custom.DataSource = model?.Rows;

                return custom;

            }



            var doc = new AuditReportDocument(_opts);

            if (model != null) doc.Bind(model);

            return doc;

        }



        // ---------------------------------------------------------------- alarm report

        public XtraReport CreateAlarmReport(AlarmReportModel model, string? alarmSource = null)

        {

            if (model != null) model.DateTimeFormat = _opts.DateTimeFormat;

            var ds = BatchReportDataSetBuilder.BuildAlarmsOnly(model, _opts, alarmSource);

            var repx = RepxPathForAlarm();

            if (File.Exists(repx))

            {

                var custom = XtraReport.FromFile(repx, true);

                custom.DataSource = ds;

                custom.DataMember = BatchReportDataSet.Tbl.Alarms;

                return custom;

            }



            var doc = new AlarmReportDocument(_opts);

            doc.Bind(ds, model);

            return doc;

        }



        // ---------------------------------------------------------------- design templates

        public XtraReport CreateDesignBatchReport(string recipeType, BatchReportModel? model = null)

        {

            EnsureTemplateDirectory();

            var recipe = string.IsNullOrWhiteSpace(recipeType) ? "Batch" : recipeType.Trim();

            var repx = RepxPathFor(recipe);

            var ds = model != null

                ? (model.DataSet = BatchReportDataSetBuilder.Build(model, _opts))

                : new BatchReportDataSet();



            if (File.Exists(repx))

            {

                var custom = XtraReport.FromFile(repx, true);

                custom.DataSource = ds;

                custom.DataMember = BatchReportDataSet.Tbl.BatchHeader;

                return custom;

            }



            var doc = new BatchReportDocument(recipe, _opts, ReportOptions.Default);

            doc.Bind(ds);

            return doc;

        }



        public XtraReport CreateDesignAlarmReport(AlarmReportModel? model = null, string? alarmSource = null)

        {

            EnsureTemplateDirectory();

            var repx = RepxPathForAlarm();

            var m = model ?? new AlarmReportModel();

            var ds = BatchReportDataSetBuilder.BuildAlarmsOnly(m, _opts, alarmSource);



            if (File.Exists(repx))

            {

                var custom = XtraReport.FromFile(repx, true);

                custom.DataSource = ds;

                custom.DataMember = BatchReportDataSet.Tbl.Alarms;

                return custom;

            }



            var doc = new AlarmReportDocument(_opts);

            doc.Bind(ds, m);

            return doc;

        }



        public XtraReport CreateDesignAuditReport(AuditReportModel? model = null)

        {

            EnsureTemplateDirectory();

            var repx = RepxPathForAudit();

            var m = model ?? new AuditReportModel();



            if (File.Exists(repx))

            {

                var custom = XtraReport.FromFile(repx, true);

                custom.DataSource = m.Rows;

                return custom;

            }



            var doc = new AuditReportDocument(_opts);

            doc.Bind(m);

            return doc;

        }



        public string ExportSchemaOnly()

        {

            EnsureDataSetDirectory();

            var xsdPath = Path.Combine(DataSetDirectory, "BatchReportDataSet.xsd");

            using (var ds = new BatchReportDataSet())

            {

                ds.WriteXmlSchema(xsdPath);

            }

            return xsdPath;

        }



        public void ExportDataSet(BatchReportDataSet ds, string? recipeType, string? batchId)

        {

            EnsureDataSetDirectory();

            var prefix = $"{(string.IsNullOrWhiteSpace(recipeType) ? "Batch" : recipeType.Trim())}_{batchId ?? "Sample"}";

            var xmlPath = Path.Combine(DataSetDirectory, $"{prefix}_Data.xml");

            var xsdPath = Path.Combine(DataSetDirectory, "BatchReportDataSet.xsd");



            ds.WriteXml(xmlPath, System.Data.XmlWriteMode.WriteSchema);

            if (!File.Exists(xsdPath))

                ds.WriteXmlSchema(xsdPath);

        }

    }

}

