using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Printing;
using System.Globalization;
using System.Linq;
using Maximus.Reporting.BlenderWinCC.Configuration;
using Maximus.Reporting.BlenderWinCC.Data;
using DevExpress.Utils;
using DevExpress.XtraCharts;
using DevExpress.XtraPrinting;
using DevExpress.XtraReports.UI;
using static Maximus.Reporting.BlenderWinCC.Reports.ReportBuilderKit;

namespace Maximus.Reporting.BlenderWinCC.Reports
{
    /// <summary>
    /// DevExpress XtraReport document for CCS &amp; Blender Batch / Production Reports.
    /// Uses the CCS left/right logo header and <see cref="ReportTheme"/> formatting across all layouts:
    /// <list type="bullet">
    ///   <item><description><c>Aurobindo</c> — Aurobindo Pharma Octagonal Blender Production Report (<c>WO_74 PRODUCTION REPORT 5 CYCLE</c> format)</description></item>
    ///   <item><description><c>ProductionReport</c> — Octagonal Blender Production Report (<c>WO_74 PRODUCTION REPORT 5 CYCLE</c> format)</description></item>
    ///   <item><description><c>IbcBlender</c> — IBC Blender Batch Report (<c>batch report.pdf</c> format)</description></item>
    ///   <item><description><c>CcsStandard</c> — Standard CCS Batch Report layout with Left/Right logos and full stage/datalog/alarm/audit sections</description></item>
    /// </list>
    /// </summary>
    public sealed class BatchReportDocument : XtraReport
    {
        private const string StyleEven = "CcsEvenRow";
        private const string StyleOdd = "CcsOddRow";

        private readonly string _recipeType;
        private readonly ReportingOptions _opts;
        private readonly ReportOptions _reportOptions;

        private DetailReportBand? _trendsReportBand;
        private DetailBand? _trendsDetailBand;
        private float _trendsWidth;

        private bool IsAurobindo =>
            string.Equals(_opts.BlenderReportFormat, "Aurobindo", StringComparison.OrdinalIgnoreCase);

        private bool IsIbcBlender =>
            string.Equals(_opts.BlenderReportFormat, "IbcBlender", StringComparison.OrdinalIgnoreCase);

        private bool IsCcsStandard =>
            string.Equals(_opts.BlenderReportFormat, "CcsStandard", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(_opts.BlenderReportFormat, "CCS", StringComparison.OrdinalIgnoreCase);

        private float UsableWidth => PageWidth - Margins.Left - Margins.Right;

        public BatchReportDocument(string recipeType, ReportingOptions opts, ReportOptions? reportOptions = null)
        {
            _recipeType = string.IsNullOrWhiteSpace(recipeType) ? "Batch" : recipeType.Trim();
            _opts = opts ?? new ReportingOptions();
            _reportOptions = reportOptions ?? ReportOptions.Default;

            ReportTheme.ApplyTheme(_opts.Theme);
            ConfigurePage();
            RegisterZebraStyles();
            BuildLayout();
        }

        public void Bind(BatchReportModel model)
        {
            if (model == null) throw new ArgumentNullException(nameof(model));
            var ds = BatchReportDataSetBuilder.Build(model, _opts);
            model.DataSet = ds;
            Bind(ds);
        }

        public void Bind(BatchReportDataSet ds)
        {
            if (ds == null) throw new ArgumentNullException(nameof(ds));
            DataSource = ds;
            DataMember = BatchReportDataSet.Tbl.BatchHeader;

            foreach (var band in Bands.OfType<DetailReportBand>())
            {
                if (!ReferenceEquals(band, _trendsReportBand))
                {
                    band.DataSource = ds;
                }
            }

            PopulateTrendCharts(ds);
        }

        private void ConfigurePage()
        {
            ReportUnit = ReportUnit.HundredthsOfAnInch;
            PaperKind = string.Equals(_opts.PageSize, "Letter", StringComparison.OrdinalIgnoreCase)
                ? PaperKind.Letter
                : PaperKind.A4;
            Landscape = false;
            var ml = _opts.Theme.MarginLeft > 0 ? _opts.Theme.MarginLeft : 35;
            var mr = _opts.Theme.MarginRight > 0 ? _opts.Theme.MarginRight : 35;
            var mt = _opts.Theme.MarginTop > 0 ? _opts.Theme.MarginTop : 35;
            var mb = _opts.Theme.MarginBottom > 0 ? _opts.Theme.MarginBottom : 35;
            Margins = new Margins(ml, mr, mt, mb);
        }

        private void RegisterZebraStyles()
        {
            StyleSheet.Clear();
            StyleSheet.Add(new XRControlStyle
            {
                Name = StyleEven,
                BackColor = Color.White,
                BorderColor = ReportTheme.Line
            });
            StyleSheet.Add(new XRControlStyle
            {
                Name = StyleOdd,
                BackColor = ReportTheme.ZebraFill,
                BorderColor = ReportTheme.Line
            });
        }

        private void BuildLayout()
        {
            Bands.Clear();
            _trendsReportBand = null;
            _trendsDetailBand = null;
            Bands.Add(new TopMarginBand { HeightF = 16f });
            Bands.Add(new DetailBand { HeightF = 0f });

            if (IsAurobindo)
            {
                BuildAurobindoLayout();
            }
            else if (IsIbcBlender)
            {
                BuildIbcBlenderLayout();
            }
            else if (IsCcsStandard)
            {
                BuildCcsStandardLayout();
            }
            else
            {
                BuildProductionReportLayout();
            }
        }

        private void AddCcsCoverPageIfSelected(string defaultTitle)
        {
            if (!_reportOptions.IncludeCoverPage || !_opts.PrintCoverPage) return;

            var w = UsableWidth;
            var rh = new ReportHeaderBand
            {
                HeightF = 760f,
                PageBreak = PageBreak.AfterBand
            };

            float y = 36f;
            var logoPath = ReportLogo.ResolveFirstAvailable(_opts.LeftLogoPath, _opts.LogoPath);
            var coverW = _opts.LogoCoverWidth > 0 ? _opts.LogoCoverWidth : 220f;
            var coverH = _opts.LogoCoverHeight > 0 ? _opts.LogoCoverHeight : 70f;
            if (ReportLogo.PictureBox(logoPath, 0f, y, coverH, coverW) is { } pic)
            {
                pic.LocationF = new PointF((w - pic.WidthF) / 2f, y);
                rh.Controls.Add(pic);
                y += coverH + 18f;
            }

            var company = !string.IsNullOrWhiteSpace(_opts.CompanyName) ? _opts.CompanyName : _opts.SiteName;
            if (!string.IsNullOrWhiteSpace(company))
            {
                rh.Controls.Add(Label(company.ToUpperInvariant(), 0f, y, w, 24f,
                    ReportTheme.PageTitle, ReportTheme.Navy, null, TextAlignmentEx.MiddleCenter));
                y += 26f;
            }

            if (!string.IsNullOrWhiteSpace(_opts.SiteName) &&
                !string.Equals(_opts.SiteName, company, StringComparison.OrdinalIgnoreCase))
            {
                rh.Controls.Add(Label(_opts.SiteName, 0f, y, w, 18f,
                    ReportTheme.BodyBold, ReportTheme.Slate, null, TextAlignmentEx.MiddleCenter));
                y += 22f;
            }

            rh.Controls.Add(Rule(0f, y + 8f, w, ReportTheme.Accent, 2f));
            y += 28f;

            var title = !string.IsNullOrWhiteSpace(_opts.ReportTitle) ? _opts.ReportTitle : defaultTitle;
            rh.Controls.Add(Label(title.ToUpperInvariant(), 0f, y, w, 32f,
                ReportTheme.PageTitle, ReportTheme.Navy, null, TextAlignmentEx.MiddleCenter));
            y += 40f;

            rh.Controls.Add(Bound("'BATCH NO: ' + Iif(IsNullOrEmpty([BatchId]), '', [BatchId])",
                0f, y, w, 22f, ReportTheme.SectionHeading, ReportTheme.Accent, null, TextAlignmentEx.MiddleCenter));
            y += 42f;

            var hc = _opts.HeaderColumns ?? new ReportingOptions.ReportHeaderOptions();
            var lotExpr = "Iif(IsNullOrEmpty([LotNoText]), Iif(IsNull([LotNo]), '', [LotNo]), [LotNoText])";
            var coverItems = new List<(string Label, string Expr, bool Visible)>
            {
                ("Equipment Name :", "[EquipmentName]", hc.ShowEquipmentName),
                ("Equipment ID :", "[EquipmentId]", hc.ShowEquipmentId),
                ("Machine Model :", "[MachineModel]", hc.ShowMachineModel),
                ("Serial Number :", "[SerialNumber]", hc.ShowSerialNumber),
                ("Recipe Name :", "[RecipeName]", hc.ShowRecipeName),
                ("Product Name :", "[ProductName]", hc.ShowProductName),
                ("Product Code :", "[ProductCode]", hc.ShowProductCode),
                ("From Date & Time :", "[BatchStartText]", hc.ShowStartTime),
                ("To Date & Time :", "[BatchStopText]", hc.ShowEndTime),
                ("Start User :", "[StartUser]", hc.ShowStartUser),
                ("End User :", "[EndUser]", hc.ShowEndUser),
                ("Duration :", "[Duration]", hc.ShowDuration),
                ("Lot No :", lotExpr, _opts.ShowLotNo),
                ("Batch Size :", "[BatchSize]", _opts.ShowBatchSize),
                ("Print Interval (Min) :", "[PrintIntervalMin]", hc.ShowPrintInterval),
                ("No. Of Stages :", "[NoOfStages]", hc.ShowNoOfStages),
                ("System Name :", "[SystemName]", hc.ShowSystemName),
                ("Printed By :", "[PrintedBy]", hc.ShowPrintedBy),
            };
            float tblW = Math.Min(540f, w);
            float tblX = (w - tblW) / 2f;
            var tbl = CreateMetaTable(tblX, y, tblW, 22f);
            float[] cw = { 1.2f, 2.0f, 1.2f, 2.0f };
            int covRows = PopulateDynamicMetaGrid(tbl, cw, 22f, false, ReportTheme.ColumnHeader, ReportTheme.Body, coverItems);
            if (covRows > 0)
            {
                tbl.SizeF = new SizeF(tblW, covRows * 22f);
                rh.Controls.Add(tbl);
            }

            if (!string.IsNullOrWhiteSpace(_opts.FooterText))
            {
                rh.Controls.Add(Label(_opts.FooterText, 0f, 700f, w, 20f,
                    ReportTheme.Footer, ReportTheme.Slate, null, TextAlignmentEx.MiddleCenter));
            }

            Bands.Add(rh);
        }

        // =====================================================================
        // SHARED CCS RIGHT / LEFT HEADER & FORMATTING HELPERS
        // =====================================================================
        private PageHeaderBand CreateCcsHeaderBand(string defaultTitle, out float contentTopY)
        {
            var w = UsableWidth;
            var showLogo = _opts.ShowLogoInPageHeader;
            var logoW = showLogo ? (_opts.LogoHeaderWidth <= 0 ? 110f : _opts.LogoHeaderWidth) : 0f;
            var logoH = showLogo ? (_opts.LogoHeaderHeight <= 0 ? 45f : _opts.LogoHeaderHeight) : 0f;
            var dividerY = Math.Max(logoH + 10f, 50f);

            var ph = new PageHeaderBand
            {
                Name = "CcsIdentityHeader",
                PrintOn = (_reportOptions.IncludeCoverPage && _opts.PrintCoverPage)
                    ? PrintOnPages.NotWithReportHeader
                    : PrintOnPages.AllPages
            };

            ReportLogo.AddLeftRightHeaderLogos(ph, _opts, w, 4f, logoW, logoH, out var hasLeft, out var hasRight);

            var leftOffset = hasLeft ? logoW + 8f : 0f;
            var rightOffset = hasRight ? logoW + 8f : 0f;
            var centerW = Math.Max(180f, w - leftOffset - rightOffset);
            var textTop = Math.Max(4f, (dividerY - 40f) / 2f);

            var title = !string.IsNullOrWhiteSpace(_opts.ReportTitle) ? _opts.ReportTitle : defaultTitle;
            ph.Controls.Add(Label(title, leftOffset, textTop, centerW, 22f,
                ReportTheme.PageTitle, ReportTheme.Navy, null, TextAlignmentEx.MiddleCenter));

            var subText = !string.IsNullOrWhiteSpace(_opts.CompanyName) ? _opts.CompanyName : _opts.SiteName;
            if (!string.IsNullOrWhiteSpace(subText))
            {
                ph.Controls.Add(Label(subText, leftOffset, textTop + 23f, centerW, 16f,
                    ReportTheme.BodyBold, ReportTheme.Slate, null, TextAlignmentEx.MiddleCenter));
            }

            ph.Controls.Add(Rule(0f, dividerY, w, ReportTheme.Navy, 1.5f));
            contentTopY = dividerY + 8f;
            ph.HeightF = contentTopY;
            return ph;
        }

        private static float AddSectionBanner(ReportHeaderBand rh, string title, float y, float w)
        {
            var lbl = Label(title.ToUpperInvariant(), 0f, y, w, 22f,
                ReportTheme.SectionHeading, ReportTheme.Navy, ReportTheme.HeaderFill, TextAlignmentEx.MiddleLeft);
            lbl.Padding = new PaddingInfo(6, 4, 2, 2);
            rh.Controls.Add(lbl);
            rh.Controls.Add(Rule(0f, y + 23f, w, ReportTheme.Accent, 1.5f));
            return y + 27f;
        }

        private static XRTable CreateMetaTable(float x, float y, float w, float totalHeight) => new XRTable
        {
            LocationF = new PointF(x, y),
            SizeF = new SizeF(w, totalHeight),
            Borders = BorderSide.All,
            BorderColor = ReportTheme.Line,
            BorderWidth = 1f,
            ForeColor = ReportTheme.Navy
        };

        private static (XRTable table, XRTableRow row) StyledHeaderRow(float y, float width, float height, float[] weights)
        {
            var (t, r) = Row(0f, y, width, height, weights, ReportTheme.ColumnHeader, ReportTheme.Navy, ReportTheme.HeaderFill, BorderSide.All);
            t.BorderColor = ReportTheme.Line;
            foreach (XRTableCell c in r.Cells)
            {
                c.Padding = new PaddingInfo(5, 5, 3, 3);
            }
            return (t, r);
        }

        private static (XRTable table, XRTableRow row) StyledDetailRow(float width, float height, float[] weights)
        {
            var (t, r) = Row(0f, 0f, width, height, weights, ReportTheme.Body, ReportTheme.Navy, null, BorderSide.Left | BorderSide.Right | BorderSide.Bottom);
            t.BorderColor = ReportTheme.Line;
            t.EvenStyleName = StyleEven;
            t.OddStyleName = StyleOdd;
            r.EvenStyleName = StyleEven;
            r.OddStyleName = StyleOdd;
            foreach (XRTableCell c in r.Cells)
            {
                c.Padding = new PaddingInfo(5, 5, 3, 3);
                c.CanGrow = true;
            }
            return (t, r);
        }

        private void AddCcsPageAndSignOffFooter(bool includeLegend = false)
        {
            var w = UsableWidth;
            bool showSignOff = _reportOptions.IncludeElectronicSignatures;
            if (includeLegend || showSignOff)
            {
                var checkedLbl = string.IsNullOrWhiteSpace(_opts.SignOff.CheckedByLabel) ? "Checked By" : _opts.SignOff.CheckedByLabel;
                var approvedLbl = string.IsNullOrWhiteSpace(_opts.SignOff.ApprovedByLabel) ? "Approved By" : _opts.SignOff.ApprovedByLabel;

                float rfH = (includeLegend && showSignOff) ? 96f : (includeLegend ? 34f : 64f);
                var rf = new ReportFooterBand { HeightF = rfH };
                float y = 6f;

                if (includeLegend)
                {
                    var legend = Label(
                        "Legend: C - Came in   |   G - Went Out   |   QS - Acknowledged   |   CG - Came in and went Out",
                        0f, y, w, 22f, ReportTheme.EmptyNotice, ReportTheme.Slate, ReportTheme.HeaderFill,
                        TextAlignmentEx.MiddleLeft, BorderSide.All);
                    legend.BorderColor = ReportTheme.Line;
                    legend.Padding = new PaddingInfo(6, 6, 2, 2);
                    rf.Controls.Add(legend);
                    y += 30f;
                }

                if (showSignOff)
                {
                    rf.Controls.Add(Rule(0f, y, w, ReportTheme.Line, 1f));
                    y += 6f;

                    var halfW = (w - 20f) / 2f;
                    rf.Controls.Add(Bound($"'{checkedLbl}: ' + Iif(IsNullOrEmpty([CheckedBy]) Or [CheckedBy] == 'Pending', '_______________________', [CheckedBy])",
                        0f, y, halfW, 18f, ReportTheme.BodyBold, ReportTheme.Navy));
                    rf.Controls.Add(Bound($"'Date & Sign: ' + Iif(IsNullOrEmpty([CheckedDateText]), '_______________________', [CheckedDateText])",
                        0f, y + 18f, halfW, 16f, ReportTheme.Footer, ReportTheme.Slate));

                    rf.Controls.Add(Bound($"'{approvedLbl}: ' + Iif(IsNullOrEmpty([ApprovedBy]) Or [ApprovedBy] == 'Pending', '_______________________', [ApprovedBy])",
                        halfW + 20f, y, halfW, 18f, ReportTheme.BodyBold, ReportTheme.Navy, null, TextAlignmentEx.MiddleRight));
                    rf.Controls.Add(Bound($"'Date & Sign: ' + Iif(IsNullOrEmpty([ApprovedDateText]), '_______________________', [ApprovedDateText])",
                        halfW + 20f, y + 18f, halfW, 16f, ReportTheme.Footer, ReportTheme.Slate, null, TextAlignmentEx.MiddleRight));
                }

                Bands.Add(rf);
            }

            var pf = new PageFooterBand { HeightF = 26f };
            pf.Controls.Add(Rule(0f, 2f, w, ReportTheme.Line, 0.75f));
            var hcFooter = _opts.HeaderColumns ?? new ReportingOptions.ReportHeaderOptions();
            var footerStampExpr = hcFooter.ShowPrintedBy
                ? "'Printed By: ' + Iif(IsNullOrEmpty([PrintedBy]), '', [PrintedBy]) + '   |   ' + Iif(IsNullOrEmpty([PrintDateText]), '', [PrintDateText])"
                : "Iif(IsNullOrEmpty([PrintDateText]), '', [PrintDateText])";
            pf.Controls.Add(Bound(footerStampExpr,
                0f, 6f, w * 0.65f, 16f, ReportTheme.Footer, ReportTheme.Slate));

            pf.Controls.Add(new XRPageInfo
            {
                LocationF = new PointF(w * 0.65f, 6f),
                SizeF = new SizeF(w * 0.35f, 16f),
                Font = ReportTheme.Footer,
                ForeColor = ReportTheme.Slate,
                PageInfo = PageInfo.NumberOfTotal,
                TextFormatString = "Page {0} of {1}",
                TextAlignment = DevExpress.XtraPrinting.TextAlignment.MiddleRight
            });
            Bands.Add(pf);
        }

        // =====================================================================
        // FORMAT 0: AUROBINDO TEMPLATE (WO_74 PRODUCTION REPORT 5 CYCLE Format)
        // =====================================================================
        private void BuildAurobindoLayout()
        {
            var w = UsableWidth;
            var family = string.IsNullOrWhiteSpace(_opts.Theme?.FontFamily) ? "Arial" : _opts.Theme.FontFamily;
            var fCompany = new Font(family, 10f, FontStyle.Bold);
            var fTitle = new Font(family, 11f, FontStyle.Bold);
            var fSecHdr = new Font(family, 9f, FontStyle.Bold);
            var fBold = new Font(family, 8.5f, FontStyle.Bold);
            var fBody = new Font(family, 8.5f, FontStyle.Regular);
            var fFooter = new Font(family, 8.5f, FontStyle.Regular);
            var fPageNum = new Font(family, 9f, FontStyle.Bold);

            // ---- Repeating Page Header: Company Name + Title + Right Logo + Equipment Details ----
            var ph = new PageHeaderBand
            {
                Name = "AurobindoPageHeader",
                PrintOn = PrintOnPages.AllPages
            };

            var showLogo = _opts.ShowLogoInPageHeader;
            var logoW = showLogo ? (_opts.LogoHeaderWidth <= 0 ? 120f : _opts.LogoHeaderWidth) : 0f;
            var logoH = showLogo ? (_opts.LogoHeaderHeight <= 0 ? 48f : _opts.LogoHeaderHeight) : 0f;
            float topAreaH = 54f;

            if (showLogo)
            {
                var rightPath = ReportLogo.ResolveFirstAvailable(_opts.RightLogoPath, _opts.CustomerLogoPath, _opts.LogoPath);
                if (ReportLogo.PictureBox(rightPath, 0f, 2f, logoH, logoW) is { } rightPic)
                {
                    rightPic.Name = "AurobindoRightLogoBox";
                    rightPic.LocationF = new PointF(w - rightPic.WidthF, 2f + Math.Max(0f, (logoH - rightPic.HeightF) / 2f));
                    ph.Controls.Add(rightPic);
                    topAreaH = Math.Max(topAreaH, logoH + 6f);
                }
            }

            var company = !string.IsNullOrWhiteSpace(_opts.CompanyName) ? _opts.CompanyName : "AUROBINDO PHARMA";
            ph.Controls.Add(AurobindoLabel(company.ToUpperInvariant(), 0f, 6f, w, 18f, fCompany, TextAlignmentEx.MiddleCenter));

            var title = !string.IsNullOrWhiteSpace(_opts.ReportTitle) ? _opts.ReportTitle : "PRODUCTION REPORT";
            ph.Controls.Add(AurobindoLabel(title.ToUpperInvariant(), 0f, 30f, w, 20f, fTitle, TextAlignmentEx.MiddleCenter));

            var hc = _opts.HeaderColumns ?? new ReportingOptions.ReportHeaderOptions();
            float eqY = topAreaH + 2f;
            float[] eqWeights = { 1.15f, 1.85f, 1.05f, 1.75f };
            var eqItems = new List<(string Label, string Expr, bool Visible)>
            {
                ("Equipment Name", "[EquipmentName]", hc.ShowEquipmentName),
                ("Batch No.", "[BatchId]", hc.ShowBatchNumber),
                ("Equipment ID", "[EquipmentId]", hc.ShowEquipmentId),
                ("Product Name", "[ProductName]", hc.ShowProductName),
            };
            var visibleEqCount = eqItems.Count(x => x.Visible);
            if (visibleEqCount > 0)
            {
                var eqTbl = CreateBlackBorderTable(0f, eqY, w, 20f);
                eqTbl.BeginInit();
                AddAurobindoFullWidthHeaderRow(eqTbl, 20f, "Equipment Details", fSecHdr);
                int eqPairRows = AppendPairedRows(eqTbl, eqWeights, 20f, true, fBold, fBody, eqItems);
                eqTbl.EndInit();
                float eqH = (1 + eqPairRows) * 20f;
                eqTbl.SizeF = new SizeF(w, eqH);
                ph.Controls.Add(eqTbl);
                ph.HeightF = eqY + eqH + 8f;
            }
            else
            {
                ph.HeightF = eqY + 4f;
            }
            Bands.Add(ph);

            // ---- Section 1: Batch Details (2-column key/value table inside DetailReportBand so PageHeader renders above it!) ----
            if (_reportOptions.IncludeBatchSummary)
            {
                var batchDetailItems = new List<(string Label, string Expr, bool Visible)>
                {
                    ("Recipe", "[BatchHeader.RecipeName]", hc.ShowRecipeName),
                    ("Product Code", "[BatchHeader.ProductCode]", hc.ShowProductCode),
                    ("Print Interval(Min)", "[BatchHeader.PrintIntervalMin]", hc.ShowPrintInterval),
                    ("Batch Start Date/Time", "[BatchHeader.BatchStartText]", hc.ShowStartTime),
                    ("Batch Stop Date/Time", "[BatchHeader.BatchStopText]", hc.ShowEndTime),
                    ("Batch Start User", "[BatchHeader.StartUser]", hc.ShowStartUser),
                    ("Batch Stop User", "[BatchHeader.EndUser]", hc.ShowEndUser),
                    ("No. Of stages", "[BatchHeader.NoOfStages]", hc.ShowNoOfStages),
                }.Where(x => x.Visible).ToList();

                if (batchDetailItems.Count > 0)
                {
                    var bdBand = new DetailReportBand();
                    var rhBatch = new ReportHeaderBand { KeepTogether = true };
                    float bdH = (1 + batchDetailItems.Count) * 20f;
                    var bdTbl = CreateBlackBorderTable(0f, 4f, w, bdH);
                    bdTbl.BeginInit();
                    AddAurobindoFullWidthHeaderRow(bdTbl, 20f, "Batch Details", fSecHdr);
                    float[] bdWeights = { 1.65f, 4.15f };
                    foreach (var item in batchDetailItems)
                        AddAurobindoSinglePairRow(bdTbl, bdWeights, 20f, fBold, fBody, item.Label, item.Expr);
                    bdTbl.EndInit();
                    rhBatch.Controls.Add(bdTbl);
                    rhBatch.HeightF = bdH + 10f;
                    bdBand.Bands.Add(rhBatch);
                    bdBand.Bands.Add(new DetailBand { HeightF = 0f, Visible = false });
                    Bands.Add(bdBand);
                }
            }

            // ---- Section 2: Parameter Details (BlenderStages) ----
            if (_reportOptions.IncludeRecipeParameters)
            {
                var stagesBand = new DetailReportBand { DataMember = BatchReportDataSet.Tbl.BlenderStages };
                var rh = new ReportHeaderBand { KeepTogether = true, HeightF = 50f };

                float[] pdWeights = { 3.1f, 1.35f, 1.35f };
                var pdBanner = CreateBlackBorderTable(0f, 8f, w, 20f);
                pdBanner.BeginInit();
                AddAurobindoFullWidthHeaderRow(pdBanner, 20f, "Parameter Details", fSecHdr);
                pdBanner.EndInit();
                rh.Controls.Add(pdBanner);

                var (pdHdrTbl, pdHdrRow) = AurobindoTableRow(0f, 28f, w, 22f, pdWeights, fBold, BorderSide.Left | BorderSide.Right | BorderSide.Bottom);
                SetCell(pdHdrRow.Cells[0], "Set parameter", DevExpress.XtraPrinting.TextAlignment.MiddleLeft);
                SetCell(pdHdrRow.Cells[1], "Set Time (Min)", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                SetCell(pdHdrRow.Cells[2], "Set RPM", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                rh.Controls.Add(pdHdrTbl);
                stagesBand.Bands.Add(rh);

                var sd = new DetailBand { HeightF = 19f };
                var (dTbl, dRow) = AurobindoTableRow(0f, 0f, w, 19f, pdWeights, fBody, BorderSide.Left | BorderSide.Right | BorderSide.Bottom);
                BindCell(dRow.Cells[0], "Iif([IsPlaceholder], 'No parameter details', [StageName])", DevExpress.XtraPrinting.TextAlignment.MiddleLeft);
                BindCell(dRow.Cells[1], "[SetTimeMinText]", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                BindCell(dRow.Cells[2], "[SetSpeedText]", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                sd.Controls.Add(dTbl);
                stagesBand.Bands.Add(sd);
                Bands.Add(stagesBand);
            }

            // ---- Section 3: Process detail (DataLog, flows right after Parameter Details) ----
            if (_reportOptions.IncludeDataLog)
            {
                var dlBand = new DetailReportBand { DataMember = BatchReportDataSet.Tbl.DataLog };
                var rh = new ReportHeaderBand { KeepTogether = true, HeightF = 56f };

                var dlBanner = CreateBlackBorderTable(0f, 10f, w, 20f);
                dlBanner.BeginInit();
                AddAurobindoFullWidthHeaderRow(dlBanner, 20f, "Process detail", fSecHdr);
                dlBanner.EndInit();
                rh.Controls.Add(dlBanner);

                float[] dlWeights = { 1.45f, 0.85f, 1.05f, 1.25f, 1.65f };
                var (hTbl, hRow) = AurobindoTableRow(0f, 30f, w, 26f, dlWeights, fBold, BorderSide.Left | BorderSide.Right | BorderSide.Bottom);
                SetCell(hRow.Cells[0], "Date & Time", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                SetCell(hRow.Cells[1], "Actual RPM", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                SetCell(hRow.Cells[2], "Actual Time\n(Min)", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                SetCell(hRow.Cells[3], "Stages", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                SetCell(hRow.Cells[4], "Event Description", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                rh.Controls.Add(hTbl);
                dlBand.Bands.Add(rh);

                var dd = new DetailBand { HeightF = 19f };
                var (dTbl, dRow) = AurobindoTableRow(0f, 0f, w, 19f, dlWeights, fBody, BorderSide.Left | BorderSide.Right | BorderSide.Bottom);
                BindCell(dRow.Cells[0], "Iif([IsPlaceholder], 'No process detail records', Iif(IsNullOrEmpty([Date]), '', [Date] + ' ' + [Time]))", DevExpress.XtraPrinting.TextAlignment.MiddleLeft);
                BindCell(dRow.Cells[1], "[ActualRpmText]", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                BindCell(dRow.Cells[2], "[ActualTimeMinText]", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                BindCell(dRow.Cells[3], "[StageName]", DevExpress.XtraPrinting.TextAlignment.MiddleLeft);
                BindCell(dRow.Cells[4], "[EventDescription]", DevExpress.XtraPrinting.TextAlignment.MiddleLeft);
                dd.Controls.Add(dTbl);
                dlBand.Bands.Add(dd);
                Bands.Add(dlBand);
            }

            // ---- Optional: Trend Charts ----
            if (_reportOptions.IncludeTrendCharts && _opts.ShowTrendCharts)
            {
                AddStyledTrendChartsBand(w);
            }

            // ---- Section 4: Alarm Report (CcsStandard 7-column layout in Aurobindo black-border style) ----
            if (_reportOptions.IncludeAlarms)
            {
                AddStyledAlarmsBand(w, useAurobindoStyle: true);
            }

            // ---- Section 5: Audit Report (CcsStandard 7-column layout in Aurobindo black-border style) ----
            if (_reportOptions.IncludeAuditTrail)
            {
                AddStyledAuditBand(w, useAurobindoStyle: true);
            }

            // ---- Optional: Reason For Change (only when enabled in section selector) ----
            if (_reportOptions.IncludeReasonForChange)
            {
                AddStyledReasonForChangeBand(w);
            }

            // ---- End-of-report Sign-off & Print Stamp (Page 5 layout) ----
            var rf = new ReportFooterBand { HeightF = _reportOptions.IncludeElectronicSignatures ? 72f : 36f };
            float stampY = 10f;
            if (_reportOptions.IncludeElectronicSignatures)
            {
                var checkedLbl = string.IsNullOrWhiteSpace(_opts.SignOff?.CheckedByLabel) ? "Checked By" : _opts.SignOff!.CheckedByLabel;
                var halfW = w * 0.48f;

                var chk = Bound(
                    $"'{checkedLbl}: ' + Iif(IsNullOrEmpty([CheckedBy]) Or [CheckedBy] == 'Pending', '_______________________', [CheckedBy])",
                    0f, 14f, halfW, 18f, fBold, Color.Black, null, TextAlignmentEx.MiddleLeft);
                var ver = Bound(
                    "'Verified By: ' + Iif(IsNullOrEmpty([ApprovedBy]) Or [ApprovedBy] == 'Pending', '_______________________', [ApprovedBy])",
                    w * 0.52f, 14f, w * 0.48f, 18f, fBold, Color.Black, null, TextAlignmentEx.MiddleRight);
                rf.Controls.Add(chk);
                rf.Controls.Add(ver);
                stampY = 44f;
            }

            var hcFooterA = _opts.HeaderColumns ?? new ReportingOptions.ReportHeaderOptions();
            if (hcFooterA.ShowPrintedBy)
            {
                rf.Controls.Add(Bound("'Printed By:   ' + Iif(IsNullOrEmpty([PrintedBy]), '', [PrintedBy])",
                    0f, stampY, w * 0.45f, 18f, fFooter, Color.Black, null, TextAlignmentEx.MiddleLeft));
            }
            rf.Controls.Add(Bound("'Print Date and Time:   ' + Iif(IsNullOrEmpty([PrintDateText]), '', [PrintDateText])",
                w * 0.50f, stampY, w * 0.50f, 18f, fFooter, Color.Black, null, TextAlignmentEx.MiddleRight));
            Bands.Add(rf);

            // ---- Centered Page Footer: "1 OF 5" style ----
            var pf = new PageFooterBand { HeightF = 24f };
            pf.Controls.Add(new XRPageInfo
            {
                LocationF = new PointF(0f, 4f),
                SizeF = new SizeF(w, 18f),
                Font = fPageNum,
                ForeColor = Color.Black,
                PageInfo = PageInfo.NumberOfTotal,
                TextFormatString = "{0} OF {1}",
                TextAlignment = DevExpress.XtraPrinting.TextAlignment.MiddleCenter
            });
            Bands.Add(pf);
        }

        private static XRLabel AurobindoLabel(
            string text, float x, float y, float w, float h, Font font,
            TextAlignmentEx align = TextAlignmentEx.MiddleLeft, BorderSide borders = BorderSide.None)
        {
            return new XRLabel
            {
                Text = text,
                LocationF = new PointF(x, y),
                SizeF = new SizeF(w, h),
                Font = font,
                ForeColor = Color.Black,
                BackColor = Color.White,
                TextAlignment = ToAlignment(align),
                Borders = borders,
                BorderColor = Color.Black,
                BorderWidth = 1f,
                Padding = new PaddingInfo(4, 4, 2, 2)
            };
        }

        private static XRTable CreateBlackBorderTable(float x, float y, float w, float h) => new XRTable
        {
            LocationF = new PointF(x, y),
            SizeF = new SizeF(w, h),
            Borders = BorderSide.All,
            BorderColor = Color.Black,
            BorderWidth = 1f,
            ForeColor = Color.Black,
            BackColor = Color.White
        };

        private static void AddAurobindoFullWidthHeaderRow(XRTable table, float height, string title, Font font)
        {
            var row = new XRTableRow { HeightF = height };
            var cell = new XRTableCell
            {
                Text = title,
                Weight = 1f,
                Font = font,
                ForeColor = Color.Black,
                BackColor = Color.White,
                TextAlignment = DevExpress.XtraPrinting.TextAlignment.MiddleCenter,
                Padding = new PaddingInfo(4, 4, 2, 2)
            };
            row.Cells.Add(cell);
            table.Rows.Add(row);
        }

        private static void AddAurobindoMetaPairRow(XRTable table, float[] weights, float height, Font labelFont, Font valFont,
            string label1, string expr1, string label2, string expr2)
        {
            var row = new XRTableRow { HeightF = height };
            var c0 = new XRTableCell { Text = label1, Weight = weights[0], Font = labelFont, ForeColor = Color.Black, BackColor = Color.White, TextAlignment = DevExpress.XtraPrinting.TextAlignment.MiddleLeft, Padding = new PaddingInfo(4, 4, 2, 2) };
            var c1 = new XRTableCell { Weight = weights[1], Font = valFont, ForeColor = Color.Black, BackColor = Color.White, TextAlignment = DevExpress.XtraPrinting.TextAlignment.MiddleLeft, Padding = new PaddingInfo(4, 4, 2, 2) };
            c1.ExpressionBindings.Add(new ExpressionBinding("BeforePrint", "Text", expr1));
            var c2 = new XRTableCell { Text = label2, Weight = weights[2], Font = labelFont, ForeColor = Color.Black, BackColor = Color.White, TextAlignment = DevExpress.XtraPrinting.TextAlignment.MiddleLeft, Padding = new PaddingInfo(4, 4, 2, 2) };
            var c3 = new XRTableCell { Weight = weights[3], Font = valFont, ForeColor = Color.Black, BackColor = Color.White, TextAlignment = DevExpress.XtraPrinting.TextAlignment.MiddleLeft, Padding = new PaddingInfo(4, 4, 2, 2) };
            c3.ExpressionBindings.Add(new ExpressionBinding("BeforePrint", "Text", expr2));
            row.Cells.AddRange(new[] { c0, c1, c2, c3 });
            table.Rows.Add(row);
        }

        private static void AddAurobindoSinglePairRow(XRTable table, float[] weights, float height, Font labelFont, Font valFont,
            string label, string expr)
        {
            var row = new XRTableRow { HeightF = height };
            var c0 = new XRTableCell { Text = label, Weight = weights[0], Font = labelFont, ForeColor = Color.Black, BackColor = Color.White, TextAlignment = DevExpress.XtraPrinting.TextAlignment.MiddleLeft, Padding = new PaddingInfo(4, 4, 2, 2) };
            var c1 = new XRTableCell { Weight = weights[1], Font = valFont, ForeColor = Color.Black, BackColor = Color.White, TextAlignment = DevExpress.XtraPrinting.TextAlignment.MiddleLeft, Padding = new PaddingInfo(4, 4, 2, 2) };
            c1.ExpressionBindings.Add(new ExpressionBinding("BeforePrint", "Text", expr));
            row.Cells.AddRange(new[] { c0, c1 });
            table.Rows.Add(row);
        }

        private static (XRTable table, XRTableRow row) AurobindoTableRow(
            float x, float y, float width, float height, float[] weights, Font font, BorderSide borders)
        {
            var table = new XRTable
            {
                LocationF = new PointF(x, y),
                SizeF = new SizeF(width, height),
                Font = font,
                ForeColor = Color.Black,
                BackColor = Color.White,
                Borders = borders,
                BorderColor = Color.Black,
                BorderWidth = 1f
            };

            table.BeginInit();
            var row = new XRTableRow { Font = font, HeightF = height };
            foreach (var wgt in weights)
            {
                var cell = new XRTableCell
                {
                    Weight = wgt,
                    Padding = new PaddingInfo(4, 4, 2, 2),
                    Multiline = true,
                    CanGrow = true
                };
                row.Cells.Add(cell);
            }
            table.Rows.Add(row);
            table.EndInit();
            return (table, row);
        }

        // =====================================================================
        // FORMAT 1: IBC BLENDER BATCH REPORT (CCS Right/Left Header + Theme)
        // =====================================================================
        private void BuildIbcBlenderLayout()
        {
            AddCcsCoverPageIfSelected("IBC BLENDER BATCH REPORT");

            var w = UsableWidth;
            var ph = CreateCcsHeaderBand("IBC BLENDER BATCH REPORT", out float topY);

            var hc = _opts.HeaderColumns ?? new ReportingOptions.ReportHeaderOptions();
            var lotExpr = "Iif(IsNullOrEmpty([LotNoText]), Iif(IsNull([LotNo]), '', [LotNo]), [LotNoText])";
            var ibcHeaderItems = new List<(string Label, string Expr, bool Visible)>
            {
                ("Equipment Name :", "[EquipmentName]", hc.ShowEquipmentName),
                ("Start Date & Time :", "[BatchStartText]", hc.ShowStartTime),
                ("Equipment ID :", "[EquipmentId]", hc.ShowEquipmentId),
                ("End Date & Time :", "[BatchStopText]", hc.ShowEndTime),
                ("Product Name :", "[ProductName]", _reportOptions.IncludeBatchSummary && hc.ShowProductName),
                ("Batch No. :", "[BatchId]", _reportOptions.IncludeBatchSummary && hc.ShowBatchNumber),
                ("Start User :", "[StartUser]", _reportOptions.IncludeBatchSummary && hc.ShowStartUser),
                ("End User :", "[EndUser]", _reportOptions.IncludeBatchSummary && hc.ShowEndUser),
                ("Lot No :", lotExpr, _reportOptions.IncludeBatchSummary && _opts.ShowLotNo),
                ("Duration :", "[Duration]", _reportOptions.IncludeBatchSummary && hc.ShowDuration),
            };
            float[] metaWeights = { 1.2f, 1.8f, 1.25f, 1.55f };
            var metaTable = CreateMetaTable(0f, topY, w, 22f);
            int metaRows = PopulateDynamicMetaGrid(metaTable, metaWeights, 22f, false, ReportTheme.ColumnHeader, ReportTheme.Body, ibcHeaderItems);
            if (metaRows > 0)
            {
                metaTable.SizeF = new SizeF(w, metaRows * 22f);
                ph.Controls.Add(metaTable);
                ph.HeightF = topY + metaRows * 22f + 6f;
            }
            else
            {
                ph.HeightF = topY + 2f;
            }
            Bands.Add(ph);

            // ---- Section 1: RECIPE DETAILS + STAGES ----
            if (_reportOptions.IncludeBatchSummary || _reportOptions.IncludeRecipeParameters)
            {
                var stagesBand = new DetailReportBand { DataMember = BatchReportDataSet.Tbl.BlenderStages };
                var rh = new ReportHeaderBand();
                float y = AddSectionBanner(rh, _reportOptions.IncludeBatchSummary ? "RECIPE DETAILS" : _opts.Sections.RecipeParametersTitle, 4f, w);

                if (_reportOptions.IncludeBatchSummary)
                {
                    var recipeInfoItems = new List<(string Label, string Expr, bool Visible)>
                    {
                        ("Recipe Name", "[BatchHeader.RecipeName]", hc.ShowRecipeName),
                        ("No. Of Stages", "[BatchHeader.NoOfStages]", hc.ShowNoOfStages),
                        ("Print Interval (Min)", "[BatchHeader.PrintIntervalMin]", hc.ShowPrintInterval),
                        ("Product Code", "[BatchHeader.ProductCode]", hc.ShowProductCode),
                        ("Duration", "[BatchHeader.Duration]", hc.ShowDuration),
                    };
                    float[] infoW = { 1.0f, 2.3f, 0.9f, 1.3f };
                    var infoTbl = CreateMetaTable(0f, y, w, 22f);
                    int infoRows = PopulateDynamicMetaGrid(infoTbl, infoW, 22f, false, ReportTheme.ColumnHeader, ReportTheme.Body, recipeInfoItems);
                    if (infoRows > 0)
                    {
                        infoTbl.SizeF = new SizeF(w, infoRows * 22f);
                        rh.Controls.Add(infoTbl);
                        y += infoRows * 22f + 6f;
                    }
                }

                if (_reportOptions.IncludeRecipeParameters)
                {
                    var hdrTop = CreateMetaTable(0f, y, w, 20f);
                    hdrTop.BackColor = ReportTheme.HeaderFill;
                    hdrTop.BeginInit();
                    var topRow = new XRTableRow { HeightF = 20f };
                    topRow.Cells.Add(MakeCell("STAGES", 1.2f, DevExpress.XtraPrinting.TextAlignment.MiddleCenter, ReportTheme.ColumnHeader, ReportTheme.HeaderFill));
                    topRow.Cells.Add(MakeCell("BLENDER SPEED (RPM)", 2.0f, DevExpress.XtraPrinting.TextAlignment.MiddleCenter, ReportTheme.ColumnHeader, ReportTheme.HeaderFill));
                    topRow.Cells.Add(MakeCell("BLENDER TIME", 2.0f, DevExpress.XtraPrinting.TextAlignment.MiddleCenter, ReportTheme.ColumnHeader, ReportTheme.HeaderFill));
                    hdrTop.Rows.Add(topRow);
                    hdrTop.EndInit();
                    rh.Controls.Add(hdrTop);
                    y += 20f;

                    var (subHdrTable, subHdrRow) = StyledHeaderRow(y, w, 20f, new[] { 1.2f, 1.0f, 1.0f, 1.0f, 1.0f });
                    SetCell(subHdrRow.Cells[0], "STAGE NO.", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                    SetCell(subHdrRow.Cells[1], "SET", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                    SetCell(subHdrRow.Cells[2], "ACTUAL", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                    SetCell(subHdrRow.Cells[3], "SET", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                    SetCell(subHdrRow.Cells[4], "ACTUAL", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                    rh.Controls.Add(subHdrTable);
                    y += 20f;

                    var sd = new DetailBand { HeightF = 20f };
                    var (dTable, dRow) = StyledDetailRow(w, 20f, new[] { 1.2f, 1.0f, 1.0f, 1.0f, 1.0f });
                    BindCell(dRow.Cells[0], "Iif([IsPlaceholder], 'No stage details', [StageNumber])", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                    BindCell(dRow.Cells[1], "[SetSpeedText]", DevExpress.XtraPrinting.TextAlignment.MiddleRight);
                    BindCell(dRow.Cells[2], "[ActualSpeedText]", DevExpress.XtraPrinting.TextAlignment.MiddleRight);
                    BindCell(dRow.Cells[3], "[SetTimeText]", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                    BindCell(dRow.Cells[4], "[ActualTimeText]", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                    sd.Controls.Add(dTable);
                    stagesBand.Bands.Add(sd);
                }
                else
                {
                    stagesBand.Bands.Add(new DetailBand { HeightF = 0f, Visible = false });
                }

                rh.HeightF = y;
                stagesBand.Bands.Add(rh);
                Bands.Add(stagesBand);
            }

            // ---- Section 2: DATALOG ----
            if (_reportOptions.IncludeDataLog)
            {
                var dlBand = new DetailReportBand { DataMember = BatchReportDataSet.Tbl.DataLog };
                var rh = new ReportHeaderBand();
                if (_opts.PageBreakBeforeDataLog) rh.PageBreak = PageBreak.BeforeBand;

                float y = AddSectionBanner(rh, _opts.Sections.DataLogTitle, 8f, w);
                float[] dlWeights = { 1.0f, 0.9f, 1.15f, 1.1f, 1.25f, 1.1f };
                var (hTable, hRow) = StyledHeaderRow(y, w, 24f, dlWeights);
                SetCell(hRow.Cells[0], "DATE", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                SetCell(hRow.Cells[1], "TIME", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                SetCell(hRow.Cells[2], "SET SPEED (RPM)", DevExpress.XtraPrinting.TextAlignment.MiddleRight);
                SetCell(hRow.Cells[3], "BLENDING TIME", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                SetCell(hRow.Cells[4], "PROCESS STATUS", DevExpress.XtraPrinting.TextAlignment.MiddleLeft);
                SetCell(hRow.Cells[5], "BATCH NO.", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                rh.Controls.Add(hTable);
                rh.HeightF = y + 24f;
                dlBand.Bands.Add(rh);

                var dd = new DetailBand { HeightF = 20f };
                var (dTable, dRow) = StyledDetailRow(w, 20f, dlWeights);
                BindCell(dRow.Cells[0], "Iif([IsPlaceholder], 'No datalog records', [Date])", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                BindCell(dRow.Cells[1], "[Time]", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                BindCell(dRow.Cells[2], "[SetBlenderSpeedText]", DevExpress.XtraPrinting.TextAlignment.MiddleRight);
                BindCell(dRow.Cells[3], "[BlendingTime]", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                BindCell(dRow.Cells[4], "[ProcessStatus]", DevExpress.XtraPrinting.TextAlignment.MiddleLeft);
                BindCell(dRow.Cells[5], "Iif([IsPlaceholder], '', [BatchId])", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                dd.Controls.Add(dTable);
                dlBand.Bands.Add(dd);
                Bands.Add(dlBand);
            }

            // ---- Section 3: TREND CHARTS ----
            if (_reportOptions.IncludeTrendCharts && _opts.ShowTrendCharts)
            {
                AddStyledTrendChartsBand(w);
            }

            // ---- Section 4: AUDIT TRAIL ----
            if (_reportOptions.IncludeAuditTrail)
            {
                AddStyledAuditBand(w);
            }

            // ---- Section 5: ALARMS ----
            if (_reportOptions.IncludeAlarms)
            {
                AddStyledAlarmsBand(w);
            }

            // ---- Section 6: REASON FOR CHANGE ----
            if (_reportOptions.IncludeReasonForChange)
            {
                AddStyledReasonForChangeBand(w);
            }

            AddCcsPageAndSignOffFooter(includeLegend: _reportOptions.IncludeAlarms);
        }

        // =====================================================================
        // FORMAT 2: PRODUCTION REPORT / OCTAGONAL BLENDER (CCS Right/Left + Theme)
        // =====================================================================
        private void BuildProductionReportLayout()
        {
            AddCcsCoverPageIfSelected("PRODUCTION REPORT");

            var w = UsableWidth;
            var ph = CreateCcsHeaderBand("PRODUCTION REPORT", out float topY);

            var hc = _opts.HeaderColumns ?? new ReportingOptions.ReportHeaderOptions();
            float[] eqWeights = { 1.15f, 1.85f, 1.05f, 1.75f };
            var prodEqItems = new List<(string Label, string Expr, bool Visible)>
            {
                ("Equipment Name :", "[EquipmentName]", hc.ShowEquipmentName),
                ("Batch No. :", "[BatchId]", hc.ShowBatchNumber),
                ("Equipment ID :", "[EquipmentId]", hc.ShowEquipmentId),
                ("Product Name :", "[ProductName]", hc.ShowProductName),
            };
            var eqGrid = CreateMetaTable(0f, topY, w, 22f);
            int eqRows = PopulateDynamicMetaGrid(eqGrid, eqWeights, 22f, false, ReportTheme.ColumnHeader, ReportTheme.Body, prodEqItems);
            if (eqRows > 0)
            {
                eqGrid.SizeF = new SizeF(w, eqRows * 22f);
                ph.Controls.Add(eqGrid);
                ph.HeightF = topY + eqRows * 22f + 6f;
            }
            else
            {
                ph.HeightF = topY + 2f;
            }
            Bands.Add(ph);

            // ---- Section 1: Batch Details + Parameter Details ----
            if (_reportOptions.IncludeBatchSummary || _reportOptions.IncludeRecipeParameters)
            {
                var stagesBand = new DetailReportBand { DataMember = BatchReportDataSet.Tbl.BlenderStages };
                var rhStages = new ReportHeaderBand();
                float y = 4f;

                if (_reportOptions.IncludeBatchSummary)
                {
                    var bdItems = new List<(string Label, string Expr, bool Visible)>
                    {
                        ("Recipe", "[BatchHeader.RecipeName]", hc.ShowRecipeName),
                        ("Product Code", "[BatchHeader.ProductCode]", hc.ShowProductCode),
                        ("Print Interval (Min)", "[BatchHeader.PrintIntervalMin]", hc.ShowPrintInterval),
                        ("Batch Start", "[BatchHeader.BatchStartText]", hc.ShowStartTime),
                        ("Batch Stop", "[BatchHeader.BatchStopText]", hc.ShowEndTime),
                        ("Batch Start User", "[BatchHeader.StartUser]", hc.ShowStartUser),
                        ("Batch Stop User", "[BatchHeader.EndUser]", hc.ShowEndUser),
                        ("No. Of Stages", "[BatchHeader.NoOfStages]", hc.ShowNoOfStages),
                        ("Total Duration", "[BatchHeader.Duration]", hc.ShowDuration),
                    };
                    if (bdItems.Any(x => x.Visible))
                    {
                        y = AddSectionBanner(rhStages, "BATCH DETAILS", y, w);
                        float[] bdWeights = { 1.25f, 1.75f, 1.25f, 1.55f };
                        var bdTable = CreateMetaTable(0f, y, w, 22f);
                        int bdRows = PopulateDynamicMetaGrid(bdTable, bdWeights, 22f, false, ReportTheme.ColumnHeader, ReportTheme.Body, bdItems);
                        bdTable.SizeF = new SizeF(w, bdRows * 22f);
                        rhStages.Controls.Add(bdTable);
                        y += bdRows * 22f + 8f;
                    }
                }

                if (_reportOptions.IncludeRecipeParameters)
                {
                    y = AddSectionBanner(rhStages, "PARAMETER DETAILS", y, w);
                    float[] pdWeights = { 3.0f, 1.2f, 1.2f };
                    var (pdColTable, pdColRow) = StyledHeaderRow(y, w, 24f, pdWeights);
                    SetCell(pdColRow.Cells[0], "SET PARAMETER", DevExpress.XtraPrinting.TextAlignment.MiddleLeft);
                    SetCell(pdColRow.Cells[1], "SET TIME (MIN)", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                    SetCell(pdColRow.Cells[2], "SET RPM", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                    rhStages.Controls.Add(pdColTable);
                    y += 24f;

                    var sd = new DetailBand { HeightF = 20f };
                    var (sdTable, sdRow) = StyledDetailRow(w, 20f, pdWeights);
                    BindCell(sdRow.Cells[0], "Iif([IsPlaceholder], 'No parameter details', [StageName])", DevExpress.XtraPrinting.TextAlignment.MiddleLeft);
                    BindCell(sdRow.Cells[1], "[SetTimeMinText]", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                    BindCell(sdRow.Cells[2], "[SetSpeedText]", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                    sd.Controls.Add(sdTable);
                    stagesBand.Bands.Add(sd);
                }
                else
                {
                    stagesBand.Bands.Add(new DetailBand { HeightF = 0f, Visible = false });
                }

                rhStages.HeightF = y;
                stagesBand.Bands.Add(rhStages);
                Bands.Add(stagesBand);
            }

            // ---- Section 2: Process detail ----
            if (_reportOptions.IncludeDataLog)
            {
                var dlBand = new DetailReportBand { DataMember = BatchReportDataSet.Tbl.DataLog };
                var rh = new ReportHeaderBand();
                if (_opts.PageBreakBeforeDataLog) rh.PageBreak = PageBreak.BeforeBand;

                float dlY = AddSectionBanner(rh, "PROCESS DETAIL", 8f, w);
                float[] dlWeights = { 1.45f, 0.9f, 1.0f, 1.3f, 1.55f };
                var (hTable, hRow) = StyledHeaderRow(dlY, w, 24f, dlWeights);
                SetCell(hRow.Cells[0], "DATE & TIME", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                SetCell(hRow.Cells[1], "ACTUAL RPM", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                SetCell(hRow.Cells[2], "ACTUAL TIME (MIN)", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                SetCell(hRow.Cells[3], "STAGES", DevExpress.XtraPrinting.TextAlignment.MiddleLeft);
                SetCell(hRow.Cells[4], "EVENT DESCRIPTION", DevExpress.XtraPrinting.TextAlignment.MiddleLeft);
                rh.Controls.Add(hTable);
                rh.HeightF = dlY + 24f;
                dlBand.Bands.Add(rh);

                var dd = new DetailBand { HeightF = 20f };
                var (dTable, dRow) = StyledDetailRow(w, 20f, dlWeights);
                BindCell(dRow.Cells[0], "Iif([IsPlaceholder], 'No process detail records', Iif(IsNullOrEmpty([Date]), '', [Date] + ' ' + [Time]))", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                BindCell(dRow.Cells[1], "[ActualRpmText]", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                BindCell(dRow.Cells[2], "[ActualTimeMinText]", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                BindCell(dRow.Cells[3], "[StageName]", DevExpress.XtraPrinting.TextAlignment.MiddleLeft);
                BindCell(dRow.Cells[4], "[EventDescription]", DevExpress.XtraPrinting.TextAlignment.MiddleLeft);
                dd.Controls.Add(dTable);
                dlBand.Bands.Add(dd);
                Bands.Add(dlBand);
            }

            // ---- Section 3: Trend Charts ----
            if (_reportOptions.IncludeTrendCharts && _opts.ShowTrendCharts)
            {
                AddStyledTrendChartsBand(w);
            }

            // ---- Section 4: Alarm Report ----
            if (_reportOptions.IncludeAlarms)
            {
                AddStyledAlarmsBand(w);
            }

            // ---- Section 5: Reason For Change ----
            if (_reportOptions.IncludeReasonForChange)
            {
                AddStyledReasonForChangeBand(w);
            }

            // ---- Section 6: Audit Report ----
            if (_reportOptions.IncludeAuditTrail)
            {
                AddStyledAuditBand(w);
            }

            AddCcsPageAndSignOffFooter(includeLegend: false);
        }

        // =====================================================================
        // FORMAT 3: CCS STANDARD (Full CCS Identity Header + Stages + DataLog + Alarms + Audit)
        // =====================================================================
        private void BuildCcsStandardLayout()
        {
            AddCcsCoverPageIfSelected("BATCH REPORT");

            var w = UsableWidth;
            var ph = CreateCcsHeaderBand("BATCH REPORT", out float topY);

            var hc = _opts.HeaderColumns ?? new ReportingOptions.ReportHeaderOptions();
            var lotExpr = "Iif(IsNullOrEmpty([LotNoText]), Iif(IsNull([LotNo]), '', [LotNo]), [LotNoText])";
            var ccsItems = new List<(string Label, string Expr, bool Visible)>
            {
                ("Equipment Name :", "[EquipmentName]", hc.ShowEquipmentName),
                ("From Date & Time :", "[BatchStartText]", hc.ShowStartTime),
                ("Equipment ID :", "[EquipmentId]", hc.ShowEquipmentId),
                ("To Date & Time :", "[BatchStopText]", hc.ShowEndTime),
                ("Recipe Name :", "[RecipeName]", _reportOptions.IncludeBatchSummary && hc.ShowRecipeName),
                ("Batch Number :", "[BatchId]", _reportOptions.IncludeBatchSummary && hc.ShowBatchNumber),
                ("Product Name :", "[ProductName]", _reportOptions.IncludeBatchSummary && hc.ShowProductName),
                ("Product Code :", "[ProductCode]", _reportOptions.IncludeBatchSummary && hc.ShowProductCode),
                ("Machine Model :", "[MachineModel]", _reportOptions.IncludeBatchSummary && hc.ShowMachineModel),
                ("Start User :", "[StartUser]", _reportOptions.IncludeBatchSummary && hc.ShowStartUser),
                ("End User :", "[EndUser]", _reportOptions.IncludeBatchSummary && hc.ShowEndUser),
                ("Batch Size :", "[BatchSize]", _reportOptions.IncludeBatchSummary && _opts.ShowBatchSize),
                ("Lot No :", lotExpr, _reportOptions.IncludeBatchSummary && _opts.ShowLotNo),
                ("Print Interval (Min) :", "[PrintIntervalMin]", _reportOptions.IncludeBatchSummary && hc.ShowPrintInterval),
                ("No. Of Stages :", "[NoOfStages]", _reportOptions.IncludeBatchSummary && hc.ShowNoOfStages),
            };
            float[] metaW = { 1.2f, 1.8f, 1.25f, 1.55f };
            var metaTable = CreateMetaTable(0f, topY, w, 21f);
            int rows = PopulateDynamicMetaGrid(metaTable, metaW, 21f, false, ReportTheme.ColumnHeader, ReportTheme.Body, ccsItems);
            if (rows > 0)
            {
                metaTable.SizeF = new SizeF(w, rows * 21f);
                ph.Controls.Add(metaTable);
                ph.HeightF = topY + rows * 21f + 8f;
            }
            else
            {
                ph.HeightF = topY + 4f;
            }
            Bands.Add(ph);

            if (_reportOptions.IncludeRecipeParameters)
            {
                var stagesBand = new DetailReportBand { DataMember = BatchReportDataSet.Tbl.BlenderStages };
                var rh = new ReportHeaderBand();
                float y = AddSectionBanner(rh, _opts.Sections.RecipeParametersTitle, 4f, w);
                float[] stW = { 0.8f, 2.0f, 0.9f, 0.9f, 0.9f, 0.9f };
                var (hTable, hRow) = StyledHeaderRow(y, w, 24f, stW);
                SetCell(hRow.Cells[0], "STAGE", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                SetCell(hRow.Cells[1], "PARAMETER / STAGE NAME", DevExpress.XtraPrinting.TextAlignment.MiddleLeft);
                SetCell(hRow.Cells[2], "SET RPM", DevExpress.XtraPrinting.TextAlignment.MiddleRight);
                SetCell(hRow.Cells[3], "ACTUAL RPM", DevExpress.XtraPrinting.TextAlignment.MiddleRight);
                SetCell(hRow.Cells[4], "SET TIME", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                SetCell(hRow.Cells[5], "ACTUAL TIME", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                rh.Controls.Add(hTable);
                rh.HeightF = y + 24f;
                stagesBand.Bands.Add(rh);

                var sd = new DetailBand { HeightF = 20f };
                var (dTable, dRow) = StyledDetailRow(w, 20f, stW);
                BindCell(dRow.Cells[0], "Iif([IsPlaceholder], '—', [StageNumber])", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                BindCell(dRow.Cells[1], "Iif([IsPlaceholder], 'No stage details', [StageName])", DevExpress.XtraPrinting.TextAlignment.MiddleLeft);
                BindCell(dRow.Cells[2], "[SetSpeedText]", DevExpress.XtraPrinting.TextAlignment.MiddleRight);
                BindCell(dRow.Cells[3], "[ActualSpeedText]", DevExpress.XtraPrinting.TextAlignment.MiddleRight);
                BindCell(dRow.Cells[4], "[SetTimeText]", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                BindCell(dRow.Cells[5], "[ActualTimeText]", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                sd.Controls.Add(dTable);
                stagesBand.Bands.Add(sd);
                Bands.Add(stagesBand);
            }

            if (_reportOptions.IncludeDataLog)
            {
                var dlBand = new DetailReportBand { DataMember = BatchReportDataSet.Tbl.DataLog };
                var rh = new ReportHeaderBand();
                if (_opts.PageBreakBeforeDataLog) rh.PageBreak = PageBreak.BeforeBand;
                float y = AddSectionBanner(rh, _opts.Sections.DataLogTitle, 8f, w);
                float[] dlW = { 0.9f, 0.8f, 0.85f, 0.85f, 0.95f, 1.15f, 1.3f };
                var (hTable, hRow) = StyledHeaderRow(y, w, 24f, dlW);
                SetCell(hRow.Cells[0], "DATE", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                SetCell(hRow.Cells[1], "TIME", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                SetCell(hRow.Cells[2], "SET RPM", DevExpress.XtraPrinting.TextAlignment.MiddleRight);
                SetCell(hRow.Cells[3], "ACT RPM", DevExpress.XtraPrinting.TextAlignment.MiddleRight);
                SetCell(hRow.Cells[4], "DURATION", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                SetCell(hRow.Cells[5], "STAGE", DevExpress.XtraPrinting.TextAlignment.MiddleLeft);
                SetCell(hRow.Cells[6], "STATUS / EVENT", DevExpress.XtraPrinting.TextAlignment.MiddleLeft);
                rh.Controls.Add(hTable);
                rh.HeightF = y + 24f;
                dlBand.Bands.Add(rh);

                var dd = new DetailBand { HeightF = 20f };
                var (dTable, dRow) = StyledDetailRow(w, 20f, dlW);
                BindCell(dRow.Cells[0], "Iif([IsPlaceholder], 'No datalog records', [Date])", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                BindCell(dRow.Cells[1], "[Time]", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                BindCell(dRow.Cells[2], "[SetBlenderSpeedText]", DevExpress.XtraPrinting.TextAlignment.MiddleRight);
                BindCell(dRow.Cells[3], "[ActualRpmText]", DevExpress.XtraPrinting.TextAlignment.MiddleRight);
                BindCell(dRow.Cells[4], "Iif(IsNullOrEmpty([BlendingTime]), [ActualTimeMinText], [BlendingTime])", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
                BindCell(dRow.Cells[5], "[StageName]", DevExpress.XtraPrinting.TextAlignment.MiddleLeft);
                BindCell(dRow.Cells[6], "Iif(IsNullOrEmpty([ProcessStatus]), [EventDescription], [ProcessStatus])", DevExpress.XtraPrinting.TextAlignment.MiddleLeft);
                dd.Controls.Add(dTable);
                dlBand.Bands.Add(dd);
                Bands.Add(dlBand);
            }

            if (_reportOptions.IncludeTrendCharts && _opts.ShowTrendCharts)
            {
                AddStyledTrendChartsBand(w);
            }

            if (_reportOptions.IncludeAlarms)
            {
                AddStyledAlarmsBand(w);
            }

            if (_reportOptions.IncludeReasonForChange)
            {
                AddStyledReasonForChangeBand(w);
            }

            if (_reportOptions.IncludeAuditTrail)
            {
                AddStyledAuditBand(w);
            }

            AddCcsPageAndSignOffFooter(includeLegend: false);
        }

        // =====================================================================
        // SHARED STYLED TREND CHARTS, REASON FOR CHANGE, ALARMS & AUDIT BANDS
        // =====================================================================
        private void AddStyledTrendChartsBand(float w)
        {
            _trendsWidth = w;
            _trendsReportBand = new DetailReportBand { DataMember = string.Empty };
            var rh = new ReportHeaderBand();
            rh.PageBreak = PageBreak.BeforeBand;
            float y = AddSectionBanner(rh, "TREND CHARTS", 8f, w);
            rh.HeightF = y;
            _trendsReportBand.Bands.Add(rh);

            _trendsDetailBand = new DetailBand { HeightF = 40f };
            _trendsReportBand.Bands.Add(_trendsDetailBand);
            Bands.Add(_trendsReportBand);
        }

        private void PopulateTrendCharts(BatchReportDataSet ds)
        {
            if (_trendsDetailBand == null || _trendsReportBand == null) return;
            _trendsDetailBand.Controls.Clear();

            var w = _trendsWidth > 0 ? _trendsWidth : UsableWidth;
            var colors = new[] { "#1976D2", "#D32F2F", "#388E3C", "#F57C00", "#7B1FA2", "#0097A7", "#E91E63", "#009688" };
            var defs = _opts.DynamicTrendCharts?.ToList() ?? new List<TrendChartDefinition>();

            var chartsToRender = new List<(string Title, string YAxisTitle, float Height, bool PageBreakBefore, string Source, List<(string TagSpec, string Label, List<SeriesPoint> Points, string ColorHex)> Series)>();

            foreach (var def in defs)
            {
                var srcMode = !string.IsNullOrWhiteSpace(def.Source) ? def.Source.Trim() : (_opts.TrendDataSource ?? "Auto");
                var seriesList = new List<(string TagSpec, string Label, List<SeriesPoint> Points, string ColorHex)>();
                int idx = 0;
                foreach (var tagSpec in def.Tags)
                {
                    if (string.IsNullOrWhiteSpace(tagSpec)) continue;
                    var pts = ExtractTrendSeriesPoints(ds, tagSpec.Trim(), srcMode, out var label);
                    seriesList.Add((tagSpec.Trim(), label, pts, colors[idx % colors.Length]));
                    idx++;
                }

                float h = def.Height > 0 ? def.Height : (_opts.TrendChartHeight > 0 ? _opts.TrendChartHeight : 450f);
                chartsToRender.Add((def.Title, !string.IsNullOrWhiteSpace(def.YAxisTitle) ? def.YAxisTitle : "Process Values", h, def.PageBreakBefore, srcMode, seriesList));
            }

            // If WinCC Historian / SQL Trends returned points that didn't match configured [TrendCharts] (or none configured),
            // auto-group distinct TrendPoints tags (4 series per chart) so Historian data always renders cleanly.
            bool anyConfiguredPoints = chartsToRender.Any(c => c.Series.Any(s => s.Points.Count > 0));
            if (!anyConfiguredPoints && ds.TrendPoints.Rows.Count > 0)
            {
                var distinctTags = ds.TrendPoints.Rows.Cast<DataRow>()
                    .Where(r => !r.Table.Columns.Contains("IsPlaceholder") || r["IsPlaceholder"] == DBNull.Value || !Convert.ToBoolean(r["IsPlaceholder"]))
                    .Select(r => Convert.ToString(r["Tag"])?.Trim())
                    .Where(t => !string.IsNullOrWhiteSpace(t))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                if (distinctTags.Count > 0)
                {
                    chartsToRender.Clear();
                    float defH = _opts.TrendChartHeight > 0 ? Math.Min(_opts.TrendChartHeight, 520f) : 450f;
                    for (int i = 0; i < distinctTags.Count; i += 4)
                    {
                        var chunk = distinctTags.Skip(i).Take(4).ToList();
                        var seriesList = new List<(string, string, List<SeriesPoint>, string)>();
                        int idx = 0;
                        foreach (var tag in chunk)
                        {
                            var pts = ExtractTrendSeriesPoints(ds, tag!, "WinCcArchive", out var label);
                            seriesList.Add((tag!, label, pts, colors[idx % colors.Length]));
                            idx++;
                        }
                        var title = distinctTags.Count <= 4
                            ? "WinCC Process Archive Trends"
                            : $"WinCC Process Archive Trends - Group {chartsToRender.Count + 1}";
                        chartsToRender.Add((title, "Process Values", defH, i > 0, "WinCcArchive", seriesList));
                    }
                }
            }

            bool hasAnyData = chartsToRender.Any(c => c.Series.Any(s => s.Points.Count > 0));
            if (!hasAnyData && chartsToRender.Count == 0)
            {
                if (!_opts.ShowEmptySections || IsAurobindo)
                {
                    _trendsReportBand.Visible = false;
                    return;
                }

                _trendsDetailBand.Controls.Add(Label(
                    string.IsNullOrWhiteSpace(_opts.NoDataText) ? "No trend data available" : _opts.NoDataText,
                    0f, 8f, w, 24f, ReportTheme.EmptyNotice, ReportTheme.Slate, null, TextAlignmentEx.MiddleCenter));
                _trendsDetailBand.HeightF = 40f;
                return;
            }

            float y = 8f;
            int rendered = 0;
            foreach (var cfg in chartsToRender)
            {
                if (rendered > 0 && cfg.PageBreakBefore)
                {
                    _trendsDetailBand.Controls.Add(new XRPageBreak { LocationF = new PointF(0f, y) });
                    y += 4f;
                }

                var chart = new XRChart
                {
                    LocationF = new PointF(0f, y),
                    SizeF = new SizeF(w, cfg.Height),
                    BorderColor = ReportTheme.Line,
                    Borders = BorderSide.All,
                    BackColor = Color.White
                };
                chart.Legend.Visibility = DefaultBoolean.True;
                chart.Legend.AlignmentHorizontal = LegendAlignmentHorizontal.Center;
                chart.Legend.AlignmentVertical = LegendAlignmentVertical.BottomOutside;

                if (!string.IsNullOrWhiteSpace(cfg.Title))
                {
                    chart.Titles.Add(new ChartTitle
                    {
                        Text = cfg.Title,
                        Font = ReportTheme.SectionHeading,
                        TextColor = ReportTheme.Navy
                    });
                }

                foreach (var s in cfg.Series)
                {
                    var series = new Series(s.Label, ViewType.Line)
                    {
                        ArgumentScaleType = ScaleType.DateTime,
                        ValueScaleType = ScaleType.Numerical,
                        LabelsVisibility = DefaultBoolean.False
                    };
                    if (series.View is LineSeriesView lv)
                    {
                        try { lv.Color = ColorTranslator.FromHtml(s.ColorHex); } catch { lv.Color = ReportTheme.Navy; }
                        lv.LineStyle.Thickness = 2;
                        lv.MarkerVisibility = DefaultBoolean.False;
                    }
                    if (s.Points.Count > 0)
                    {
                        series.Points.AddRange(s.Points.ToArray());
                    }
                    chart.Series.Add(series);
                }

                if (chart.Diagram is XYDiagram diagram)
                {
                    diagram.AxisX.Title.Text = "Process Time";
                    diagram.AxisX.Title.Visibility = DefaultBoolean.True;
                    diagram.AxisX.Label.Angle = -35;
                    diagram.AxisX.GridLines.Visible = false;
                    diagram.AxisX.DateTimeScaleOptions.MeasureUnit = DateTimeMeasureUnit.Second;
                    diagram.AxisX.DateTimeScaleOptions.GridAlignment = DateTimeGridAlignment.Minute;
                    diagram.AxisX.Label.TextPattern = "{A:" + (!string.IsNullOrWhiteSpace(_opts.TimeFormat) ? _opts.TimeFormat : "HH:mm:ss") + "}";
                    diagram.AxisX.WholeRange.Auto = true;
                    diagram.AxisX.VisualRange.Auto = true;

                    diagram.AxisY.Title.Text = cfg.YAxisTitle;
                    diagram.AxisY.Title.Visibility = DefaultBoolean.True;
                    diagram.AxisY.GridLines.Visible = true;
                    diagram.AxisY.WholeRange.Auto = true;
                }

                _trendsDetailBand.Controls.Add(chart);
                y += cfg.Height + 12f;
                rendered++;
            }

            _trendsDetailBand.HeightF = y + 4f;
        }

        private List<SeriesPoint> ExtractTrendSeriesPoints(
            BatchReportDataSet ds, string tagSpec, string sourceMode, out string displayLabel)
        {
            var points = new List<SeriesPoint>();
            displayLabel = tagSpec;

            var candidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { tagSpec };
            if (int.TryParse(tagSpec, out var vid))
            {
                candidates.Add($"Tag_{vid}");
                if (_opts.WinCcArchive.ValueIdToName.TryGetValue(vid, out var mapped) && !string.IsNullOrWhiteSpace(mapped))
                {
                    candidates.Add(mapped.Trim());
                    displayLabel = mapped.Trim();
                }
            }

            var desc = _opts.DescriptionFor(displayLabel);
            if (!string.IsNullOrWhiteSpace(desc) && !string.Equals(desc, displayLabel, StringComparison.OrdinalIgnoreCase))
            {
                displayLabel = desc;
            }

            bool allowArchive = !string.Equals(sourceMode, "DataLog", StringComparison.OrdinalIgnoreCase);
            bool allowDataLog = string.Equals(sourceMode, "Auto", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(sourceMode, "DataLog", StringComparison.OrdinalIgnoreCase);

            // 1. Read from ds.TrendPoints (WinCC Historian CC_SP_ReadTags / [Queries] Trends)
            if (allowArchive && ds.TrendPoints.Rows.Count > 0)
            {
                var matchedRows = ds.TrendPoints.Rows.Cast<DataRow>()
                    .Where(r =>
                    {
                        if (r.Table.Columns.Contains("IsPlaceholder") && r["IsPlaceholder"] != DBNull.Value && Convert.ToBoolean(r["IsPlaceholder"]))
                            return false;
                        var rowTag = Convert.ToString(r["Tag"])?.Trim();
                        return !string.IsNullOrWhiteSpace(rowTag) && candidates.Contains(rowTag!);
                    })
                    .ToList();

                var dated = new List<(DateTime Stamp, double Val)>();
                foreach (var r in matchedRows)
                {
                    if (r["Value"] == DBNull.Value) continue;
                    if (!double.TryParse(Convert.ToString(r["Value"], CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out var val))
                        continue;

                    DateTime? ptTime = null;
                    if (r.Table.Columns.Contains("TimeStamp") && r["TimeStamp"] != DBNull.Value)
                        ptTime = Convert.ToDateTime(r["TimeStamp"]);
                    else if (r.Table.Columns.Contains("TimeText") && r["TimeText"] != DBNull.Value)
                    {
                        var tt = Convert.ToString(r["TimeText"]);
                        if (DateTime.TryParse(tt, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt) ||
                            DateTime.TryParse(tt, CultureInfo.CurrentCulture, DateTimeStyles.None, out dt))
                            ptTime = dt;
                    }

                    if (ptTime.HasValue) dated.Add((ptTime.Value, val));
                }

                foreach (var item in dated.OrderBy(x => x.Stamp))
                {
                    points.Add(new SeriesPoint(item.Stamp, item.Val));
                }
            }

            // 2. Fallback to numeric columns in ds.DataLog when Source allows DataLog
            if (points.Count == 0 && allowDataLog && ds.DataLog.Rows.Count > 0)
            {
                DataColumn? matchCol = ds.DataLog.Columns.Cast<DataColumn>()
                    .FirstOrDefault(c => candidates.Contains(c.ColumnName));

                if (matchCol != null)
                {
                    var dated = new List<(DateTime Stamp, double Val)>();
                    foreach (DataRow r in ds.DataLog.Rows)
                    {
                        if (r.Table.Columns.Contains("IsPlaceholder") && r["IsPlaceholder"] != DBNull.Value && Convert.ToBoolean(r["IsPlaceholder"]))
                            continue;
                        if (r[matchCol] == DBNull.Value) continue;
                        if (!double.TryParse(Convert.ToString(r[matchCol], CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out var val))
                            continue;

                        DateTime? ptTime = null;
                        if (r.Table.Columns.Contains("Stamp") && r["Stamp"] != DBNull.Value)
                            ptTime = Convert.ToDateTime(r["Stamp"]);
                        else if (r.Table.Columns.Contains("Date") && r.Table.Columns.Contains("Time"))
                        {
                            var dtStr = $"{r["Date"]} {r["Time"]}".Trim();
                            if (DateTime.TryParse(dtStr, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt) ||
                                DateTime.TryParse(dtStr, CultureInfo.CurrentCulture, DateTimeStyles.None, out dt))
                                ptTime = dt;
                        }

                        if (ptTime.HasValue) dated.Add((ptTime.Value, val));
                    }

                    foreach (var item in dated.OrderBy(x => x.Stamp))
                    {
                        points.Add(new SeriesPoint(item.Stamp, item.Val));
                    }
                }
            }

            return points;
        }

        private void AddStyledReasonForChangeBand(float w)
        {
            var rfcBand = new DetailReportBand { DataMember = BatchReportDataSet.Tbl.ReasonsForChange };
            var rh = new ReportHeaderBand();
            if (_opts.PageBreakBeforeReasonForChange) rh.PageBreak = PageBreak.BeforeBand;

            float y = AddSectionBanner(rh, _opts.Sections.ReasonForChangeTitle, 8f, w);
            float[] rWeights = { 0.8f, 0.7f, 1.3f, 0.85f, 0.85f, 1.85f, 0.85f };
            var (hTable, hRow) = StyledHeaderRow(y, w, 24f, rWeights);
            SetCell(hRow.Cells[0], "DATE", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
            SetCell(hRow.Cells[1], "TIME", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
            SetCell(hRow.Cells[2], "PARAMETER", DevExpress.XtraPrinting.TextAlignment.MiddleLeft);
            SetCell(hRow.Cells[3], "OLD VALUE", DevExpress.XtraPrinting.TextAlignment.MiddleLeft);
            SetCell(hRow.Cells[4], "NEW VALUE", DevExpress.XtraPrinting.TextAlignment.MiddleLeft);
            SetCell(hRow.Cells[5], "REASON FOR CHANGE", DevExpress.XtraPrinting.TextAlignment.MiddleLeft);
            SetCell(hRow.Cells[6], "USER", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
            rh.Controls.Add(hTable);
            rh.HeightF = y + 24f;
            rfcBand.Bands.Add(rh);

            var rd = new DetailBand { HeightF = 20f };
            var (dTable, dRow) = StyledDetailRow(w, 20f, rWeights);
            BindCell(dRow.Cells[0], "Iif([IsPlaceholder], 'No changes recorded', [Date])", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
            BindCell(dRow.Cells[1], "[Time]", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
            BindCell(dRow.Cells[2], "[Parameter]", DevExpress.XtraPrinting.TextAlignment.MiddleLeft);
            BindCell(dRow.Cells[3], "[OldValue]", DevExpress.XtraPrinting.TextAlignment.MiddleLeft);
            BindCell(dRow.Cells[4], "[NewValue]", DevExpress.XtraPrinting.TextAlignment.MiddleLeft);
            BindCell(dRow.Cells[5], "[Reason]", DevExpress.XtraPrinting.TextAlignment.MiddleLeft);
            BindCell(dRow.Cells[6], "[User]", DevExpress.XtraPrinting.TextAlignment.MiddleCenter);
            rd.Controls.Add(dTable);
            rfcBand.Bands.Add(rd);

            Bands.Add(rfcBand);
        }
        private (XRTable table, XRTableRow row) CreateSectionHeaderRow(
            ReportHeaderBand rh, string title, float y, float w, float[] weights, bool useAurobindoStyle)
        {
            if (useAurobindoStyle)
            {
                var family = string.IsNullOrWhiteSpace(_opts.Theme?.FontFamily) ? "Arial" : _opts.Theme.FontFamily;
                var fSecHdr = new Font(family, 9f, FontStyle.Bold);
                var fBold = new Font(family, 8.5f, FontStyle.Bold);
                float boxW = 160f;
                rh.Controls.Add(AurobindoLabel(title, (w - boxW) / 2f, y + 6f, boxW, 20f, fSecHdr,
                    TextAlignmentEx.MiddleCenter, BorderSide.All));
                var (hTbl, hRow) = AurobindoTableRow(0f, y + 36f, w, 24f, weights, fBold, BorderSide.All);
                rh.Controls.Add(hTbl);
                rh.HeightF = y + 60f;
                return (hTbl, hRow);
            }

            float bannerBottom = AddSectionBanner(rh, title, y, w);
            var (sTbl, sRow) = StyledHeaderRow(bannerBottom, w, 24f, weights);
            rh.Controls.Add(sTbl);
            rh.HeightF = bannerBottom + 24f;
            return (sTbl, sRow);
        }

        private (XRTable table, XRTableRow row) CreateSectionDetailRow(
            float w, float[] weights, bool useAurobindoStyle)
        {
            if (useAurobindoStyle)
            {
                var family = string.IsNullOrWhiteSpace(_opts.Theme?.FontFamily) ? "Arial" : _opts.Theme.FontFamily;
                var fBody = new Font(family, 8.5f, FontStyle.Regular);
                return AurobindoTableRow(0f, 0f, w, 19f, weights, fBody, BorderSide.Left | BorderSide.Right | BorderSide.Bottom);
            }

            return StyledDetailRow(w, 20f, weights);
        }

        private void AddStyledAlarmsBand(float w, bool useAurobindoStyle = false)
        {
            var entries = (_opts.AlarmReportColumns ?? new ReportingOptions.AlarmReportColumnOptions()).GetActiveEntries();
            var weights = entries.ConvertAll(e => e.Weight).ToArray();
            var cols = entries.ConvertAll(e => (e.Header, e.Field, e.Centered));
            var title = useAurobindoStyle
                ? (string.IsNullOrWhiteSpace(_opts.Sections.AlarmsTitle) ? "Alarm Report" : _opts.Sections.AlarmsTitle)
                : _opts.Sections.AlarmsTitle;

            AddConfigurableSectionBand(
                BatchReportDataSet.Tbl.Alarms,
                title,
                "No alarm records",
                w,
                cols,
                weights,
                useAurobindoStyle,
                !useAurobindoStyle && _opts.PageBreakBeforeAlarms);
        }

        private void AddStyledAuditBand(float w, bool useAurobindoStyle = false)
        {
            var entries = (_opts.AuditColumns ?? new ReportingOptions.AuditColumnOptions()).GetActiveEntries();
            var weights = entries.ConvertAll(e => e.Weight).ToArray();
            var cols = entries.ConvertAll(e => (e.Header, e.Field, e.Centered));
            var title = useAurobindoStyle
                ? (string.IsNullOrWhiteSpace(_opts.Sections.AuditTitle) ? "Audit Report" : _opts.Sections.AuditTitle)
                : _opts.Sections.AuditTitle;

            AddConfigurableSectionBand(
                BatchReportDataSet.Tbl.AuditLogs,
                title,
                "No audit records",
                w,
                cols,
                weights,
                useAurobindoStyle,
                !useAurobindoStyle && _opts.PageBreakBeforeAudit);
        }

        private void AddConfigurableSectionBand(
            string dataMember,
            string title,
            string emptyText,
            float w,
            List<(string Header, string Field, bool Centered)> columns,
            float[] weights,
            bool useAurobindoStyle,
            bool pageBreakBefore)
        {
            var band = new DetailReportBand { DataMember = dataMember };
            var rh = new ReportHeaderBand { KeepTogether = true };
            if (pageBreakBefore) rh.PageBreak = PageBreak.BeforeBand;

            var (_, hRow) = CreateSectionHeaderRow(rh, title, 8f, w, weights, useAurobindoStyle);
            for (int i = 0; i < columns.Count; i++)
            {
                var align = columns[i].Centered
                    ? DevExpress.XtraPrinting.TextAlignment.MiddleCenter
                    : DevExpress.XtraPrinting.TextAlignment.MiddleLeft;
                SetCell(hRow.Cells[i], columns[i].Header, align);
            }
            band.Bands.Add(rh);

            float rowH = useAurobindoStyle ? 19f : 20f;
            var detail = new DetailBand { HeightF = rowH };
            var (dTable, dRow) = CreateSectionDetailRow(w, weights, useAurobindoStyle);
            dTable.ExpressionBindings.Add(new ExpressionBinding("BeforePrint", "Visible", $"Not [{BatchReportDataSet.Col.IsPlaceholder}]"));

            for (int i = 0; i < columns.Count; i++)
            {
                var cell = dRow.Cells[i];
                cell.CanGrow = true;
                cell.Multiline = true;
                var align = columns[i].Centered
                    ? DevExpress.XtraPrinting.TextAlignment.MiddleCenter
                    : DevExpress.XtraPrinting.TextAlignment.MiddleLeft;
                BindCell(cell, $"[{columns[i].Field}]", align);
            }
            detail.Controls.Add(dTable);

            var family = string.IsNullOrWhiteSpace(_opts.Theme?.FontFamily) ? "Arial" : _opts.Theme.FontFamily;
            var emptyLbl = new XRLabel
            {
                Text = emptyText,
                BoundsF = new RectangleF(0f, 0f, w, rowH),
                Font = useAurobindoStyle ? new Font(family, 8.5f, FontStyle.Italic) : ReportTheme.EmptyNotice,
                ForeColor = useAurobindoStyle ? Color.Black : ReportTheme.Slate,
                TextAlignment = DevExpress.XtraPrinting.TextAlignment.MiddleCenter,
                Borders = BorderSide.Left | BorderSide.Right | BorderSide.Bottom,
                BorderColor = useAurobindoStyle ? Color.Black : ReportTheme.Line,
                BorderWidth = 1f,
                BackColor = Color.White
            };
            emptyLbl.ExpressionBindings.Add(new ExpressionBinding("BeforePrint", "Visible", $"[{BatchReportDataSet.Col.IsPlaceholder}]"));
            detail.Controls.Add(emptyLbl);

            band.Bands.Add(detail);
            Bands.Add(band);
        }

        // =====================================================================
        // Table Helpers
        // =====================================================================
        private static XRTableCell MakeCell(string text, float weight, DevExpress.XtraPrinting.TextAlignment align,
            Font? font = null, Color? backColor = null)
        {
            var cell = new XRTableCell
            {
                Text = text,
                Weight = weight,
                TextAlignment = align,
                ForeColor = ReportTheme.Navy,
                Padding = new PaddingInfo(5, 5, 3, 3),
                Multiline = true
            };
            if (font != null) cell.Font = font;
            if (backColor is { } bg) cell.BackColor = bg;
            return cell;
        }

        private static int PopulateDynamicMetaGrid(
            XRTable table,
            float[] weights,
            float height,
            bool useAurobindoStyle,
            Font labelFont,
            Font valFont,
            List<(string Label, string Expr, bool Visible)> items)
        {
            var visible = items.Where(x => x.Visible).ToList();
            if (visible.Count == 0) return 0;

            table.BeginInit();
            int rows = AppendPairedRows(table, weights, height, useAurobindoStyle, labelFont, valFont, visible);
            table.EndInit();
            return rows;
        }

        private static int AppendPairedRows(
            XRTable table,
            float[] weights,
            float height,
            bool useAurobindoStyle,
            Font labelFont,
            Font valFont,
            List<(string Label, string Expr, bool Visible)> items)
        {
            var visible = items.Where(x => x.Visible).ToList();
            int rowCount = 0;
            for (int i = 0; i < visible.Count; i += 2)
            {
                var left = visible[i];
                var right = (i + 1 < visible.Count) ? visible[i + 1] : (Label: string.Empty, Expr: string.Empty, Visible: false);
                if (useAurobindoStyle)
                    AddAurobindoMetaPairRow(table, weights, height, labelFont, valFont, left.Label, left.Expr, right.Label, right.Expr);
                else
                    AddBoundMetaRow(table, weights, height, labelFont, valFont, left.Label, left.Expr, right.Label, right.Expr);
                rowCount++;
            }
            return rowCount;
        }

        private static void AddBoundMetaRow(XRTable table, float[] weights, float height, Font labelFont, Font valFont,
            string label1, string expr1, string label2, string expr2)
        {
            var row = new XRTableRow { HeightF = height };
            var c0 = MakeCell(label1, weights[0], DevExpress.XtraPrinting.TextAlignment.MiddleLeft, labelFont,
                string.IsNullOrWhiteSpace(label1) ? Color.White : ReportTheme.HeaderFill);
            var c1 = MakeCell(string.Empty, weights[1], DevExpress.XtraPrinting.TextAlignment.MiddleLeft, valFont, Color.White);
            if (!string.IsNullOrWhiteSpace(expr1)) c1.ExpressionBindings.Add(new ExpressionBinding("BeforePrint", "Text", expr1));
            var c2 = MakeCell(label2, weights[2], DevExpress.XtraPrinting.TextAlignment.MiddleLeft, labelFont,
                string.IsNullOrWhiteSpace(label2) ? Color.White : ReportTheme.HeaderFill);
            var c3 = MakeCell(string.Empty, weights[3], DevExpress.XtraPrinting.TextAlignment.MiddleLeft, valFont, Color.White);
            if (!string.IsNullOrWhiteSpace(expr2)) c3.ExpressionBindings.Add(new ExpressionBinding("BeforePrint", "Text", expr2));
            row.Cells.AddRange(new[] { c0, c1, c2, c3 });
            table.Rows.Add(row);
        }
    }
}
