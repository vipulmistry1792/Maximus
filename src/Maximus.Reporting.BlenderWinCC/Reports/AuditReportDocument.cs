using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using DevExpress.Utils;
using DevExpress.XtraPrinting;
using DevExpress.XtraReports.UI;
using Maximus.Reporting.BlenderWinCC.Configuration;
using Maximus.Reporting.BlenderWinCC.Data;
using static Maximus.Reporting.BlenderWinCC.Reports.ReportBuilderKit;

namespace Maximus.Reporting.BlenderWinCC.Reports
{
    /// <summary>
    /// The formatted, GMP-styled audit trail report over an operator-chosen window.
    /// </summary>
    public sealed class AuditReportDocument : XtraReport
    {
        private readonly ReportingOptions _opts;
        private readonly float _content;

        private XRTableCell? _hdrEquipmentName;
        private XRTableCell? _hdrFromDate;
        private XRTableCell? _hdrToDate;
        private XRTableCell? _hdrTotalRecords;
        private XRTableCell? _hdrPrintedBy;
        private XRTableCell? _hdrEquipmentId;
        private XRTableCell? _hdrMachineModel;
        private XRTableCell? _hdrSerialNumber;
        private XRTableCell? _hdrSystemName;

        private GroupHeaderBand? _tableHeader;
        private XRLabel? _emptyLabel;
        private ReportFooterBand? _emptyFooter;
        private PageFooterBand? _pageFooter;

        private static readonly float[] _defaultWeights = { 0.85f, 0.75f, 0.80f, 0.80f, 1.90f, 1.60f, 0.85f };
        private static readonly string[] _defaultHeaders = { "DATE", "TIME", "OLD VALUE", "NEW VALUE", "COMMENT / REASON", "TAGS / EVENT", "USER" };
        private static readonly string[] _defaultFields = { "DateText", "TimeText", "OldValue", "NewValue", "Message", "Tags", "UserName" };

        private float[] _weights = null!;
        private string[] _headers = null!;
        private string[] _fields = null!;
        private bool[] _centered = null!;

        public AuditReportDocument(ReportingOptions opts)
        {
            _opts = opts;

            var letter = opts != null && string.Equals(opts.PageSize, "Letter", StringComparison.OrdinalIgnoreCase);
            this.PaperKind = letter
                ? System.Drawing.Printing.PaperKind.Letter
                : System.Drawing.Printing.PaperKind.A4;
            Landscape = true;   // audit tables are wide — landscape reads better
            var t = opts?.Theme ?? new ReportingOptions.ThemeOptions();
            Margins = new System.Drawing.Printing.Margins(
                t.MarginLeft > 0 ? t.MarginLeft : 40,
                t.MarginRight > 0 ? t.MarginRight : 40,
                t.MarginTop > 0 ? t.MarginTop : 45,
                t.MarginBottom > 0 ? t.MarginBottom : 55);

            // Landscape usable width: swap the page dimension.
            var pageWidth = letter ? 1100f : 1169f;   // 11in / 11.69in in 1/100 inch
            _content = pageWidth - Margins.Left - Margins.Right;

            Font = ReportTheme.Body;
            RollPaper = false;
            DisplayName = "Audit Trail Report";
            VerticalContentSplitting = VerticalContentSplitting.Smart;

            BuildBands();
        }

        // ---------------------------------------------------------------- binding
        public void Bind(AuditReportModel model)
        {
            DataSource = new List<AuditReportModel> { model };
            DataMember = string.Empty;

            var fmt = !string.IsNullOrWhiteSpace(_opts?.DateTimeFormat) ? _opts.DateTimeFormat : "dd.MM.yyyy HH:mm:ss";
            var fromText = (model != null && model.FromLocal != DateTime.MinValue)
                ? model.FromLocal.ToString(fmt, System.Globalization.CultureInfo.InvariantCulture)
                : "—";
            var toText = (model != null && model.ToLocal != DateTime.MinValue)
                ? model.ToLocal.ToString(fmt, System.Globalization.CultureInfo.InvariantCulture)
                : "—";

            var printedBy = string.IsNullOrWhiteSpace(model?.PrintedBy)
                ? Environment.UserName
                : model!.PrintedBy;

            var rowCount = model?.Rows?.Count ?? 0;

            if (_hdrFromDate != null) _hdrFromDate.Text = fromText;
            if (_hdrToDate != null) _hdrToDate.Text = toText;
            if (_hdrTotalRecords != null) _hdrTotalRecords.Text = rowCount.ToString();
            if (_hdrPrintedBy != null) _hdrPrintedBy.Text = printedBy;
            if (_hdrEquipmentName != null) _hdrEquipmentName.Text = !string.IsNullOrWhiteSpace(_opts?.EquipmentName) ? _opts.EquipmentName : (_opts?.MachineModel ?? string.Empty);
            if (_hdrEquipmentId != null) _hdrEquipmentId.Text = _opts?.EquipmentId ?? string.Empty;
            if (_hdrMachineModel != null) _hdrMachineModel.Text = _opts?.MachineModel ?? string.Empty;
            if (_hdrSerialNumber != null) _hdrSerialNumber.Text = _opts?.SerialNumber ?? string.Empty;
            if (_hdrSystemName != null) _hdrSystemName.Text = !string.IsNullOrWhiteSpace(_opts?.SystemName) ? _opts.SystemName : (_opts != null ? _opts.EquipmentNameFor(null) : string.Empty);

            if (_emptyLabel != null) _emptyLabel.Visible = (rowCount == 0);
            if (_emptyFooter != null) _emptyFooter.Visible = (rowCount == 0);
            if (_opts != null && _opts.DraftWatermarkUntilApproved) ApplyDraftWatermark();

            var printTime = model != null
                ? model.PrintedOn.ToString(fmt, System.Globalization.CultureInfo.InvariantCulture)
                : DateTime.Now.ToString(fmt, System.Globalization.CultureInfo.InvariantCulture);

            if (_pageFooter != null)
            {
                var hcStamp = _opts?.HeaderColumns ?? new ReportingOptions.ReportHeaderOptions();
                foreach (XRControl control in _pageFooter.Controls)
                {
                    if (control is XRLabel lbl && Equals(lbl.Tag, "printstamp"))
                    {
                        lbl.Text = hcStamp.ShowPrintedBy
                            ? $"Printed On: {printTime}    Printed By: {printedBy}"
                            : $"Printed On: {printTime}";
                    }
                }
            }
        }

        // ---------------------------------------------------------------- bands
        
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

        private void BuildBands()
        {
            // Resolve column arrays from INI options (falls back to 7-column defaults)
            var entries = (_opts?.AuditColumns ?? new ReportingOptions.AuditColumnOptions()).GetActiveEntries();
            _headers = new string[entries.Count];
            _fields = new string[entries.Count];
            _weights = new float[entries.Count];
            _centered = new bool[entries.Count];
            for (int i = 0; i < entries.Count; i++)
            {
                _headers[i] = entries[i].Header;
                _fields[i] = entries[i].Field;
                _weights[i] = entries[i].Weight;
                _centered[i] = entries[i].Centered;
            }

            Bands.Clear();

            var topMargin = _opts?.Theme != null && _opts.Theme.MarginTop > 0 ? _opts.Theme.MarginTop : 45;
            Bands.Add(new TopMarginBand { HeightF = topMargin });

            Bands.Add(new DetailBand
            {
                HeightF = 0,
                Visible = false,
                KeepTogether = true
            });

            // Identity Header (Batch report style)
            Bands.Add(BuildPageHeader());

            // Detail Report
            var detailReport = new DetailReportBand
            {
                Name = "DetailReport_Audit",
                DataMember = "Rows",
                Level = 0
            };

            // Table Header
            _tableHeader = new GroupHeaderBand
            {
                HeightF = 40,
                RepeatEveryPage = true
            };

            _tableHeader.Controls.Add(
                Label(
                    "AUDIT TRAIL",
                    0,
                    6,
                    _content,
                    16,
                    ReportTheme.SectionHeading,
                    ReportTheme.Accent));

            var (headerTable, headerRow) =
                Row(
                    0,
                    24,
                    _content,
                    16,
                    _weights,
                    ReportTheme.ColumnHeader,
                    ReportTheme.White,
                    ReportTheme.Navy);

            int headerLimit = Math.Min(_headers.Length, headerRow.Cells.Count);
            for (int i = 0; i < headerLimit; i++)
            {
                SetCell(
                    headerRow.Cells[i],
                    _headers[i],
                    _centered[i]
                        ? DevExpress.XtraPrinting.TextAlignment.MiddleCenter
                        : DevExpress.XtraPrinting.TextAlignment.MiddleLeft);
            }

            _tableHeader.Controls.Add(headerTable);
            detailReport.Bands.Add(_tableHeader);

            // Detail rows
            var detail = new DetailBand
            {
                HeightF = 18
            };

            var (detailTable, detailRow) =
                Row(
                    0,
                    0,
                    _content,
                    18,
                    _weights,
                    ReportTheme.Body,
                    ReportTheme.Navy,
                    null,
                    DevExpress.XtraPrinting.BorderSide.All);

            int detailLimit = Math.Min(_fields.Length, detailRow.Cells.Count);
            for (int i = 0; i < detailLimit; i++)
            {
                detailRow.Cells[i].CanGrow = true;
                detailRow.Cells[i].Multiline = true;

                BindCell(
                    detailRow.Cells[i],
                    Text(_fields[i]),
                    _centered[i]
                        ? DevExpress.XtraPrinting.TextAlignment.MiddleCenter
                        : DevExpress.XtraPrinting.TextAlignment.MiddleLeft);
            }

            detail.Controls.Add(detailTable);
            detailReport.Bands.Add(detail);

            // Empty row indicator footer
            _emptyFooter = new ReportFooterBand { HeightF = 25, Visible = false };
            _emptyLabel = new XRLabel
            {
                Text = "No audit records found.",
                LocationF = new PointF(0, 4),
                SizeF = new SizeF(_content, 20),
                Font = ReportTheme.Body,
                ForeColor = ReportTheme.Slate,
                TextAlignment = DevExpress.XtraPrinting.TextAlignment.MiddleCenter,
                Visible = false
            };
            _emptyFooter.Controls.Add(_emptyLabel);
            detailReport.Bands.Add(_emptyFooter);

            Bands.Add(detailReport);

            // Footer
            Bands.Add(BuildReportFooter());

            _pageFooter = BuildPageFooter();
            Bands.Add(_pageFooter);

            var bottomMargin = _opts.Theme != null && _opts.Theme.MarginBottom > 0 ? _opts.Theme.MarginBottom : 55;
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

            ReportLogo.AddLeftRightHeaderLogos(band, _opts, _content, 4f, logoWidth, logoHeight, out var hasLeft, out var hasRight);

            var leftOffset = hasLeft ? logoWidth + 8f : 0f;
            var rightOffset = hasRight ? logoWidth + 8f : 0f;
            var centerWidth = Math.Max(180f, _content - leftOffset - rightOffset);

            // Report title
            band.Controls.Add(Label(
                "AUDIT TRAIL REPORT",
                leftOffset,
                5,
                centerWidth,
                24,
                ReportTheme.PageTitle,
                ReportTheme.Navy,
                null,
                TextAlignmentEx.MiddleCenter));

            // Company/Site Name
            var companyText = !string.IsNullOrWhiteSpace(_opts.CompanyName) ? _opts.CompanyName : (_opts.SiteName ?? string.Empty);
            band.Controls.Add(Label(
                companyText,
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

                float capWidth = 135f;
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

            var hc = _opts?.HeaderColumns ?? new ReportingOptions.ReportHeaderOptions();
            var leftMeta = new List<(string Caption, Action<XRTableCell> Assign)>();
            if (hc.ShowEquipmentName) leftMeta.Add(("Equipment Name :", c => _hdrEquipmentName = c));
            if (hc.ShowEquipmentId) leftMeta.Add(("Equipment ID :", c => _hdrEquipmentId = c));
            leftMeta.Add(("Total Records :", c => _hdrTotalRecords = c));

            var rightMeta = new List<(string Caption, Action<XRTableCell> Assign)>();
            if (hc.ShowStartTime) rightMeta.Add(("From Date & Time :", c => _hdrFromDate = c));
            if (hc.ShowEndTime) rightMeta.Add(("To Date & Time :", c => _hdrToDate = c));
            if (hc.ShowPrintedBy) rightMeta.Add(("Printed By :", c => _hdrPrintedBy = c));

            int metaRowCount = Math.Max(leftMeta.Count, rightMeta.Count);
            for (int r = 0; r < metaRowCount; r++)
            {
                var lCap = r < leftMeta.Count ? leftMeta[r].Caption : string.Empty;
                var rCap = r < rightMeta.Count ? rightMeta[r].Caption : string.Empty;
                table.Rows.Add(AddRow(lCap, out var lVal, rCap, out var rVal));
                if (r < leftMeta.Count) leftMeta[r].Assign(lVal);
                if (r < rightMeta.Count) rightMeta[r].Assign(rVal);
            }

            table.EndInit();

            float tableHeight = table.Rows.Count * 21f;
            table.SizeF = new SizeF(_content, tableHeight);
            band.HeightF = dividerY + 10f + tableHeight + 10f;

            band.Controls.Add(table);

            return band;
        }

        private ReportFooterBand BuildReportFooter()
        {
            var band = new ReportFooterBand { HeightF = 96 };
            band.Controls.Add(Rule(0, 8, _content, ReportTheme.Line, 1f));
            band.Controls.Add(Label("REVIEW", 0, 14, _content, 16,
                ReportTheme.SectionHeading, ReportTheme.Accent));

            float colW = _content / 3f;
            AddSignatureBlock(band, "Reviewed By", 0, 40, colW - 12);
            AddSignatureBlock(band, "Approved By", colW, 40, colW - 12);
            return band;
        }

        private void AddSignatureBlock(Band band, string role, float x, float y, float w)
        {
            band.Controls.Add(Label(role, x, y, w, 12, ReportTheme.ColumnHeader, ReportTheme.Slate));
            band.Controls.Add(Rule(x, y + 30, w * 0.6f, ReportTheme.Navy, 1f));
            band.Controls.Add(Label("Name", x, y + 32, w * 0.6f, 12, ReportTheme.Footer, ReportTheme.Slate));
            band.Controls.Add(Rule(x + w * 0.65f, y + 30, w * 0.35f, ReportTheme.Navy, 1f));
            band.Controls.Add(Label("Signature / Date", x + w * 0.65f, y + 32, w * 0.35f, 12,
                ReportTheme.Footer, ReportTheme.Slate));
        }

        private PageFooterBand BuildPageFooter()
        {
            var band = new PageFooterBand { HeightF = 34 };
            band.Controls.Add(Rule(0, 2, _content, ReportTheme.Line, 1f));

            band.Controls.Add(new XRLabel
            {
                Tag = "printstamp",
                Text = string.Empty,
                LocationF = new PointF(0, 20),
                SizeF = new SizeF(_content * 0.6f, 12),
                Font = ReportTheme.Footer,
                ForeColor = ReportTheme.Slate,
            });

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

            band.Controls.Add(new XRLabel
            {
                Text = "Audit Trail Report",
                LocationF = new PointF(_content * 0.5f, 8),
                SizeF = new SizeF(_content * 0.5f, 12),
                Font = ReportTheme.Footer,
                ForeColor = ReportTheme.Slate,
                TextAlignment = DevExpress.XtraPrinting.TextAlignment.MiddleRight,
            });
            return band;
        }
    }
}
