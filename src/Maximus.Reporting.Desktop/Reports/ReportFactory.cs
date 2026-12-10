using Maximus.Core.Abstractions;
using Maximus.Core.Enums;
using Maximus.Reporting.Desktop.Configuration;
using Maximus.Reporting.Desktop.Data;
using DevExpress.XtraReports.UI;
using System.IO;

namespace Maximus.Reporting.Desktop.Reports;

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
///
/// <para><b>One dataset, three renderers.</b> Both paths bind the same dataset instance,
/// and <see cref="ExportDataSet"/> writes that instance out as XSD + XML for SAP Crystal
/// Reports. That is what guarantees a Crystal layout and the DevExpress layout print the
/// same numbers — neither renderer re-queries or re-formats anything.</para>
/// </summary>
public sealed class ReportFactory
{
    private readonly ReportingOptions _opts;

    public ReportFactory(ReportingOptions opts) => _opts = opts;

    private static string RecipeTypeName(BatchReportType t) => t switch
    {
        BatchReportType.Production => "Production",
        BatchReportType.Cip => "CIP",
        BatchReportType.Sip => "SIP",
        BatchReportType.Drain => "Drain",
        _ => "Unknown",
    };

    private string ResolveDir(string configured) =>
        Path.IsPathRooted(configured) ? configured : Path.Combine(AppContext.BaseDirectory, configured);

    private string TemplateDirectory => ResolveDir(_opts.TemplateDirectory);
    public string DataSetDirectory => ResolveDir(_opts.DataSetDirectory);

    public string RepxPathFor(BatchReportType type) =>
        Path.Combine(TemplateDirectory, $"{RecipeTypeName(type)}.repx");

    public bool HasRepxOverride(BatchReportType type) => File.Exists(RepxPathFor(type));

    // ---------------------------------------------------------------- batch report
    /// <summary>Build the report for a loaded batch model.</summary>
    public XtraReport CreateBatchReport(
        BatchReportType type,
        BatchReportModel model,
        ReportOptions reportOptions)
    {
        var printedBy = !string.IsNullOrWhiteSpace(model.PrintedBy)
            ? model.PrintedBy
            : Environment.UserName;
        model.PrintedBy = printedBy;

        var ds = model.DataSet ??= BatchReportDataSetBuilder.Build(model, _opts);
        model.DataSet = ds;

        if (ds.BatchHeader.Rows.Count > 0)
        {
            var r = ds.BatchHeader.Rows[0];
            r["PrintedBy"] = printedBy;
            r["GeneratedBy"] = printedBy;
        }

        if (_opts.ExportDataSetOnGenerate)
        {
            try
            {
                ExportDataSet(ds, type, model.BatchId);
            }
            catch
            {
            }
        }

        var repx = RepxPathFor(type);

        if (File.Exists(repx))
        {
            var custom = XtraReport.FromFile(repx, true);
            custom.DataSource = ds;
            custom.DataMember = BatchReportDataSet.Tbl.BatchHeader;
            return custom;
        }

        // Global Pharma: If dynamic reporting is enabled and a dynamic template or custom equipment profile exists, render DynamicReportDocument
        if (_opts.EnableDynamicReporting && (model.Template != null || (model.EquipmentProfile != null && !string.Equals(model.EquipmentProfile.Category, "RollerCompactor", StringComparison.OrdinalIgnoreCase))))
        {
            return new DynamicReportDocument(model, _opts, reportOptions);
        }

        var doc = new BatchReportDocument(
            RecipeTypeName(type),
            _opts,
            reportOptions);

        doc.Bind(ds);

        return doc;
    }

    /// <summary>Explicitly create dynamic metadata-driven report document.</summary>
    public XtraReport CreateDynamicBatchReport(BatchReportModel model, ReportOptions reportOptions) =>
        new DynamicReportDocument(model, _opts, reportOptions);

    // ---------------------------------------------------------------- other reports
    /// <summary>Build a report directly from the database-driven template engine output.</summary>
    public XtraReport CreateFromTemplate(RenderedReport rendered) =>
        TemplateReportBuilder.Build(rendered, _opts);

    /// <summary>Build the standalone audit trail report for an operator-chosen window.</summary>
    public XtraReport CreateAuditReport(AuditReportModel model)
    {
        var doc = new AuditReportDocument(_opts);
        doc.Bind(model);
        return doc;
    }

    /// <summary>
    /// Build the standalone alarm report for the Alarms ribbon page. Uses the same
    /// dataset shape as the batch report so the two always agree.
    /// </summary>
    public XtraReport CreateAlarmReport(AlarmReportModel model, string? alarmSource = null)
    {
        var ds = BatchReportDataSetBuilder.BuildAlarmsOnly(model, _opts, alarmSource);
        var doc = new AlarmReportDocument(_opts);
        doc.Bind(ds, model);
        return doc;
    }

    /// <summary>A fresh, unbound built-in document — used to open the End-User Designer.</summary>
    public XtraReport CreateDesignTemplate(
        BatchReportType type)
    {
        var repx = RepxPathFor(type);

        if (File.Exists(repx))
            return XtraReport.FromFile(repx, true);

        return new BatchReportDocument(
            RecipeTypeName(type),
            _opts,
            new ReportOptions());
    }

    // ---------------------------------------------------------------- Crystal hand-off
    /// <summary>
    /// Writes the Crystal Reports hand-off pair into <see cref="DataSetDirectory"/>:
    /// <list type="bullet">
    ///   <item><description><c>BatchReportDataSet.xsd</c> — the stable schema, added once to
    ///   the Crystal designer as an ADO.NET (XML) datasource.</description></item>
    ///   <item><description><c>{Recipe}_{BatchId}_{timestamp}.xml</c> — a real batch's data,
    ///   so the layout can be previewed with live-looking values offline.</description></item>
    /// </list>
    /// Returns the path of the XML file.
    /// </summary>
    public string ExportDataSet(BatchReportDataSet ds, BatchReportType type, string batchId)
    {
        var dir = DataSetDirectory;
        Directory.CreateDirectory(dir);

        var schemaPath = Path.Combine(dir, "BatchReportDataSet.xsd");
        ds.WriteSchema(schemaPath);

        var safeBatch = string.Concat((batchId ?? "batch")
            .Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '_'));
        var dataPath = Path.Combine(dir,
            $"{RecipeTypeName(type)}_{safeBatch}_{DateTime.Now:yyyyMMdd_HHmmss}.xml");
        ds.WriteData(dataPath);
        return dataPath;
    }

    /// <summary>Writes only the schema — enough to start designing a Crystal layout
    /// before any batch exists.</summary>
    public string ExportSchemaOnly()
    {
        var dir = DataSetDirectory;
        Directory.CreateDirectory(dir);
        var schemaPath = Path.Combine(dir, "BatchReportDataSet.xsd");
        new BatchReportDataSet().WriteSchema(schemaPath);
        return schemaPath;
    }

    public void EnsureTemplateDirectory() => Directory.CreateDirectory(TemplateDirectory);
    public void EnsureDataSetDirectory() => Directory.CreateDirectory(DataSetDirectory);
}
