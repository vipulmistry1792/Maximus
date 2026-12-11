using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Linq;
using DevExpress.Utils;
using DevExpress.XtraCharts;
using DevExpress.XtraPrinting;
using DevExpress.XtraPrinting.BarCode;
using DevExpress.XtraReports.UI;
using Maximus.Reporting.Engine.Configuration;
using Maximus.Reporting.Engine.Data;
using Maximus.Reporting.Engine.Models;

namespace Maximus.Reporting.Engine.Reports
{
    /// <summary>
    /// Universal, 100% metadata-driven DevExpress <see cref="XtraReport"/> renderer shared across
    /// WinCC (net48), Desktop (net8), and Web (net8). Renders Batch BMRs, Logbooks, Energy Reports,
    /// Alarms, Audit Trails, and custom customer layouts with zero customer-specific C# code.
    /// </summary>
    public sealed class UniversalDynamicReportDocument : XtraReport
    {
        private readonly UniversalReportPayload _payload = new();
        private readonly UnifiedReportingConfig _config = new();
        private readonly ReportTemplateModel _template = new();
        private readonly ResolvedReportTheme _theme = new();
        private readonly float _contentWidth;

        /// <summary>Parameterless constructor required by DevExpress .repx XML deserialization.</summary>
        public UniversalDynamicReportDocument()
        {
            _contentWidth = 747f;
        }

        public UniversalDynamicReportDocument(
            UniversalReportPayload payload,
            UnifiedReportingConfig? config = null,
            ReportThemeOptions? themeOptions = null)
        {
            _payload = payload ?? throw new ArgumentNullException(nameof(payload));
            _config = config ?? new UnifiedReportingConfig();
            _template = payload.Template ?? BuildDefaultTemplate(payload);
            _theme = new ResolvedReportTheme(themeOptions);

            var pageSize = !string.IsNullOrWhiteSpace(_template.PageSize) ? _template.PageSize : _config.PageSize;
            var orientation = !string.IsNullOrWhiteSpace(_template.Orientation) ? _template.Orientation : _config.Orientation;

            PaperKind = pageSize.ToUpperInvariant() switch
            {
                "LETTER" => PaperKind.Letter,
                "A3" => PaperKind.A3,
                _ => PaperKind.A4
            };
            Landscape = string.Equals(orientation, "Landscape", StringComparison.OrdinalIgnoreCase);

            var to = _theme.Options;
            Margins = new Margins(to.MarginLeft, to.MarginRight, to.MarginTop, to.MarginBottom);

            float rawPageWidth = PaperKind switch
            {
                PaperKind.Letter => Landscape ? 1100f : 850f,
                PaperKind.A3 => Landscape ? 1654f : 1169f,
                _ => Landscape ? 1169f : 827f
            };
            _contentWidth = rawPageWidth - Margins.Left - Margins.Right;

            DisplayName = string.IsNullOrWhiteSpace(_payload.BatchId)
                ? _payload.DisplayTitle
                : $"{_payload.DisplayTitle} - {_payload.BatchId}";

            if (!_payload.IsApproved && _template.RequireSignOff)
            {
                Watermark.Text = "DRAFT";
                Watermark.Font = new Font(_theme.FontFamily, 64f, FontStyle.Bold);
                Watermark.ForeColor = Color.FromArgb(38, _theme.Alarm.R, _theme.Alarm.G, _theme.Alarm.B);
                Watermark.ShowBehind = true;
            }

            BuildDocument();
        }

        private void BuildDocument()
        {
            Bands.Add(BuildPageHeader());
            Bands.Add(new DetailBand { HeightF = 0f, Visible = false });

            var sections = _template.Sections.Where(s => s.Visible).OrderBy(s => s.SortOrder).ToList();
            if (sections.Count == 0)
                sections = InferSectionsFromPayload();

            foreach (var sec in sections)
            {
                var st = (sec.SectionType ?? string.Empty).Trim().ToUpperInvariant();
                switch (st)
                {
                    case "COVERPAGE":
                    case "COVER":
                        Bands.Add(BuildCoverBand(sec));
                        break;
                    case "KEYVALUEGRID":
                    case "HEADERIDENTITY":
                    case "SUMMARYGRID":
                        Bands.Add(BuildKeyValueGridBand(sec));
                        break;
                    case "TRENDCHARTS":
                    case "CHARTS":
                        if (BuildTrendChartsBand(sec) is { } chartBand)
                            Bands.Add(chartBand);
                        break;
                    case "SIGNATURES":
                        if (BuildSignaturesBand(sec) is { } sigBand)
                            Bands.Add(sigBand);
                        break;
                    case "GROUPTABLE":
                        if (BuildGroupTableBand(sec) is { } grpBand)
                            Bands.Add(grpBand);
                        break;
                    default:
                        if (BuildDataTableBand(sec) is { } tblBand)
                            Bands.Add(tblBand);
                        break;
                }
            }

            Bands.Add(BuildPageFooter());
        }

        private PageHeaderBand BuildPageHeader()
        {
            var band = new PageHeaderBand { HeightF = 44f };
            var company = _payload.SiteConfiguration?.CompanyName ?? _config.CompanyName;
            var site = _payload.SiteConfiguration?.SiteName ?? _config.SiteName;
            var title = TokenResolver.Resolve(_payload.DisplayTitle, _payload, _config);

            band.Controls.Add(new XRLabel
            {
                Text = string.IsNullOrWhiteSpace(site) ? company : $"{company}  |  {site}",
                BoundsF = new RectangleF(0, 0, _contentWidth * 0.65f, 18f),
                Font = _theme.BodyBoldFont,
                ForeColor = _theme.Primary
            });

            band.Controls.Add(new XRLabel
            {
                Text = title,
                BoundsF = new RectangleF(_contentWidth * 0.65f, 0, _contentWidth * 0.35f, 18f),
                Font = _theme.ColumnHeaderFont,
                ForeColor = _theme.Accent,
                TextAlignment = TextAlignment.MiddleRight
            });

            var pageHeaderFields = _template.Fields
                .Where(f => f.Visible && (f.Location.Equals("PageHeader", StringComparison.OrdinalIgnoreCase) ||
                                          f.Location.Equals("Both", StringComparison.OrdinalIgnoreCase)))
                .OrderBy(f => f.SortOrder)
                .ToList();

            var subtitle = pageHeaderFields.Count > 0
                ? string.Join("   |   ", pageHeaderFields.Select(f =>
                    $"{f.Label}: {TokenResolver.FormatValue(TokenResolver.ResolveFieldOrToken(f.SourceField, _payload, _config), f.FormatString, _config.DateTimeFormat)}"))
                : BuildDefaultHeaderStrip();

            band.Controls.Add(new XRLabel
            {
                Text = subtitle,
                BoundsF = new RectangleF(0, 20f, _contentWidth, 16f),
                Font = _theme.FooterFont,
                ForeColor = _theme.Muted
            });

            band.Controls.Add(new XRLine
            {
                BoundsF = new RectangleF(0, 38f, _contentWidth, 2f),
                ForeColor = _theme.Accent
            });

            return band;
        }

        private ReportHeaderBand BuildCoverBand(ReportTemplateSectionModel sec)
        {
            var band = new ReportHeaderBand
            {
                HeightF = 340f,
                PageBreak = PageBreak.AfterBand
            };

            float y = 12f;
            var logoPath = _payload.SiteConfiguration?.LogoPath;
            if (!string.IsNullOrWhiteSpace(logoPath) && File.Exists(logoPath))
            {
                band.Controls.Add(new XRPictureBox
                {
                    ImageUrl = logoPath,
                    Sizing = ImageSizeMode.ZoomImage,
                    BoundsF = new RectangleF(0, y, 160f, 52f)
                });
            }

            band.Controls.Add(new XRLabel
            {
                Text = TokenResolver.Resolve(_payload.SiteConfiguration?.CompanyName ?? _config.CompanyName, _payload, _config),
                BoundsF = new RectangleF(170f, y, _contentWidth - 260f, 26f),
                Font = _theme.SectionHeadingFont,
                ForeColor = _theme.Muted,
                TextAlignment = TextAlignment.MiddleCenter
            });

            band.Controls.Add(new XRLabel
            {
                Text = TokenResolver.Resolve(string.IsNullOrWhiteSpace(sec.Title) ? _payload.DisplayTitle : sec.Title, _payload, _config),
                BoundsF = new RectangleF(0, y + 60f, _contentWidth, 36f),
                Font = _theme.CoverTitleFont,
                ForeColor = _theme.Primary,
                TextAlignment = TextAlignment.MiddleCenter
            });

            // QR Code with report identity & revision
            var qr = new XRBarCode
            {
                Symbology = new QRCodeGenerator(),
                Text = $"{_payload.ReportKey}|{_payload.BatchId}|Rev{_template.Revision}",
                ShowText = false,
                AutoModule = true,
                BoundsF = new RectangleF(_contentWidth - 74f, y, 70f, 70f)
            };
            band.Controls.Add(qr);

            y += 110f;

            var coverFields = sec.Fields.Count > 0
                ? sec.Fields.Where(f => f.Visible).OrderBy(f => f.SortOrder).ToList()
                : _template.Fields
                    .Where(f => f.Visible && (f.Location.Equals("Cover", StringComparison.OrdinalIgnoreCase) ||
                                              f.Location.Equals("Both", StringComparison.OrdinalIgnoreCase)))
                    .OrderBy(f => f.SortOrder)
                    .ToList();

            if (coverFields.Count == 0)
                coverFields = InferHeaderFieldsFromPayload();

            var table = CreateKeyValueTable(coverFields, columnsPerRow: 2, y);
            band.Controls.Add(table);
            band.HeightF = table.BoundsF.Bottom + 20f;
            return band;
        }

        private DetailReportBand BuildKeyValueGridBand(ReportTemplateSectionModel sec)
        {
            var dr = new DetailReportBand();
            var detail = new DetailBand { CanGrow = true };
            if (sec.PageBreakBefore) detail.PageBreak = PageBreak.BeforeBand;

            float y = AddSectionBanner(detail, sec.Title, 6f);

            int colsPerRow = 2;
            if (!string.IsNullOrWhiteSpace(sec.SectionConfigJson))
            {
                var cfg = JsonHelper.DeserializeObject(sec.SectionConfigJson!);
                if (cfg != null && cfg.TryGetValue("ColumnsPerRow", out var cpr) && int.TryParse(cpr?.ToString(), out var n) && n is >= 1 and <= 4)
                    colsPerRow = n;
            }

            var fields = sec.Fields.Where(f => f.Visible).OrderBy(f => f.SortOrder).ToList();
            if (fields.Count == 0)
                fields = InferHeaderFieldsFromPayload();

            var tbl = CreateKeyValueTable(fields, colsPerRow, y);
            detail.Controls.Add(tbl);
            detail.HeightF = tbl.BoundsF.Bottom + 10f;
            dr.Bands.Add(detail);
            return dr;
        }

        private DetailReportBand? BuildDataTableBand(ReportTemplateSectionModel sec)
        {
            var sourceKey = string.IsNullOrWhiteSpace(sec.TableSource) ? sec.SectionKey : sec.TableSource;
            _payload.DynamicTables.TryGetValue(sourceKey, out var table);

            if ((table == null || table.Rows.Count == 0) && !sec.ShowIfEmpty && !_template.ShowEmptySections)
                return null;

            var dr = new DetailReportBand();
            var detail = new DetailBand { CanGrow = true };
            if (sec.PageBreakBefore) detail.PageBreak = PageBreak.BeforeBand;

            float y = AddSectionBanner(detail, sec.Title, 6f);

            var fields = ResolveTableFields(sec, table);
            if (fields.Count == 0 || table == null || CountRealRows(table) == 0)
            {
                detail.Controls.Add(new XRLabel
                {
                    Text = "No data available",
                    BoundsF = new RectangleF(0, y, _contentWidth, 22f),
                    Font = _theme.BodyFont,
                    ForeColor = _theme.Muted,
                    Borders = BorderSide.All,
                    BorderColor = _theme.Line,
                    Padding = new PaddingInfo(6, 6, 2, 2)
                });
                detail.HeightF = y + 30f;
                dr.Bands.Add(detail);
                return dr;
            }

            var xrTable = RenderDataTableControl(table, fields, y, includeSummaryRow: true);
            detail.Controls.Add(xrTable);

            if (!string.IsNullOrWhiteSpace(sec.SectionConfigJson))
            {
                var cfg = JsonHelper.DeserializeObject(sec.SectionConfigJson!);
                if (cfg != null && cfg.TryGetValue("LegendText", out var legend) && legend != null)
                {
                    detail.Controls.Add(new XRLabel
                    {
                        Text = legend.ToString(),
                        BoundsF = new RectangleF(0, xrTable.BoundsF.Bottom + 4f, _contentWidth, 16f),
                        Font = _theme.FooterFont,
                        ForeColor = _theme.Muted
                    });
                    detail.HeightF = xrTable.BoundsF.Bottom + 24f;
                    dr.Bands.Add(detail);
                    return dr;
                }
            }

            detail.HeightF = xrTable.BoundsF.Bottom + 10f;
            dr.Bands.Add(detail);
            return dr;
        }

        private DetailReportBand? BuildGroupTableBand(ReportTemplateSectionModel sec)
        {
            var sourceKey = string.IsNullOrWhiteSpace(sec.TableSource) ? sec.SectionKey : sec.TableSource;
            if (!_payload.DynamicTables.TryGetValue(sourceKey, out var table) || CountRealRows(table) == 0)
                return BuildDataTableBand(sec);

            string? groupField = null;
            if (!string.IsNullOrWhiteSpace(sec.SectionConfigJson))
            {
                var cfg = JsonHelper.DeserializeObject(sec.SectionConfigJson!);
                if (cfg != null && cfg.TryGetValue("GroupBy", out var gf))
                    groupField = gf?.ToString();
            }

            if (string.IsNullOrWhiteSpace(groupField) || !table.Columns.Contains(groupField!))
                return BuildDataTableBand(sec);

            var dr = new DetailReportBand();
            var detail = new DetailBand { CanGrow = true };
            if (sec.PageBreakBefore) detail.PageBreak = PageBreak.BeforeBand;

            float y = AddSectionBanner(detail, sec.Title, 6f);
            var fields = ResolveTableFields(sec, table);

            var groups = table.Rows.Cast<DataRow>()
                .Where(r => !FormulaAndRuleEvaluator.IsPlaceholderRow(r))
                .GroupBy(r => r[groupField!] == DBNull.Value ? "(Blank)" : r[groupField!]?.ToString() ?? "(Blank)");

            foreach (var grp in groups)
            {
                detail.Controls.Add(new XRLabel
                {
                    Text = $"{groupField}: {grp.Key}",
                    BoundsF = new RectangleF(0, y, _contentWidth, 18f),
                    Font = _theme.BodyBoldFont,
                    ForeColor = _theme.Primary,
                    BackColor = _theme.HeaderFill,
                    Padding = new PaddingInfo(6, 4, 2, 2),
                    Borders = BorderSide.All,
                    BorderColor = _theme.Line
                });
                y += 18f;

                var chunk = table.Clone();
                foreach (var r in grp) chunk.ImportRow(r);

                var xrTbl = RenderDataTableControl(chunk, fields, y, includeSummaryRow: true);
                detail.Controls.Add(xrTbl);
                y = xrTbl.BoundsF.Bottom + 8f;
            }

            detail.HeightF = y + 6f;
            dr.Bands.Add(detail);
            return dr;
        }

        private DetailReportBand? BuildTrendChartsBand(ReportTemplateSectionModel sec)
        {
            var charts = sec.Charts.Count > 0 ? sec.Charts : _template.Charts;
            var visibleCharts = charts.Where(c => c.Visible).OrderBy(c => c.SortOrder).ToList();
            if (visibleCharts.Count == 0) return null;

            var dr = new DetailReportBand();
            var detail = new DetailBand { CanGrow = true };
            if (sec.PageBreakBefore) detail.PageBreak = PageBreak.BeforeBand;

            float y = AddSectionBanner(detail, sec.Title, 6f);

            foreach (var chartDef in visibleCharts)
            {
                var tblKey = !string.IsNullOrWhiteSpace(chartDef.TableSource)
                    ? chartDef.TableSource!
                    : (!string.IsNullOrWhiteSpace(sec.TableSource) ? sec.TableSource : "DataLog");

                if (!_payload.DynamicTables.TryGetValue(tblKey, out var table) || CountRealRows(table) == 0)
                    continue;

                var xrChart = new XRChart
                {
                    BoundsF = new RectangleF(0, y, _contentWidth, Math.Max(220f, Math.Min(chartDef.Height, 480f))),
                    BorderColor = _theme.Line,
                    Borders = BorderSide.All
                };
                xrChart.Titles.Add(new ChartTitle { Text = chartDef.Title, Font = _theme.BodyBoldFont });

                var argCol = ResolveArgumentColumn(chartDef, table);
                bool hasSecondary = chartDef.Series.Any(s => s.UseSecondaryAxis);

                foreach (var sDef in chartDef.Series.OrderBy(s => s.SortOrder))
                {
                    if (!table.Columns.Contains(sDef.SourceTag)) continue;

                    var viewType = sDef.SeriesType.ToUpperInvariant() switch
                    {
                        "BAR" => ViewType.Bar,
                        "STACKEDBAR" => ViewType.StackedBar,
                        "AREA" => ViewType.Area,
                        "PIE" => ViewType.Pie,
                        _ => ViewType.Line
                    };

                    var series = new Series(string.IsNullOrWhiteSpace(sDef.Title) ? sDef.SourceTag : sDef.Title, viewType);
                    foreach (DataRow row in table.Rows)
                    {
                        if (FormulaAndRuleEvaluator.IsPlaceholderRow(row)) continue;
                        if (!FormulaAndRuleEvaluator.TryToDouble(row[sDef.SourceTag], out var val)) continue;
                        var arg = argCol != null ? (row[argCol]?.ToString() ?? string.Empty) : series.Points.Count.ToString();
                        series.Points.Add(new SeriesPoint(arg, val));
                    }

                    if (series.View is PieSeriesViewBase)
                    {
                        // Pie uses auto palette
                    }
                    else
                    {
                        series.View.Color = ResolvedReportTheme.ParseHex(sDef.ColorHex, _theme.Accent);
                        if (series.View is LineSeriesView lv)
                            lv.LineStyle.Thickness = Math.Max(1, sDef.LineWidth);
                    }

                    xrChart.Series.Add(series);

                    if (xrChart.Diagram is XYDiagram diag)
                    {
                        if (sDef.UseSecondaryAxis && hasSecondary)
                        {
                            if (diag.SecondaryAxesY.Count == 0)
                                diag.SecondaryAxesY.Add(new SecondaryAxisY("SecondaryY") { Title = { Text = chartDef.SecondaryAxisTitle ?? "", Visibility = DefaultBoolean.True } });
                            ((XYDiagramSeriesViewBase)series.View).AxisY = diag.SecondaryAxesY[0];
                        }
                        if (sDef.HighLimit.HasValue)
                            diag.AxisY.ConstantLines.Add(new ConstantLine($"High {sDef.HighLimit.Value}", sDef.HighLimit.Value) { Color = _theme.Alarm });
                        if (sDef.LowLimit.HasValue)
                            diag.AxisY.ConstantLines.Add(new ConstantLine($"Low {sDef.LowLimit.Value}", sDef.LowLimit.Value) { Color = _theme.Alarm });
                    }
                }

                if (xrChart.Diagram is XYDiagram xy && !string.IsNullOrWhiteSpace(chartDef.PrimaryAxisTitle))
                {
                    xy.AxisY.Title.Text = chartDef.PrimaryAxisTitle;
                    xy.AxisY.Title.Visibility = DefaultBoolean.True;
                }

                detail.Controls.Add(xrChart);
                y = xrChart.BoundsF.Bottom + 12f;
            }

            detail.HeightF = y + 8f;
            dr.Bands.Add(detail);
            return dr;
        }

        private ReportFooterBand? BuildSignaturesBand(ReportTemplateSectionModel sec)
        {
            var workflows = _template.SignatureWorkflows.Where(w => w.IsActive).OrderBy(w => w.StepNumber).ToList();
            if (workflows.Count == 0)
            {
                workflows.Add(new ReportSignatureWorkflowModel { StepNumber = 1, Caption = "Checked By:", DefaultMeaning = "Review & Verification", TargetUserColumn = "Checked_By", TargetDateColumn = "Checked_By_Date" });
                workflows.Add(new ReportSignatureWorkflowModel { StepNumber = 2, Caption = "Approved By:", DefaultMeaning = "QA Release", TargetUserColumn = "Approved_By", TargetDateColumn = "Approved_By_Date" });
            }

            var band = new ReportFooterBand { HeightF = 80f, KeepTogether = true };
            float y = AddSectionBanner(band, string.IsNullOrWhiteSpace(sec.Title) ? "ELECTRONIC SIGNATURES (21 CFR PART 11)" : sec.Title, 6f);

            var tbl = new XRTable
            {
                BoundsF = new RectangleF(0, y, _contentWidth, 24f),
                Borders = BorderSide.All,
                BorderColor = _theme.Line,
                Font = _theme.BodyFont
            };
            tbl.BeginInit();

            var hdr = new XRTableRow { HeightF = 20f };
            hdr.Cells.Add(HeaderCell("Role / Stage", _contentWidth * 0.25f));
            hdr.Cells.Add(HeaderCell("User", _contentWidth * 0.22f));
            hdr.Cells.Add(HeaderCell("Date / Time", _contentWidth * 0.23f));
            hdr.Cells.Add(HeaderCell("Regulatory Meaning", _contentWidth * 0.30f));
            tbl.Rows.Add(hdr);

            foreach (var wf in workflows)
            {
                var user = TokenResolver.ResolveFieldOrToken(wf.TargetUserColumn, _payload, _config)?.ToString();
                var date = TokenResolver.ResolveFieldOrToken(wf.TargetDateColumn, _payload, _config)?.ToString();

                var r = new XRTableRow { HeightF = 20f };
                r.Cells.Add(BodyCell(wf.Caption, _contentWidth * 0.25f, TextAlignment.MiddleLeft, false));
                r.Cells.Add(BodyCell(string.IsNullOrWhiteSpace(user) ? "Pending" : user!, _contentWidth * 0.22f, TextAlignment.MiddleLeft, false));
                r.Cells.Add(BodyCell(date ?? string.Empty, _contentWidth * 0.23f, TextAlignment.MiddleLeft, false));
                r.Cells.Add(BodyCell(wf.DefaultMeaning, _contentWidth * 0.30f, TextAlignment.MiddleLeft, false));
                tbl.Rows.Add(r);
            }

            tbl.EndInit();
            band.Controls.Add(tbl);
            band.HeightF = tbl.BoundsF.Bottom + 10f;
            return band;
        }

        private PageFooterBand BuildPageFooter()
        {
            var band = new PageFooterBand { HeightF = 28f };
            band.Controls.Add(new XRLine { BoundsF = new RectangleF(0, 2f, _contentWidth, 1f), ForeColor = _theme.Line });

            var footerLeft = !string.IsNullOrWhiteSpace(_payload.SiteConfiguration?.FooterText)
                ? _payload.SiteConfiguration!.FooterText!
                : (!string.IsNullOrWhiteSpace(_config.FooterText) ? _config.FooterText : "Controlled GMP Document — Generated by Maximus");

            band.Controls.Add(new XRLabel
            {
                Text = $"{footerLeft}  |  Printed By: {_payload.PrintedBy ?? Environment.UserName}",
                BoundsF = new RectangleF(0, 6f, _contentWidth * 0.75f, 18f),
                Font = _theme.FooterFont,
                ForeColor = _theme.Muted
            });

            band.Controls.Add(new XRPageInfo
            {
                PageInfo = PageInfo.NumberOfTotal,
                TextFormatString = "Page {0} of {1}",
                BoundsF = new RectangleF(_contentWidth * 0.75f, 6f, _contentWidth * 0.25f, 18f),
                Font = _theme.FooterFont,
                ForeColor = _theme.Muted,
                TextAlignment = TextAlignment.MiddleRight
            });

            return band;
        }

        private XRTable CreateKeyValueTable(IReadOnlyList<ReportTemplateFieldModel> fields, int columnsPerRow, float startY)
        {
            var tbl = new XRTable
            {
                BoundsF = new RectangleF(0, startY, _contentWidth, 20f),
                Borders = BorderSide.All,
                BorderColor = _theme.Line
            };
            tbl.BeginInit();

            float pairW = _contentWidth / columnsPerRow;
            float labelW = pairW * 0.42f;
            float valW = pairW * 0.58f;

            for (int i = 0; i < fields.Count; i += columnsPerRow)
            {
                var row = new XRTableRow { HeightF = 20f };
                for (int c = 0; c < columnsPerRow; c++)
                {
                    if (i + c < fields.Count)
                    {
                        var f = fields[i + c];
                        var lbl = string.IsNullOrWhiteSpace(f.Units) ? f.Label : $"{f.Label} ({f.Units})";
                        var raw = TokenResolver.ResolveFieldOrToken(f.SourceField, _payload, _config);
                        var txt = TokenResolver.FormatValue(raw, f.FormatString, _config.DateTimeFormat);

                        row.Cells.Add(new XRTableCell
                        {
                            Text = lbl,
                            WidthF = labelW,
                            Font = _theme.ColumnHeaderFont,
                            BackColor = _theme.HeaderFill,
                            ForeColor = _theme.Primary,
                            Padding = new PaddingInfo(5, 4, 2, 2),
                            TextAlignment = TextAlignment.MiddleLeft
                        });
                        row.Cells.Add(new XRTableCell
                        {
                            Text = txt,
                            WidthF = valW,
                            Font = _theme.BodyFont,
                            ForeColor = _theme.Primary,
                            Padding = new PaddingInfo(5, 4, 2, 2),
                            TextAlignment = TextAlignment.MiddleLeft
                        });
                    }
                    else
                    {
                        row.Cells.Add(new XRTableCell { WidthF = labelW, BackColor = _theme.HeaderFill });
                        row.Cells.Add(new XRTableCell { WidthF = valW });
                    }
                }
                tbl.Rows.Add(row);
            }

            tbl.EndInit();
            return tbl;
        }

        private XRTable RenderDataTableControl(
            DataTable table,
            IReadOnlyList<ReportTemplateFieldModel> fields,
            float startY,
            bool includeSummaryRow)
        {
            var tbl = new XRTable
            {
                BoundsF = new RectangleF(0, startY, _contentWidth, 20f),
                Borders = BorderSide.All,
                BorderColor = _theme.Line
            };
            tbl.BeginInit();

            float totalWeight = Math.Max(1f, fields.Sum(f => f.WidthPercentage > 0 ? f.WidthPercentage : 100f));
            var widths = fields.Select(f => _contentWidth * ((f.WidthPercentage > 0 ? f.WidthPercentage : 100f) / totalWeight)).ToArray();

            // Header row
            var hdrRow = new XRTableRow { HeightF = 22f };
            for (int i = 0; i < fields.Count; i++)
            {
                var f = fields[i];
                var caption = string.IsNullOrWhiteSpace(f.Units) ? f.Label : $"{f.Label} ({f.Units})";
                hdrRow.Cells.Add(HeaderCell(caption, widths[i]));
            }
            tbl.Rows.Add(hdrRow);

            // Data rows
            int visualIdx = 0;
            foreach (DataRow dr in table.Rows)
            {
                if (FormulaAndRuleEvaluator.IsPlaceholderRow(dr)) continue;
                bool zebra = visualIdx++ % 2 == 1;
                var row = new XRTableRow { HeightF = 18f };

                for (int i = 0; i < fields.Count; i++)
                {
                    var f = fields[i];
                    object? raw = table.Columns.Contains(f.SourceField) ? dr[f.SourceField] : null;
                    var text = TokenResolver.FormatValue(raw, f.FormatString, _config.DateTimeFormat);
                    bool outOfSpec = FormulaAndRuleEvaluator.IsOutOfSpec(raw, f.OutOfSpecRule);

                    var cell = BodyCell(text, widths[i], MapAlignment(f.Alignment), zebra);
                    if (outOfSpec)
                    {
                        cell.ForeColor = _theme.Alarm;
                        cell.BackColor = _theme.WarningFill;
                        cell.Font = _theme.BodyBoldFont;
                    }
                    row.Cells.Add(cell);
                }
                tbl.Rows.Add(row);
            }

            // Optional Summary Footer Row
            if (includeSummaryRow && fields.Any(f => !string.IsNullOrWhiteSpace(f.AggregationType) &&
                                                     !f.AggregationType.Equals("None", StringComparison.OrdinalIgnoreCase)))
            {
                var sumRow = new XRTableRow { HeightF = 20f };
                for (int i = 0; i < fields.Count; i++)
                {
                    var f = fields[i];
                    var aggText = FormulaAndRuleEvaluator.ComputeAggregationText(table, f.SourceField, f.AggregationType, f.FormatString);
                    var display = string.IsNullOrEmpty(aggText)
                        ? (i == 0 ? "Summary" : string.Empty)
                        : $"{f.AggregationType}: {aggText}";

                    sumRow.Cells.Add(new XRTableCell
                    {
                        Text = display,
                        WidthF = widths[i],
                        Font = _theme.BodyBoldFont,
                        BackColor = _theme.HeaderFill,
                        ForeColor = _theme.Primary,
                        TextAlignment = MapAlignment(f.Alignment),
                        Padding = new PaddingInfo(4, 4, 2, 2)
                    });
                }
                tbl.Rows.Add(sumRow);
            }

            tbl.EndInit();
            return tbl;
        }

        private float AddSectionBanner(Band band, string title, float y)
        {
            band.Controls.Add(new XRLabel
            {
                Text = TokenResolver.Resolve(title, _payload, _config).ToUpperInvariant(),
                BoundsF = new RectangleF(0, y, _contentWidth, 22f),
                Font = _theme.SectionHeadingFont,
                ForeColor = _theme.White,
                BackColor = _theme.Primary,
                Padding = new PaddingInfo(8, 4, 2, 2),
                TextAlignment = TextAlignment.MiddleLeft
            });
            return y + 25f;
        }

        private XRTableCell HeaderCell(string text, float width) => new()
        {
            Text = text,
            WidthF = width,
            Font = _theme.ColumnHeaderFont,
            BackColor = _theme.HeaderFill,
            ForeColor = _theme.Primary,
            TextAlignment = TextAlignment.MiddleLeft,
            Padding = new PaddingInfo(4, 4, 2, 2)
        };

        private XRTableCell BodyCell(string text, float width, TextAlignment align, bool zebra) => new()
        {
            Text = text,
            WidthF = width,
            Font = _theme.BodyFont,
            BackColor = zebra ? _theme.ZebraRow : Color.Transparent,
            ForeColor = _theme.Primary,
            TextAlignment = align,
            Padding = new PaddingInfo(4, 4, 2, 2)
        };

        private static TextAlignment MapAlignment(string? alignment) =>
            (alignment ?? "Left").ToUpperInvariant() switch
            {
                "RIGHT" => TextAlignment.MiddleRight,
                "CENTER" => TextAlignment.MiddleCenter,
                _ => TextAlignment.MiddleLeft
            };

        private static List<ReportTemplateFieldModel> ResolveTableFields(ReportTemplateSectionModel sec, DataTable? table)
        {
            var configured = sec.Fields.Where(f => f.Visible).OrderBy(f => f.SortOrder).ToList();
            if (configured.Count > 0 || table == null) return configured;

            var inferred = new List<ReportTemplateFieldModel>();
            int idx = 1;
            foreach (DataColumn col in table.Columns)
            {
                if (col.ColumnName.Equals(UniversalDataSetBuilder.PlaceholderColumnName, StringComparison.OrdinalIgnoreCase))
                    continue;
                inferred.Add(new ReportTemplateFieldModel
                {
                    SourceField = col.ColumnName,
                    Label = col.ColumnName,
                    SortOrder = idx++,
                    WidthPercentage = 100f,
                    Alignment = col.DataType == typeof(int) || col.DataType == typeof(double) || col.DataType == typeof(decimal) ? "Right" : "Left"
                });
            }
            return inferred;
        }

        private List<ReportTemplateFieldModel> InferHeaderFieldsFromPayload()
        {
            var list = new List<ReportTemplateFieldModel>();
            if (!string.IsNullOrWhiteSpace(_payload.BatchId))
                list.Add(new ReportTemplateFieldModel { SourceField = "BatchId", Label = "Batch ID", SortOrder = 1 });
            if (!string.IsNullOrWhiteSpace(_payload.LotNo))
                list.Add(new ReportTemplateFieldModel { SourceField = "LotNo", Label = "Lot No", SortOrder = 2 });
            if (!string.IsNullOrWhiteSpace(_payload.Machine))
                list.Add(new ReportTemplateFieldModel { SourceField = "Machine", Label = "Machine", SortOrder = 3 });
            foreach (var kv in _payload.Raw.Take(8))
            {
                if (list.Any(f => f.SourceField.Equals(kv.Key, StringComparison.OrdinalIgnoreCase))) continue;
                list.Add(new ReportTemplateFieldModel { SourceField = kv.Key, Label = kv.Key, SortOrder = list.Count + 1 });
            }
            return list;
        }

        private List<ReportTemplateSectionModel> InferSectionsFromPayload()
        {
            var list = new List<ReportTemplateSectionModel>
            {
                new() { SectionKey = "Cover", Title = _payload.DisplayTitle, SectionType = "CoverPage", SortOrder = 1 }
            };
            int order = 2;
            foreach (var kv in _payload.DynamicTables)
            {
                if (kv.Key.Equals(UniversalDataSetBuilder.HeaderTableName, StringComparison.OrdinalIgnoreCase)) continue;
                list.Add(new ReportTemplateSectionModel
                {
                    SectionKey = kv.Key,
                    TableSource = kv.Key,
                    Title = kv.Key,
                    SectionType = "DataTable",
                    SortOrder = order++
                });
            }
            list.Add(new ReportTemplateSectionModel { SectionKey = "Signatures", Title = "Electronic Signatures", SectionType = "Signatures", SortOrder = order });
            return list;
        }

        private static ReportTemplateModel BuildDefaultTemplate(UniversalReportPayload payload) =>
            new()
            {
                TemplateKey = string.IsNullOrWhiteSpace(payload.TemplateKey) ? payload.ReportKey : payload.TemplateKey,
                Name = payload.DisplayTitle,
                RequireSignOff = false,
                ShowEmptySections = true
            };

        private string BuildDefaultHeaderStrip()
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(_payload.BatchId)) parts.Add($"Batch: {_payload.BatchId}");
            if (!string.IsNullOrWhiteSpace(_payload.LotNo)) parts.Add($"Lot: {_payload.LotNo}");
            if (!string.IsNullOrWhiteSpace(_payload.Machine)) parts.Add($"Machine: {_payload.Machine}");
            return string.Join("   |   ", parts);
        }

        private static int CountRealRows(DataTable table)
        {
            int count = 0;
            foreach (DataRow r in table.Rows)
                if (!FormulaAndRuleEvaluator.IsPlaceholderRow(r)) count++;
            return count;
        }

        private static string? ResolveArgumentColumn(ReportTemplateChartModel chart, DataTable table)
        {
            if (!string.IsNullOrWhiteSpace(chart.ArgumentField) && table.Columns.Contains(chart.ArgumentField!))
                return chart.ArgumentField;
            foreach (var candidate in new[] { "Time", "SampleTimeUtc", "Timestamp", "Date", "ShiftCode", "StageName", "MeterCode" })
                if (table.Columns.Contains(candidate)) return candidate;
            return table.Columns.Count > 0 ? table.Columns[0].ColumnName : null;
        }
    }
}
