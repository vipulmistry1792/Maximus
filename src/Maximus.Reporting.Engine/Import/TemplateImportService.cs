#if !NETFRAMEWORK
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Maximus.Reporting.Engine.Abstractions;
using Maximus.Reporting.Engine.Configuration;
using Maximus.Reporting.Engine.Models;
using Maximus.Reporting.Engine.Reports;

namespace Maximus.Reporting.Engine.Import
{
    /// <summary>
    /// Converts an uploaded sample format (.xlsx, .pdf, .jpg, .png) into a GAMP 5 Draft
    /// <see cref="ReportTemplateModel"/> + DevExpress <c>.repx</c> XML layout, auto-mapped to live schema columns.
    /// </summary>
    public sealed class TemplateImportService
    {
        private readonly IDataSourceRegistry _registry;
        private readonly IVisionBlueprintExtractor? _visionExtractor;

        public TemplateImportService(IDataSourceRegistry registry, IVisionBlueprintExtractor? visionExtractor = null)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _visionExtractor = visionExtractor;
        }

        public async Task<TemplateImportResult> ImportSampleAsync(
            Stream fileStream,
            string fileName,
            string contentType = "application/octet-stream",
            string? targetDataSourceKey = null,
            string? targetTableName = null,
            string? saveRepxDirectory = null,
            CancellationToken ct = default)
        {
            var ext = Path.GetExtension(fileName).ToLowerInvariant();
            TemplateBlueprint bp = ext == ".xlsx"
                ? ExcelBlueprintParser.Parse(fileStream, fileName)
                : await PdfAndImageBlueprintParser.ParseAsync(fileStream, fileName, contentType, _visionExtractor, ct).ConfigureAwait(false);

            if (!string.IsNullOrWhiteSpace(targetDataSourceKey) &&
                !string.IsNullOrWhiteSpace(targetTableName) &&
                _registry.TryGet(targetDataSourceKey!, out _))
            {
                try
                {
                    var cols = await _registry.DiscoverColumnsAsync(targetDataSourceKey!, targetTableName!, ct).ConfigureAwait(false);
                    SchemaAutoMapper.AutoMap(bp, cols);
                }
                catch (Exception ex)
                {
                    bp.Warnings.Add($"Schema auto-mapping skipped: {ex.Message}");
                }
            }

            var draft = BuildDraftTemplate(bp);
            var payload = new UniversalReportPayload
            {
                ReportKey = draft.TemplateKey,
                TemplateKey = draft.TemplateKey,
                DisplayTitle = bp.Title,
                Template = draft
            };

            var doc = new UniversalDynamicReportDocument(payload, new UnifiedReportingConfig());
            using var repxMs = new MemoryStream();
            doc.SaveLayoutToXml(repxMs);
            var repxXml = System.Text.Encoding.UTF8.GetString(repxMs.ToArray());

            string? savedPath = null;
            if (!string.IsNullOrWhiteSpace(saveRepxDirectory))
            {
                if (!Directory.Exists(saveRepxDirectory!))
                    Directory.CreateDirectory(saveRepxDirectory!);
                savedPath = Path.Combine(saveRepxDirectory!, $"{draft.TemplateKey}.repx");
                File.WriteAllText(savedPath, repxXml);
            }

            return new TemplateImportResult
            {
                Blueprint = bp,
                DraftTemplate = draft,
                RepxXml = repxXml,
                SavedRepxPath = savedPath
            };
        }

        public static ReportTemplateModel BuildDraftTemplate(TemplateBlueprint bp)
        {
            var template = new ReportTemplateModel
            {
                TemplateKey = bp.SuggestedTemplateKey,
                Name = bp.Title,
                Status = "Draft",
                Revision = 1,
                PageSize = bp.PageSize,
                Orientation = bp.Orientation,
                RequireSignOff = bp.Signatures.Count > 0,
                ShowEmptySections = true
            };

            int sortOrder = 1;

            // Cover / Header section
            var coverSec = new ReportTemplateSectionModel
            {
                SectionKey = "Cover",
                Title = bp.Title,
                SectionType = "CoverPage",
                SortOrder = sortOrder++
            };
            int fOrder = 1;
            foreach (var hf in bp.HeaderFields)
            {
                var f = new ReportTemplateFieldModel
                {
                    TableSource = "BatchHeader",
                    SourceField = !string.IsNullOrWhiteSpace(hf.MappedColumn) ? hf.MappedColumn! : $"Const:{hf.SampleValue}",
                    Label = hf.Label,
                    Location = "Both",
                    SortOrder = fOrder++
                };
                coverSec.Fields.Add(f);
                template.Fields.Add(f);
            }
            template.Sections.Add(coverSec);

            // Data tables
            foreach (var bt in bp.Tables)
            {
                var sec = new ReportTemplateSectionModel
                {
                    SectionKey = bt.TableKey,
                    TableSource = bt.TableKey,
                    Title = bt.Title,
                    SectionType = "DataTable",
                    SortOrder = sortOrder++
                };
                int cOrder = 1;
                foreach (var col in bt.Columns)
                {
                    var field = new ReportTemplateFieldModel
                    {
                        TableSource = bt.TableKey,
                        SourceField = !string.IsNullOrWhiteSpace(col.MappedColumn) ? col.MappedColumn! : col.HeaderText,
                        Label = col.HeaderText,
                        Units = col.Units,
                        WidthPercentage = col.WidthWeight,
                        Alignment = col.Alignment,
                        DataType = col.DataType,
                        FormatString = col.FormatString,
                        AggregationType = col.AggregationType,
                        SortOrder = cOrder++
                    };
                    sec.Fields.Add(field);
                    template.Fields.Add(field);
                }
                template.Sections.Add(sec);
            }

            // Signatures
            if (bp.Signatures.Count > 0)
            {
                template.Sections.Add(new ReportTemplateSectionModel
                {
                    SectionKey = "Signatures",
                    Title = "ELECTRONIC SIGNATURES",
                    SectionType = "Signatures",
                    SortOrder = sortOrder++
                });

                foreach (var s in bp.Signatures)
                {
                    template.SignatureWorkflows.Add(new ReportSignatureWorkflowModel
                    {
                        StepNumber = s.StepNumber,
                        Caption = s.Caption,
                        RoleName = s.RoleName
                    });
                }
            }

            return template;
        }
    }
}
#endif
