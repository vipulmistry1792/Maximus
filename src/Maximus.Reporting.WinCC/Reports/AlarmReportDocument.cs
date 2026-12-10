using System;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using DevExpress.XtraPrinting;
using DevExpress.XtraReports.UI;
using Maximus.Reporting.WinCC.Configuration;
using Maximus.Reporting.WinCC.Data;
using static Maximus.Reporting.WinCC.Reports.ReportBuilderKit;

namespace Maximus.Reporting.WinCC.Reports
{
    /// <summary>
    /// The standalone alarm report reachable from the <b>Alarms</b> ribbon page: the same
    /// "Batch Alarms" table the batch report prints, but over an operator-chosen window
    /// (optionally narrowed to one batch) rather than a single batch's lifetime.
    /// </summary>
    public sealed class AlarmReportDocument : XtraReport
    {
        private readonly ReportingOptions _opts;
        private readonly float _content;

        private XRTableCell? _hdrFromDate;
        private XRTableCell? _hdrToDate;
        private XRTableCell? _hdrTotalAlarms;
        private XRTableCell? _hdrPrintedBy;
        private XRTableCell? _hdrBatchNumber;
        private XRTableCell? _hdrLotNo;
        private XRTableCell? _hdrEquipmentId;
        private XRTableCell? _hdrMachineModel;
        private XRTableCell? _hdrSerialNumber;

        private XRLabel? _printStamp;
        private DetailReportBand? _rowsBand;

        public AlarmReportDocument(ReportingOptions opts)
        {
            _opts = opts;

            var letter = opts != null && string.Equals(opts.PageSize, "Letter", StringComparison.OrdinalIgnoreCase);
            PaperKind = letter ? System.Drawing.Printing.PaperKind.Letter : System.Drawing.Printing.PaperKind.A4;
            Landscape = false;
            var t = opts?.Theme ?? new ReportingOptions.ThemeOptions();
            Margins = new Margins(
                t.MarginLeft > 0 ? t.MarginLeft : 40,
                t.MarginRight > 0 ? t.MarginRight : 40,
                t.MarginTop > 0 ? t.MarginTop : 40,
                t.MarginBottom > 0 ? t.MarginBottom : 40);
            var pageWidth = letter ? 850f : 827f;
            _content = pageWidth - Margins.Left - Margins.Right;

            Font = ReportTheme.Body;
            RollPaper = false;
            DisplayName = "Alarm Report";
            VerticalContentSplitting = VerticalContentSplitting.Smart;

            BuildBands();
        }

        public void Bind(BatchReportDataSet ds, AlarmReportModel model)
        {
            DataSource = ds;
            DataMember = BatchReportDataSet.Tbl.BatchHeader;

            if (_rowsBand != null)
            {
                _rowsBand.DataSource = ds;
                _rowsBand.DataMember = BatchReportDataSet.Tbl.Alarms;
            }

            var fmt = !string.IsNullOrWhiteSpace(_opts?.DateTimeFormat) ? _opts.DateTimeFormat : "dd.MM.yyyy HH:mm:ss";
            var fromText = (model != null && model.FromLocal != DateTime.MinValue)
                ? model.FromLocal.ToString(fmt, System.Globalization.CultureInfo.InvariantCulture)
                : "—";
            var toText = (model != null && model.ToLocal != DateTime.MinValue)
                ? model.ToLocal.ToString(fmt, System.Globalization.CultureInfo.InvariantCulture)
                : "—";

            var rowCount = ds?.RealRowCount(BatchReportDataSet.Tbl.Alarms) ?? (model?.Rows?.Count ?? 0);

            var printedBy = string.IsNullOrWhiteSpace(model?.PrintedBy)
                ? Environment.UserName
                : model!.PrintedBy;

            if (_hdrFromDate != null) _hdrFromDate.Text = fromText;
            if (_hdrToDate != null) _hdrToDate.Text = toText;
            if (_hdrTotalAlarms != null) _hdrTotalAlarms.Text = rowCount.ToString();
            if (_hdrPrintedBy != null) _hdrPrintedBy.Text = printedBy;
            if (_hdrBatchNumber != null) _hdrBatchNumber.Text = !string.IsNullOrWhiteSpace(model?.BatchId) ? model.BatchId : "All";
            if (_hdrLotNo != null) _hdrLotNo.Text = !string.IsNullOrWhiteSpace(model?.Lotno) ? model.Lotno : "—";
            if (_hdrEquipmentId != null) _hdrEquipmentId.Text = _opts?.EquipmentId ?? string.Empty;
            if (_hdrMachineModel != null) _hdrMachineModel.Text = _opts?.MachineModel ?? string.Empty;
            if (_hdrSerialNumber != null) _hdrSerialNumber.Text = _opts?.SerialNumber ?? string.Empty;

            if (_opts != null && _opts.DraftWatermarkUntilApproved) ApplyDraftWatermark();

            var printTime = model != null
                ? model.PrintedOn.ToString(fmt, System.Globalization.CultureInfo.InvariantCulture)
                : DateTime.Now.ToString(fmt, System.Globalization.CultureInfo.InvariantCulture);

            if (_printStamp != null)
            {
                _printStamp.Text = $"Printed On: {printTime}    Printed By: {printedBy}    Total Alarms: {rowCount}";
            }
        }

        private void BuildBands()
        {
            Bands.Clear();

            var topMargin = _opts.Theme != null && _opts.Theme.MarginTop > 0 ? _opts.Theme.MarginTop : 40;
            Bands.Add(new TopMarginBand { HeightF = topMargin });

            // Identity Header (Batch report style)
            Bands.Add(BuildPageHeader());

            // DevExpress requires a top-level DetailBand even when a DetailReportBand does the work
            Bands.Add(new DetailBand { HeightF = 0f, Visible = false });

            // Alarms table detail report
            _rowsBand = BuildRowsBand();
            Bands.Add(_rowsBand);

            // Review & Signatures
            Bands.Add(BuildReviewFooter());

            // Page Footer
            Bands.Add(BuildPageFooter());

            // Bottom Margin
            var bottomMargin = _opts.Theme != null && _opts.Theme.MarginBottom > 0 ? _opts.Theme.MarginBottom : 40;
            Bands.Add(new BottomMarginBand { HeightF = bottomMargin });
        }

        private PageHeaderBand BuildPageHeader()
        {
            var showLogo = _opts.ShowLogoInPageHeader;
            var logoWidth = showLogo ? (_opts.LogoHeaderWidth <= 0 ? 110f : _opts.LogoHeaderWidth) : 0f;
            var logoHeight = showLogo ? (_opts.LogoHeaderHeight <= 0 ? 45f : _opts.LogoHeaderHeight) : 0f;

            var dividerY = Math.Max(logoHeight + 10f, 55f);

            var band = new PageHeaderBand
            {
                PrintOn = PrintOnPages.AllPages,
                Name = "IdentityHeader"
            };

            bool hasLeft = false;
            bool hasRight = false;

            if (showLogo)
            {
                var leftPath = !string.IsNullOrWhiteSpace(_opts.LeftLogoPath) ? _opts.LeftLogoPath : _opts.LogoPath;
                if (Logo(leftPath, 0, 5, logoWidth, logoHeight) is { } leftLogo)
                {
                    band.Controls.Add(leftLogo);
                    hasLeft = true;
                }

                if (Logo(_opts.RightLogoPath, _content - logoWidth, 5, logoWidth, logoHeight) is { } rightLogo)
                {
                    band.Controls.Add(rightLogo);
                    hasRight = true;
                }
            }

            var leftOffset = hasLeft ? logoWidth : 0f;
            var rightOffset = hasRight ? logoWidth : 0f;
            var centerWidth = _content - leftOffset - rightOffset;

            // Report title
            band.Controls.Add(Label(
                "ALARM REPORT",
                leftOffset,
                5,
                centerWidth,
                24,
                ReportTheme.PageTitle,
                ReportTheme.Navy,
                null,
                TextAlignmentEx.MiddleCenter));

            // Company/Site Name
            band.Controls.Add(Label(
                _opts.SiteName ?? string.Empty,
                leftOffset,
                30,
                centerWidth,
                16,
                ReportTheme.BodyBold,
                ReportTheme.Slate,
                null,
                TextAlignmentEx.MiddleCenter));

            band.Controls.Add(Rule(
                0,
                dividerY,
                _content,
                ReportTheme.Navy,
                1f));

            XRTable table = new XRTable
            {
                LocationF = new PointF(0, dividerY + 10f),
                Borders = BorderSide.All,
                BorderColor = ReportTheme.Line,
                BorderWidth = 1
            };

            table.BeginInit();

            XRTableRow AddRow(
                string leftCaption,
                out XRTableCell leftValue,
                string rightCaption,
                out XRTableCell rightValue)
            {
                var row = new XRTableRow();

                float capWidth = 110f;
                float valWidth = Math.Max(50f, (_content - (capWidth * 2f)) / 2f);

                row.Cells.Add(new XRTableCell
                {
                    Text = leftCaption,
                    WidthF = capWidth,
                    Weight = capWidth / _content,
                    Font = ReportTheme.ColumnHeader,
                    BackColor = string.IsNullOrWhiteSpace(leftCaption) ? Color.White : Color.FromArgb(240, 240, 240)
                });

                leftValue = new XRTableCell
                {
                    Font = ReportTheme.Body,
                    WidthF = valWidth,
                    Weight = valWidth / _content
                };
                row.Cells.Add(leftValue);

                row.Cells.Add(new XRTableCell
                {
                    Text = rightCaption,
                    WidthF = capWidth,
                    Weight = capWidth / _content,
                    Font = ReportTheme.ColumnHeader,
                    BackColor = string.IsNullOrWhiteSpace(rightCaption) ? Color.White : Color.FromArgb(240, 240, 240)
                });

                rightValue = new XRTableCell
                {
                    Font = ReportTheme.Body,
                    WidthF = valWidth,
                    Weight = valWidth / _content
                };
                row.Cells.Add(rightValue);

                return row;
            }

            table.Rows.Add(AddRow("From Date", out _hdrFromDate,
                                  "To Date", out _hdrToDate));
            table.Rows.Add(AddRow("Total Alarms", out _hdrTotalAlarms,
                                  "Printed By", out _hdrPrintedBy));

            table.EndInit();

            float tableHeight = table.Rows.Count * 21f;
            table.SizeF = new SizeF(_content, tableHeight);
            band.HeightF = dividerY + 10f + tableHeight + 10f;

            band.Controls.Add(table);

            return band;
        }

        private static XRPictureBox? Logo(string? path, float x, float y, float w, float h)
        {
            if (string.IsNullOrWhiteSpace(path))
                return null;

            string resolved = path;
            if (!File.Exists(resolved))
            {
                var baseDir = AppDomain.CurrentDomain.BaseDirectory;
                var candidate = Path.Combine(baseDir, path);
                if (File.Exists(candidate))
                    resolved = candidate;
                else
                    return null;
            }

            return new XRPictureBox
            {
                ImageUrl = resolved,
                Sizing = DevExpress.XtraPrinting.ImageSizeMode.ZoomImage,
                LocationF = new PointF(x, y),
                SizeF = new SizeF(w, h)
            };
        }

        private DetailReportBand BuildRowsBand()
        {
            var drb = new DetailReportBand
            {
                Level = 0,
                Name = "DetailReport_Alarms"
            };

            // Column arrays driven by [AlarmReport] INI section
            var colOpts = _opts?.AlarmReportColumns;
            string[] headers = colOpts != null
                ? colOpts.GetHeaders()
                : new[] { "Sr", "Date", "Time", "Type", "Status", "Message", "Source" };
            float[] weights = colOpts != null
                ? colOpts.GetWeights()
                : new[] { 0.45f, 1.20f, 1.00f, 0.90f, 0.70f, 4.60f, 1.15f };
            string[] fields = colOpts != null
                ? colOpts.GetFields()
                : new[] { "Sr", "Date", "Time", "Type", "Status", "MessageText", "Source" };

            if (headers.Length == 0)
            {
                headers = new[] { "Sr", "Date", "Message" };
                weights = new[] { 0.4f, 1.0f, 4.0f };
                fields = new[] { "Sr", "Date", "MessageText" };
            }

            // ===========================
            // Group Header (Repeats on each page)
            // ===========================
            var gh = new GroupHeaderBand
            {
                HeightF = 24,
                RepeatEveryPage = true
            };

            var (headerTable, headerRow) = Row(
                0,
                0,
                _content,
                24,
                weights,
                ReportTheme.ColumnHeader,
                ReportTheme.White,
                ReportTheme.Navy,
                BorderSide.All);

            for (int i = 0; i < headers.Length; i++)
            {
                var field = i < fields.Length ? fields[i] : headers[i];
                var isCenter = string.Equals(field, "Sr", StringComparison.OrdinalIgnoreCase) ||
                               string.Equals(field, "Status", StringComparison.OrdinalIgnoreCase) ||
                               string.Equals(field, "Type", StringComparison.OrdinalIgnoreCase) ||
                               string.Equals(field, "Date", StringComparison.OrdinalIgnoreCase) ||
                               string.Equals(field, "Time", StringComparison.OrdinalIgnoreCase);

                var cell = headerRow.Cells[i];
                cell.Text = headers[i];
                cell.TextAlignment = isCenter ? TextAlignment.MiddleCenter : TextAlignment.MiddleLeft;
                cell.Font = ReportTheme.ColumnHeader;
                cell.BackColor = ReportTheme.Navy;
                cell.ForeColor = Color.White;
                cell.Borders = BorderSide.All;
                cell.BorderColor = ReportTheme.Line;
                cell.Padding = new PaddingInfo(4, 4, 2, 2);
                cell.CanGrow = false;
                cell.Multiline = false;
            }

            gh.Controls.Add(headerTable);
            drb.Bands.Add(gh);

            // ===========================
            // Detail Rows
            // ===========================
            var detail = new DetailBand { HeightF = 18 };
            var (detailTable, detailRow) = Row(
                0,
                0,
                _content,
                18,
                weights,
                ReportTheme.Body,
                ReportTheme.Navy,
                null,
                BorderSide.All);

            for (int i = 0; i < fields.Length; i++)
            {
                var field = fields[i];
                var cell = detailRow.Cells[i];

                var isCenter = string.Equals(field, "Sr", StringComparison.OrdinalIgnoreCase) ||
                               string.Equals(field, "Status", StringComparison.OrdinalIgnoreCase) ||
                               string.Equals(field, "Type", StringComparison.OrdinalIgnoreCase) ||
                               string.Equals(field, "Date", StringComparison.OrdinalIgnoreCase) ||
                               string.Equals(field, "Time", StringComparison.OrdinalIgnoreCase);

                BindCell(cell, Text(field), isCenter ? TextAlignment.MiddleCenter : TextAlignment.MiddleLeft);
                cell.Borders = BorderSide.All;
                cell.BorderColor = ReportTheme.Line;

                if (string.Equals(field, "MessageText", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(field, "Message", StringComparison.OrdinalIgnoreCase))
                {
                    cell.CanGrow = true;
                    cell.Multiline = true;
                    cell.Padding = new PaddingInfo(4, 4, 2, 2);
                }
                else
                {
                    cell.CanGrow = false;
                    cell.Multiline = false;
                }
            }

            detail.Controls.Add(detailTable);

            // Empty data message
            var empty = new XRLabel
            {
                Text = _opts.NoDataText,
                BoundsF = new RectangleF(0, 0, _content, 22),
                Borders = BorderSide.All,
                BorderColor = ReportTheme.Line,
                Font = ReportTheme.EmptyNotice,
                TextAlignment = TextAlignment.MiddleCenter,
                BackColor = Color.White
            };
            empty.ExpressionBindings.Add(new ExpressionBinding(
                "BeforePrint",
                "Visible",
                $"[{BatchReportDataSet.Col.IsPlaceholder}]"));
            detail.Controls.Add(empty);

            drb.Bands.Add(detail);

            // ===========================
            // Group Footer (Legend)
            // ===========================
            var alarmFooter = new GroupFooterBand { HeightF = 28 };
            var legendText =
                "C \u2013 Come in,  G \u2013 Went Out,  QS \u2013 Acknowledged,  " +
                "CG \u2013 Come in and went Out,  " +
                "Acknowledge System \u2013 will come when Previous CG alarm is not acknowledged by user.";
            var legendLbl = Label(legendText, 0, 4, _content, 20,
                ReportTheme.Footer, ReportTheme.Slate);
            legendLbl.Multiline = true;
            legendLbl.CanGrow = true;
            legendLbl.Borders = BorderSide.All;
            legendLbl.BorderColor = ReportTheme.Line;
            alarmFooter.Controls.Add(legendLbl);
            drb.Bands.Add(alarmFooter);

            return drb;
        }

        private ReportFooterBand BuildReviewFooter()
        {
            var band = new ReportFooterBand { HeightF = 96 };
            band.Controls.Add(Rule(0, 8, _content, ReportTheme.Line, 1f));
            band.Controls.Add(Label("REVIEW", 0, 14, _content, 16,
                ReportTheme.SectionHeading, ReportTheme.Accent));

            var colW = _content / 3f;
            Signature("Reviewed By", 0, 40, colW - 12);
            Signature("Approved By", colW, 40, colW - 12);
            return band;

            void Signature(string role, float x, float y, float w)
            {
                band.Controls.Add(Label(role, x, y, w, 12, ReportTheme.ColumnHeader, ReportTheme.Slate));
                band.Controls.Add(Rule(x, y + 30, w * 0.6f, ReportTheme.Navy, 1f));
                band.Controls.Add(Label("Name", x, y + 32, w * 0.6f, 12, ReportTheme.Footer, ReportTheme.Slate));
                band.Controls.Add(Rule(x + w * 0.65f, y + 30, w * 0.35f, ReportTheme.Navy, 1f));
                band.Controls.Add(Label("Signature / Date", x + w * 0.65f, y + 32, w * 0.35f, 12,
                    ReportTheme.Footer, ReportTheme.Slate));
            }
        }

        private PageFooterBand BuildPageFooter()
        {
            var band = new PageFooterBand { HeightF = 34 };
            band.Controls.Add(Rule(0, 2, _content, ReportTheme.Line, 1f));
            band.Controls.Add(Label("Alarm Report", _content * 0.5f, 8, _content * 0.5f, 12,
                ReportTheme.Footer, ReportTheme.Slate, null, TextAlignmentEx.MiddleRight));

            _printStamp = Label(string.Empty, 0, 20, _content * 0.6f, 12,
                ReportTheme.Footer, ReportTheme.Slate);
            band.Controls.Add(_printStamp);

            band.Controls.Add(new XRPageInfo
            {
                PageInfo = DevExpress.XtraPrinting.PageInfo.NumberOfTotal,
                Format = "Page {0} of {1}",
                LocationF = new PointF(_content * 0.6f, 20),
                SizeF = new SizeF(_content * 0.4f, 12),
                Font = ReportTheme.Footer,
                ForeColor = ReportTheme.Slate,
                TextAlignment = DevExpress.XtraPrinting.TextAlignment.MiddleRight,
            });
            return band;
        }

        private void ApplyDraftWatermark()
        {
            if (Watermark == null) return;
            Watermark.Text = _opts?.WatermarkText ?? "DRAFT - NOT APPROVED";
            Watermark.Font = new Font(ReportTheme.FontFamily ?? "Segoe UI", 54f, FontStyle.Bold);
            Watermark.ForeColor = Color.FromArgb(235, 235, 235);
            Watermark.TextTransparency = 235;
            Watermark.TextDirection = DevExpress.XtraPrinting.Drawing.DirectionMode.BackwardDiagonal;
            Watermark.ShowBehind = true;
            Watermark.PageRange = "1-9999";
        }
    }
}
