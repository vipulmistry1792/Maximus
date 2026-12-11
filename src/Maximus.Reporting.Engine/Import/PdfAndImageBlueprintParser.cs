#if !NETFRAMEWORK
using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Maximus.Reporting.Engine.Import
{
    /// <summary>
    /// Parses PDF and raster image (.jpg/.png) sample formats into a <see cref="TemplateBlueprint"/>.
    /// Delegates to an optional configured <see cref="IVisionBlueprintExtractor"/> (Vision AI) when present,
    /// with a deterministic offline fallback extracting printable text blocks / metadata for air-gapped sites.
    /// </summary>
    public static class PdfAndImageBlueprintParser
    {
        private static readonly Regex PdfLiteralTextRegex = new(@"\(([^()\\]{2,120})\)\s*Tj", RegexOptions.Compiled);
        private static readonly Regex SafeKeyRegex = new(@"[^A-Z0-9_-]", RegexOptions.Compiled);

        public static async Task<TemplateBlueprint> ParseAsync(
            Stream stream,
            string fileName,
            string contentType,
            IVisionBlueprintExtractor? visionExtractor = null,
            CancellationToken ct = default)
        {
            using var ms = new MemoryStream();
            await stream.CopyToAsync(ms, ct).ConfigureAwait(false);
            ms.Position = 0;

            if (visionExtractor != null)
            {
                var aiBlueprint = await visionExtractor.ExtractAsync(ms, fileName, contentType, ct).ConfigureAwait(false);
                if (aiBlueprint != null)
                    return aiBlueprint;
                ms.Position = 0;
            }

            var ext = Path.GetExtension(fileName).ToLowerInvariant();
            var key = SafeKeyRegex.Replace(Path.GetFileNameWithoutExtension(fileName).ToUpperInvariant(), "-");

            var bp = new TemplateBlueprint
            {
                SourceFileName = fileName,
                SourceKind = ext == ".pdf" ? "Pdf" : "Image",
                SuggestedTemplateKey = string.IsNullOrWhiteSpace(key) ? "IMPORTED-FORM" : key,
                Title = Path.GetFileNameWithoutExtension(fileName).Replace('_', ' ').ToUpperInvariant()
            };

            if (ext == ".pdf")
            {
                var rawAscii = Encoding.Latin1.GetString(ms.ToArray());
                var table = new BlueprintTable { TableKey = "DataLog", Title = "EXTRACTED FIELDS" };
                int added = 0;
                foreach (Match m in PdfLiteralTextRegex.Matches(rawAscii))
                {
                    var text = m.Groups[1].Value.Trim();
                    if (text.Length < 2 || added >= 16) continue;

                    if (text.Contains(":"))
                    {
                        var idx = text.IndexOf(':');
                        var lbl = text.Substring(0, idx).Trim();
                        var val = text.Substring(idx + 1).Trim();
                        if (lbl.Length > 0)
                        {
                            bp.HeaderFields.Add(new BlueprintHeaderField { Label = lbl, SampleValue = val });
                            added++;
                        }
                    }
                    else
                    {
                        table.Columns.Add(new BlueprintColumn { HeaderText = text });
                        added++;
                    }
                }

                if (table.Columns.Count > 0) bp.Tables.Add(table);
                if (added == 0)
                    bp.Warnings.Add("Scanned or compressed PDF detected; configure a Vision AI provider or map columns manually in Step 2.");
            }
            else
            {
                // Starter scaffold for JPG/PNG when running offline without an AI Vision endpoint
                bp.Tables.Add(new BlueprintTable
                {
                    TableKey = "DataLog",
                    Title = "PROCESS DATA",
                    Columns =
                    {
                        new BlueprintColumn { HeaderText = "Timestamp", DataType = "DateTime" },
                        new BlueprintColumn { HeaderText = "Parameter 1", DataType = "Number", Alignment = "Right" },
                        new BlueprintColumn { HeaderText = "Parameter 2", DataType = "Number", Alignment = "Right" }
                    }
                });
                bp.Signatures.Add(new BlueprintSignatureRole { StepNumber = 1, Caption = "Checked By:", RoleName = "Supervisor" });
                bp.Signatures.Add(new BlueprintSignatureRole { StepNumber = 2, Caption = "Approved By:", RoleName = "QAManager" });
                bp.Warnings.Add("Image imported in offline scaffold mode. Configure Vision AI or map columns in Step 2.");
            }

            return bp;
        }
    }
}
#endif
