using DevExpress.XtraPrinting;
using DevExpress.XtraReports.UI;
using Maximus.Core.Enums;
using Maximus.Reporting.Desktop.Configuration;
using System.IO;

namespace Maximus.Reporting.Desktop.Services;

/// <summary>
/// Exports a rendered XtraReport to PDF or XLSX using a stable, GMP-friendly filename
/// convention: {RecipeType}_{BatchId}_{yyyyMMdd_HHmmss}.{ext}. Files land in the
/// configured export directory (created on demand).
/// </summary>
public sealed class ReportExportService
{
    private readonly ReportingOptions _opts;

    public ReportExportService(ReportingOptions opts) => _opts = opts;

    public string ExportDirectory
    {
        get
        {
            var dir = Path.IsPathRooted(_opts.ExportDirectory)
                ? _opts.ExportDirectory
                : Path.Combine(AppContext.BaseDirectory, _opts.ExportDirectory);
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    public string BuildFileName(BatchReportType recipeType, string batchId, string extension)
    {
        var safeBatch = string.Concat((batchId ?? "batch").Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '_'));
        var name = $"{recipeType}_{safeBatch}_{DateTime.Now:yyyyMMdd_HHmmss}.{extension.TrimStart('.')}";
        return Path.Combine(ExportDirectory, name);
    }

    /// <summary>Filename for a non-batch report, e.g. Audit_20260717_1830.pdf.</summary>
    public string BuildFileName(string namePrefix, string extension)
    {
        var safe = string.Concat((namePrefix ?? "report").Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '_'));
        var name = $"{safe}_{DateTime.Now:yyyyMMdd_HHmmss}.{extension.TrimStart('.')}";
        return Path.Combine(ExportDirectory, name);
    }

    public Task<string> ExportPdfAsync(XtraReport report, string namePrefix)
        => Task.Run(() =>
        {
            var path = BuildFileName(namePrefix, "pdf");
            var options = new PdfExportOptions
            {
                DocumentOptions = { Application = "CCS Batch Reporting" },
                PdfACompatibility = PdfACompatibility.PdfA2b,
                ShowPrintDialogOnOpen = false,
            };
            report.ExportToPdf(path, options);
            return path;
        });

    public Task<string> ExportXlsxAsync(XtraReport report, string namePrefix)
        => Task.Run(() =>
        {
            var path = BuildFileName(namePrefix, "xlsx");
            var options = new XlsxExportOptions
            {
                ExportMode = XlsxExportMode.SingleFile,
                ShowGridLines = true,
            };
            report.ExportToXlsx(path, options);
            return path;
        });

    public Task<string> ExportPdfAsync(XtraReport report, BatchReportType recipeType, string batchId)
        => Task.Run(() =>
        {
            var path = BuildFileName(recipeType, batchId, "pdf");
            var options = new PdfExportOptions
            {
                DocumentOptions = { Application = "CCS Batch Reporting" },
                PdfACompatibility = PdfACompatibility.PdfA2b,   // archival-grade PDF/A for records
                ShowPrintDialogOnOpen = false,
            };
            report.ExportToPdf(path, options);
            return path;
        });

    public Task<string> ExportXlsxAsync(XtraReport report, BatchReportType recipeType, string batchId)
        => Task.Run(() =>
        {
            var path = BuildFileName(recipeType, batchId, "xlsx");
            var options = new XlsxExportOptions
            {
                ExportMode = XlsxExportMode.SingleFile,
                ShowGridLines = true,
            };
            report.ExportToXlsx(path, options);
            return path;
        });
}
