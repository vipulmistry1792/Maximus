using System;
using System.IO;
using System.Security.Cryptography;
using DevExpress.XtraPrinting;
using DevExpress.XtraReports.UI;
using Maximus.Reporting.Engine.Configuration;
using Maximus.Reporting.Engine.Data;
using Maximus.Reporting.Engine.Models;

namespace Maximus.Reporting.Engine.Reports
{
    public sealed class ReportExportResult
    {
        public byte[] Bytes { get; set; } = Array.Empty<byte>();
        public string ContentType { get; set; } = "application/pdf";
        public string FileExtension { get; set; } = ".pdf";
        public string Sha256Hex { get; set; } = string.Empty;
    }

    /// <summary>
    /// Resolves the report layout in precedence order:
    /// 1) {TemplateKey}.repx
    /// 2) {ReportKey}_{Machine}.repx
    /// 3) {ReportKey}.repx
    /// 4) {RecipeType}.repx
    /// 5) UniversalDynamicReportDocument (100% metadata-driven)
    /// Also handles PDF, PDF/A, XLSX, CSV export with SHA-256 integrity hashing.
    /// </summary>
    public sealed class UniversalReportFactory
    {
        private readonly UnifiedReportingConfig _config;

        public UniversalReportFactory(UnifiedReportingConfig config)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
        }

        public string TemplateDirectory =>
            Path.IsPathRooted(_config.TemplateDirectory)
                ? _config.TemplateDirectory
                : Path.Combine(AppContext.BaseDirectory, _config.TemplateDirectory);

        public string? ResolveRepxPath(UniversalReportPayload payload)
        {
            if (!Directory.Exists(TemplateDirectory)) return null;

            var candidates = new[]
            {
                !string.IsNullOrWhiteSpace(payload.TemplateKey) ? $"{payload.TemplateKey.Trim()}.repx" : null,
                !string.IsNullOrWhiteSpace(payload.Machine) ? $"{payload.ReportKey.Trim()}_{payload.Machine!.Trim()}.repx" : null,
                !string.IsNullOrWhiteSpace(payload.ReportKey) ? $"{payload.ReportKey.Trim()}.repx" : null,
                !string.IsNullOrWhiteSpace(payload.RecipeType) ? $"{payload.RecipeType.Trim()}.repx" : null
            };

            foreach (var name in candidates)
            {
                if (string.IsNullOrWhiteSpace(name)) continue;
                var full = Path.Combine(TemplateDirectory, name);
                if (File.Exists(full)) return full;
            }
            return null;
        }

        public XtraReport CreateReport(UniversalReportPayload payload, ReportThemeOptions? themeOptions = null)
        {
            if (payload == null) throw new ArgumentNullException(nameof(payload));
            var ds = payload.DataSet ?? UniversalDataSetBuilder.Build(payload, addEmptyPlaceholders: true);

            var repx = ResolveRepxPath(payload);
            if (!string.IsNullOrWhiteSpace(repx))
            {
                var custom = XtraReport.FromFile(repx!, true);
                custom.DataSource = ds;
                custom.DataMember = UniversalDataSetBuilder.HeaderTableName;
                return custom;
            }

            var doc = new UniversalDynamicReportDocument(payload, _config, themeOptions);
            doc.DataSource = ds;
            return doc;
        }

        public XtraReport CreateDesignReport(UniversalReportPayload payload, ReportThemeOptions? themeOptions = null)
        {
            if (!Directory.Exists(TemplateDirectory))
                Directory.CreateDirectory(TemplateDirectory);

            var ds = payload.DataSet ?? UniversalDataSetBuilder.Build(payload, addEmptyPlaceholders: true);
            var repx = ResolveRepxPath(payload);
            if (!string.IsNullOrWhiteSpace(repx))
            {
                var existing = XtraReport.FromFile(repx!, true);
                existing.DataSource = ds;
                existing.DataMember = UniversalDataSetBuilder.HeaderTableName;
                return existing;
            }

            var starter = new UniversalDynamicReportDocument(payload, _config, themeOptions);
            starter.DataSource = ds;
            starter.DataMember = UniversalDataSetBuilder.HeaderTableName;
            return starter;
        }

        public static ReportExportResult Export(XtraReport report, string format)
        {
            if (report == null) throw new ArgumentNullException(nameof(report));
            using var ms = new MemoryStream();
            var fmt = (format ?? "pdf").Trim().ToLowerInvariant();
            string contentType;
            string ext;

            switch (fmt)
            {
                case "pdfa":
                case "pdf/a":
                    report.ExportToPdf(ms, new PdfExportOptions { PdfACompatibility = PdfACompatibility.PdfA1b });
                    contentType = "application/pdf";
                    ext = ".pdf";
                    break;
                case "xlsx":
                case "excel":
                    report.ExportToXlsx(ms);
                    contentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
                    ext = ".xlsx";
                    break;
                case "csv":
                    report.ExportToCsv(ms);
                    contentType = "text/csv";
                    ext = ".csv";
                    break;
                default:
                    report.ExportToPdf(ms);
                    contentType = "application/pdf";
                    ext = ".pdf";
                    break;
            }

            var bytes = ms.ToArray();
            return new ReportExportResult
            {
                Bytes = bytes,
                ContentType = contentType,
                FileExtension = ext,
                Sha256Hex = ComputeSha256(bytes)
            };
        }

        public static string ComputeSha256(byte[] data)
        {
            using var sha = SHA256.Create();
            var hash = sha.ComputeHash(data);
            return BitConverter.ToString(hash).Replace("-", string.Empty).ToLowerInvariant();
        }
    }
}
