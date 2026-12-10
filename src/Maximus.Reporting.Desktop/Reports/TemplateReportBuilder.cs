using System.Drawing;
using System.Drawing.Printing;
using DevExpress.XtraPrinting;
using DevExpress.XtraReports.UI;
using Maximus.Core.Abstractions;
using Maximus.Reporting.Desktop.Configuration;
using static Maximus.Reporting.Desktop.Reports.ReportBuilderKit;

namespace Maximus.Reporting.Desktop.Reports;

/// <summary>
/// Bridges the platform's database-driven "Custom Report Designer" into DevExpress.
/// Given a RenderedReport (already resolved by IReportTemplateService.RenderAsync — the
/// zero-recompilation engine that reflects field add/reorder/relabel/reformat changes),
/// it emits a static XtraReport that mirrors the configured sections/fields. Because the
/// values are pre-resolved as DisplayValue strings, no data binding is required; the
/// document is preview/print/export/design-ready like any other report.
/// </summary>
public static class TemplateReportBuilder
{
    
    public static XtraReport Build(RenderedReport rendered, ReportingOptions opts)
    {
        var letter = string.Equals(rendered.RecipeType, "Letter", StringComparison.OrdinalIgnoreCase)
                     || opts.PageSize.Equals("Letter", StringComparison.OrdinalIgnoreCase);

        var report = new XtraReport
        {
            //PaperKind = letter ? PaperKind.Letter : PaperKind.A4,
            // PaperKind = (DevExpress.Drawing.Printing.DXPaperKind)(letter ? PaperKind.Letter : PaperKind.A4),
            PaperKind = letter
                        ? global::System.Drawing.Printing.PaperKind.Letter
                        : global::System.Drawing.Printing.PaperKind.A4,
            Landscape = false,
            Margins = new Margins(40, 40, 45, 55),
            Font = ReportTheme.Body,
            DisplayName = $"{rendered.RecipeType} Batch Report ({rendered.TemplateName})",
        };

        var pageWidth = letter ? 850f : 827f;
        var content = pageWidth - report.Margins.Left - report.Margins.Right;

        report.Bands.Add(new TopMarginBand { HeightF = 20 });
        report.Bands.Add(BuildHeader(rendered, opts, content));
        report.Bands.Add(BuildBody(rendered, content));
        report.Bands.Add(BuildPageFooter(rendered, content));
        report.Bands.Add(new BottomMarginBand { HeightF = 20 });

        return report;
    }

    private static ReportHeaderBand BuildHeader(RenderedReport r, ReportingOptions opts, float content)
    {
        var band = new ReportHeaderBand { HeightF = 96 };
        band.Controls.Add(Label(opts.CompanyName, 0, 0, content, 20, ReportTheme.Title, ReportTheme.Navy));
        band.Controls.Add(Label(opts.SiteName, 0, 22, content, 16, ReportTheme.Subtitle, ReportTheme.Slate));
        band.Controls.Add(Label($"Template: {r.TemplateName}  (rev {r.Revision})", 0, 38, content, 14,
            ReportTheme.Footer, ReportTheme.Slate));

        band.Controls.Add(Label($"{r.RecipeType.ToUpperInvariant()} BATCH REPORT", 0, 58, content, 22,
            ReportTheme.SectionHeading, ReportTheme.White, ReportTheme.Navy, TextAlignmentEx.MiddleLeft));
        band.Controls.Add(Label(r.BatchId, 0, 58, content - 6, 22,
            ReportTheme.BodyBold, ReportTheme.White, null, TextAlignmentEx.MiddleRight));
        band.Controls.Add(Rule(0, 84, content, ReportTheme.Accent, 2f));
        return band;
    }

    private static DetailBand BuildBody(RenderedReport r, float content)
    {
        // A report with no DataSource prints the detail exactly once; we stack all
        // sections vertically and let the band split across pages as needed.
        var band = new DetailBand { CanGrow = true };

        float y = 6f;

        if (!r.Found)
        {
            band.Controls.Add(Label(
                $"No data found for batch '{r.BatchId}'.", 0, y, content, 18,
                ReportTheme.BodyBold, ReportTheme.Alarm));
            band.HeightF = 30;
            return band;
        }

        const float headingH = 20f;
        const float rowH = 15f;
        float labelW = content * 0.18f;
        float valW = content * 0.32f;

        foreach (var section in r.Sections)
        {
            band.Controls.Add(Label(section.Section.ToUpperInvariant(), 0, y, content, 16,
                ReportTheme.SectionHeading, ReportTheme.Accent));
            band.Controls.Add(Rule(0, y + headingH - 3, content, ReportTheme.Line, 1f));
            y += headingH;

            // Order fields by their configured Column then original order; lay out two per row.
            var fields = section.Fields.OrderBy(f => f.Column).ToList();
            for (var i = 0; i < fields.Count; i += 2)
            {
                AddPair(band, fields[i], 0, y, labelW, valW);
                if (i + 1 < fields.Count)
                    AddPair(band, fields[i + 1], labelW + valW, y, labelW, valW);
                y += rowH;
            }
            y += 8f;
        }

        band.HeightF = y + 6f;
        return band;
    }

    private static void AddPair(DetailBand band, RenderedReportField f, float x, float y, float labelW, float valW)
    {
        var label = string.IsNullOrWhiteSpace(f.Units) ? f.Label : $"{f.Label} ({f.Units})";
        band.Controls.Add(Label(label, x, y, labelW, 15, ReportTheme.ColumnHeader, ReportTheme.Slate,
            ReportTheme.HeaderFill, TextAlignmentEx.MiddleLeft, BorderSide.All));
        band.Controls.Add(Label(string.IsNullOrEmpty(f.DisplayValue) ? "\u2014" : f.DisplayValue,
            x + labelW, y, valW, 15, ReportTheme.Body, ReportTheme.Navy, null,
            TextAlignmentEx.MiddleLeft, BorderSide.All));
    }

    private static PageFooterBand BuildPageFooter(RenderedReport r, float content)
    {
        var band = new PageFooterBand { HeightF = 30 };
        band.Controls.Add(Rule(0, 2, content, ReportTheme.Line, 1f));
        //band.Controls.Add(Label(
        //    $"CONTROLLED DOCUMENT \u2014 {r.RecipeType} report from template {r.TemplateKey} rev {r.Revision}. " +
        //    $"Printed {DateTime.Now:dd-MMM-yyyy HH:mm:ss} by {_host.UserName}.",
        //    0, 8, content * 0.75f, 12, ReportTheme.Footer, ReportTheme.Slate));
        band.Controls.Add(new XRPageInfo
        {
            PageInfo = DevExpress.XtraPrinting.PageInfo.NumberOfTotal,
            Format = "Page {0} of {1}",
            LocationF = new PointF(content * 0.75f, 8),
            SizeF = new SizeF(content * 0.25f, 12),
            Font = ReportTheme.Footer,
            ForeColor = ReportTheme.Slate,
            TextAlignment = DevExpress.XtraPrinting.TextAlignment.MiddleRight,
        });
        return band;
    }
}
