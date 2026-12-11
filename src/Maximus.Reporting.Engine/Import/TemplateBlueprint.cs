#if !NETFRAMEWORK
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Maximus.Reporting.Engine.Models;

namespace Maximus.Reporting.Engine.Import
{
    public sealed class BlueprintHeaderField
    {
        public string Label { get; set; } = string.Empty;
        public string SampleValue { get; set; } = string.Empty;
        public string? MappedColumn { get; set; }
        public double Confidence { get; set; }
    }

    public sealed class BlueprintColumn
    {
        public string HeaderText { get; set; } = string.Empty;
        public string? Units { get; set; }
        public float WidthWeight { get; set; } = 100f;
        public string Alignment { get; set; } = "Left";
        public string DataType { get; set; } = "Text";
        public string? FormatString { get; set; }
        public string AggregationType { get; set; } = "None";
        public string? MappedColumn { get; set; }
        public double Confidence { get; set; }
    }

    public sealed class BlueprintTable
    {
        public string TableKey { get; set; } = "MainTable";
        public string Title { get; set; } = "PROCESS DATA";
        public List<BlueprintColumn> Columns { get; set; } = new();
    }

    public sealed class BlueprintSignatureRole
    {
        public int StepNumber { get; set; }
        public string Caption { get; set; } = string.Empty;
        public string RoleName { get; set; } = "Reviewer";
    }

    public sealed class TemplateBlueprint
    {
        public string SourceFileName { get; set; } = string.Empty;
        public string SourceKind { get; set; } = "Excel"; // Excel | Pdf | Image
        public string SuggestedTemplateKey { get; set; } = "IMPORTED-TEMPLATE";
        public string Title { get; set; } = "BATCH REPORT";
        public string PageSize { get; set; } = "A4";
        public string Orientation { get; set; } = "Portrait";
        public List<BlueprintHeaderField> HeaderFields { get; set; } = new();
        public List<BlueprintTable> Tables { get; set; } = new();
        public List<BlueprintSignatureRole> Signatures { get; set; } = new();
        public List<string> Warnings { get; set; } = new();
    }

    public interface IVisionBlueprintExtractor
    {
        Task<TemplateBlueprint?> ExtractAsync(
            Stream fileStream,
            string fileName,
            string contentType,
            CancellationToken ct = default);
    }

    public sealed class TemplateImportResult
    {
        public TemplateBlueprint Blueprint { get; set; } = new();
        public ReportTemplateModel DraftTemplate { get; set; } = new();
        public string RepxXml { get; set; } = string.Empty;
        public string? SavedRepxPath { get; set; }
    }
}
#endif
