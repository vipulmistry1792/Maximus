using System;



using System.Collections.Generic;



using System.Linq;



using DevExpress.Data.Linq.Helpers;



using DevExpress.Utils;



using DevExpress.XtraCharts;



using DevExpress.XtraPrinting;



using DevExpress.XtraReports.UI;



using Maximus.Reporting.WinCC.Configuration;



using Maximus.Reporting.WinCC.Data;



using System.Data;



using System.Drawing;



using System.Drawing.Printing;



using System.IO;



using static Maximus.Reporting.WinCC.Reports.ReportBuilderKit;







namespace Maximus.Reporting.WinCC.Reports;







/// <summary>



/// The built-in CCS roller-compactor batch report, laid out page for page to match the



/// real Fitzpatrick/Granules WinCC printout (docs/10-CCS-Batch-Report-Spec.md):



///



/// <list type="number">



///   <item><description><b>Cover</b> — FITZPATRICK logo / "BATCH REPORT" / site logo /



///   Site Name / Model / Serial Number / Equipment ID / "A Unit of IDEX Corporation"



///   footer, plus the Printed On/By/Page strip.</description></item>



///   <item><description><b>Repeating page header</b> — FITZPATRICK logo left, a 7-row



///   Recipe Name / Product Name / User Start / User End / Batch Number / Batch Start /



///   Batch Stop identity table right, on every content page.</description></item>



///   <item><description><b>Recipe Parameters</b> — Parameter Name / Start Value / End



///   Value, ~130 rows, from <c>Parameters</c> joined to <c>EquipmentSettings</c>.</description></item>



///   <item><description><b>Batch Alarms</b> — Date / Time / Type / Status / Message text,



///   with the C/G/QS/CG legend printed once at the end of the section.</description></item>



///   <item><description><b>Batch DataLog</b> — per-sample AMP/RPM columns for the visible



///   drives (per <c>ReportingOptions.MachineProfiles</c>) plus Roll Force / Roll Gap.</description></item>



///   <item><description><b>Audit Logs</b> — Date / Time / TargetName / Old Value / New



///   Value / User.</description></item>



///   <item><description><b>Five fixed trend pages</b> — Load Trends, Speed Trends, Roll



///   Gap, Roll Gap Control, Roll Force, each built straight from the DataLog rows behind



///   Section 3 so the table and the charts never disagree.</description></item>



///   <item><description><b>Sign-off</b> — Checked By / Verified By, last page.</description></item>



/// </list>



///



/// <para><b>Empty sections still print.</b> The document binds to a



/// <see cref="BatchReportDataSet"/> whose detail tables are guaranteed to hold at least



/// one row — a placeholder flagged <c>IsPlaceholder</c>. Each section therefore always



/// renders its title, its column headers and a single centred "no data" line, exactly



/// like the legacy report whose Batch Alarms page prints its header on a batch that



/// raised no alarms. Set <c>Ccs:Reporting:ShowEmptySections=false</c> to suppress empty



/// sections entirely instead.</para>



///



/// <para><b>Data sources.</b> The Batch Alarms and Batch DataLog sections come from the



/// CCS database on the local clock; the Audit Logs section comes from the separate WinCC



/// audit database with the configured -330 minute shift. All windowed on the same batch



/// start/end. See docs/02-Data-Sources-And-TimeZones.md.</para>



/// </summary>



public sealed class BatchReportDocument : XtraReport



{



    private readonly ReportingOptions _opts;



    private readonly string _recipeType;



    private readonly float _content;   // usable content width in report units (1/100 in)







    private DetailBand _infoDetail = null!;



    private DetailReportBand _recipeParamBand = null!;



    private DetailReportBand _alarmBand = null!;



    private DetailReportBand _reasonBand = null!;



    private DetailReportBand _dataLogBand = null!;



    private DetailReportBand _auditBand = null!;



    private DetailReportBand _chartsBand = null!;



    private DetailBand _chartsDetail = null!;



    private ReportFooterBand _reportFooter = null!;



    private PageFooterBand _pageFooter = null!;







    // ---- cover page ----



    private XRLabel _coverSite = null!;



    private XRLabel _coverModel = null!;



    private XRLabel _coverSerial = null!;



    private XRLabel _coverEquipmentId = null!;



    private XRLabel _coverFooter = null!;



    private XRLabel _coverPrintedStrip = null!;











    // ---- repeating page header (batch identity table) ----



    private XRTableCell _hdrRecipeName = null!;



    private XRTableCell _hdrProductName = null!;



    private XRTableCell _hdrUserStart = null!;



    private XRTableCell _hdrUserEnd = null!;



    private XRTableCell _hdrBatchNumber = null!;



    private XRTableCell _hdrBatchStart = null!;



    private XRTableCell _hdrBatchStop = null!;



    private XRTableCell _hdrBatchSize = null!;



    private XRTableCell _hdrLotNo = null!;
    private XRTableCell _hdrSerialNumber = null!;



    private XRLabel _hdrCompany = null!;



    private XRLabel _hdrModel = null!;



    private XRLabel _hdrEquipment = null!;



    private XRLabel _hdrSerial = null!;



    private XRLabel _hdrPrintedBy = null!;



    private XRLabel _hdrSignOff = null!;



    private XRLabel _hdrPrintDate = null!;



    private XRTableCell _hdrDuration = null!;











    // ---- every-page footer strip ----



    private XRLabel _pageFooterPrinted = null!;







    // ---- sign-off ----



    private XRLabel _signCheckedBy = null!;



    private XRLabel _signVerifiedBy = null!;



    private XRLabel _footerProvenance = null!;



    private readonly ReportOptions _reportOptions;







    public BatchReportDocument(string recipeType,ReportingOptions opts,ReportOptions reportOptions)



    {



        _opts = opts;



        _reportOptions = reportOptions ?? ReportOptions.Default;



        _recipeType = string.IsNullOrWhiteSpace(recipeType) ? "Batch" : recipeType;



        _opts = opts;







        var letter = opts != null && string.Equals(opts.PageSize, "Letter", StringComparison.OrdinalIgnoreCase);



        PaperKind = letter ? System.Drawing.Printing.PaperKind.Letter : System.Drawing.Printing.PaperKind.A4;



        Landscape = false;



        var t = opts.Theme ?? new ReportingOptions.ThemeOptions();



            Margins = new Margins(



                t.MarginLeft > 0 ? t.MarginLeft : 40,



                t.MarginRight > 0 ? t.MarginRight : 40,



                t.MarginTop > 0 ? t.MarginTop : 40,



                t.MarginBottom > 0 ? t.MarginBottom : 40);



        var pageWidth = letter ? 850f : 827f;      // 8.5in / 8.27in in 1/100 inch



        _content = pageWidth - Margins.Left - Margins.Right;







        Font = ReportTheme.Body;



        RollPaper = false;



        DisplayName = $"{_recipeType} Batch Report";



        VerticalContentSplitting = VerticalContentSplitting.Smart;







        BuildBands();



        ApplyReportOptions();



    }







    // ================================================================ binding



    /// <summary>



    /// Binds the report to the batch's flattened dataset. The dataset is built by



    /// <see cref="BatchReportDataSetBuilder"/> and is the same instance the Crystal



    /// hand-off writes out, so what previews here is what a Crystal layout will print.



    /// </summary>



    public void Bind(BatchReportModel model)



    {



        var ds = model.DataSet ?? BatchReportDataSetBuilder.Build(model, _opts);



        Bind(ds);



    }







    public void Bind(BatchReportDataSet ds)



    {



        DataSource = ds;



        DataMember = BatchReportDataSet.Tbl.BatchHeader;



        System.Diagnostics.Debug.Assert(_recipeParamBand != null);



        BindSection(_recipeParamBand, ds, BatchReportDataSet.Tbl.RecipeParameters);



        BindSection(_dataLogBand, ds, BatchReportDataSet.Tbl.DataLog);



        BindSection(_alarmBand, ds, BatchReportDataSet.Tbl.Alarms);







        BindSection(_auditBand, ds, BatchReportDataSet.Tbl.AuditLogs);



        BindSection(_reasonBand,ds,BatchReportDataSet.Tbl.ReasonsForChange);



        FillStaticHeader(ds);



        //BindSection(_trends);







                    _chartsBand.Visible = _reportOptions.IncludeTrendCharts



                && _opts.ShowTrendCharts



                && (!ds.IsEmpty(BatchReportDataSet.Tbl.DataLog) || !ds.IsEmpty(BatchReportDataSet.Tbl.TrendPoints));







            if (_opts.ShowTrendCharts && _reportOptions.IncludeTrendCharts)



                RebuildDynamicTrendCharts(ds);







        if (_opts.DraftWatermarkUntilApproved && !IsApproved(ds))



            ApplyDraftWatermark();



    }







    private static bool IsApproved(BatchReportDataSet ds)



    {



        var approved = ds.HeaderString("ApprovedBy");



        return !string.IsNullOrWhiteSpace(approved) &&



               !approved!.Equals("Pending", StringComparison.OrdinalIgnoreCase);



    }







    /// <summary>



    /// Points a section at its table and decides whether it prints at all. Because the



    /// dataset always carries a placeholder row, an empty section still renders its



    /// title, headers and "no data" line unless the site turned that off.



    /// </summary>



    //private void BindSection(DetailReportBand band, BatchReportDataSet ds, string table)



    //{



    //    band.DataSource = ds;



    //    band.DataMember = table;



    //    band.Visible = _opts.ShowEmptySections || !ds.IsEmpty(table);



    //}



    private void BindSection(



        DetailReportBand band,



        BatchReportDataSet ds,



        string table)



    {



        band.DataSource = ds;



        band.DataMember = table;







        bool hasData = _opts.ShowEmptySections || !ds.IsEmpty(table);







        // preserve ReportOptions selection



        band.Visible = band.Visible && hasData;



    }



    /// <summary>



    /// The cover page and the repeating page header are constant for the whole report, so



    /// their text is assigned once here rather than via expression bindings. Page headers



    /// sit outside the detail iteration, and assigning them directly removes any



    /// dependency on which record happens to be current when a page is composed.



    /// </summary>



    private void FillStaticHeader(BatchReportDataSet ds)



    {



        string V(string col) => ds.HeaderString(col) ?? string.Empty;







        // ---- cover page (docs/10 "Cover page") ----



        _coverSite.Text = V("SiteName");



        _coverModel.Text = $"{_opts.PageHeaderModelCaption} : {_opts.MachineModel}";



        _coverSerial.Text = $"Serial Number : {_opts.SerialNumber}";



        _coverEquipmentId.Text = $"EQUIPMENT ID : {_opts.EquipmentId}";



        _coverFooter.Text = _opts.FooterText;



        var printedBy = !string.IsNullOrWhiteSpace(V("PrintedBy"))
            ? V("PrintedBy")
            : (!string.IsNullOrWhiteSpace(V("GeneratedBy"))
                ? V("GeneratedBy")
                : Environment.UserName);

        var printDateText = !string.IsNullOrWhiteSpace(V("PrintDateText"))
            ? V("PrintDateText")
            : DateTime.Now.ToString(_opts.DateTimeFormat, System.Globalization.CultureInfo.InvariantCulture);

        _coverPrintedStrip.Text = $"Printed On: {printDateText}    Printed By: {printedBy}    Page: 1";







        // ---- repeating page header, batch-identity table (docs/10 "Repeating page header") ----



        _hdrRecipeName.Text = V("RecipeName");



        _hdrProductName.Text = V("ProductName");



        _hdrUserStart.Text = V("StartUser");



        _hdrUserEnd.Text = V("EndUser");



        _hdrBatchNumber.Text = V("BatchId");



        _hdrBatchStart.Text = !string.IsNullOrWhiteSpace(V("StartTimeText")) ? V("StartTimeText") : V("BatchStartText");



        _hdrBatchStop.Text = !string.IsNullOrWhiteSpace(V("EndTimeText")) ? V("EndTimeText") : V("BatchStopText");



        if (_hdrBatchSize != null) _hdrBatchSize.Text = V("BatchSize");



        if (_hdrLotNo != null) _hdrLotNo.Text = V("LotNo");



        if (_hdrDuration != null) _hdrDuration.Text = !string.IsNullOrWhiteSpace(V("Duration")) ? V("Duration") : V("TotalTime");
        if (_hdrSerialNumber != null) _hdrSerialNumber.Text = !string.IsNullOrWhiteSpace(V("SerialNumber")) ? V("SerialNumber") : (_opts.SerialNumber ?? string.Empty);



        // ---- every-page footer strip: Printed On / Printed By / Page n of N ----



        _pageFooterPrinted.Text = $"Printed On: {printDateText}    Printed By: {printedBy}";







        // ---- sign-off page ----



        var checkedBy = V("CheckedBy");



        var approvedBy = V("ApprovedBy");



        _signCheckedBy.Text = $"Checked By: {(string.IsNullOrWhiteSpace(checkedBy) || checkedBy == "Pending" ? string.Empty : checkedBy)}";



       _signVerifiedBy.Text = $"Verified By: {(string.IsNullOrWhiteSpace(approvedBy) || approvedBy == "Pending" ? string.Empty : approvedBy)}";



    }







    /// <summary>The "Printed On: {time} {date}   Printed By: {user}   Page: n of N" strip



    /// text. The cover page prints a static "Page: 1 of N" (its own page number is fixed);



    /// content pages use the live <see cref="XRPageInfo"/> control instead — see



    /// <see cref="BuildPageFooter"/>.</summary>



    private static string PrintedStripText(Func<string, string> v, int page)
    {
        var printedBy = !string.IsNullOrWhiteSpace(v("PrintedBy"))
            ? v("PrintedBy")
            : (!string.IsNullOrWhiteSpace(v("GeneratedBy"))
                ? v("GeneratedBy")
                : Environment.UserName);
        var printDateText = !string.IsNullOrWhiteSpace(v("PrintDateText"))
            ? v("PrintDateText")
            : DateTime.Now.ToString("dd.MM.yyyy HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);
        return $"Printed On: {printDateText}    Printed By: {printedBy}    Page: {page}";
    }







    private void ApplyDraftWatermark()



    {



        Watermark.Text = "DRAFT \u2013 NOT APPROVED";



        Watermark.Font = new Font(ReportTheme.FontFamily, 54f, FontStyle.Bold);



        Watermark.ForeColor = Color.FromArgb(235, 235, 235);



        Watermark.TextTransparency = 235;



        Watermark.TextDirection = DevExpress.XtraPrinting.Drawing.DirectionMode.BackwardDiagonal;



        Watermark.ShowBehind = true;



        Watermark.PageRange = "1-9999";



    }







    // ================================================================ band assembly



    private void BuildBands()



    {



        Bands.Add(new TopMarginBand { HeightF = 20 });







        Bands.Add(BuildCoverBand());



        Bands.Add(BuildPageHeader());







        _infoDetail = BuildInfoDetail();



        Bands.Add(_infoDetail);                 // the ONLY top-level Detail-kind band







        _recipeParamBand = BuildRecipeParametersBand();   // Level 0 — docs/10 §1



        _dataLogBand = BuildDataLogBand();                // Level 2 — docs/10 §3



        _alarmBand = BuildAlarmsBand();                   // Level 1 — docs/10 §2



        _reasonBand = BuildReasonForChangeBand();



        _auditBand = BuildAuditBand();                    // Level 3 — docs/10 §4



       _chartsBand = BuildTrendChartsBand();             // Level 4 — docs/10 "Trend charts"







        Bands.Add(_recipeParamBand);



        Bands.Add(_dataLogBand);



        Bands.Add(_alarmBand);



        







        Bands.Add(_reasonBand);



        Bands.Add(_auditBand);



        Bands.Add(_chartsBand);







        _reportFooter = BuildReportFooter();



        Bands.Add(_reportFooter);







        _pageFooter = BuildPageFooter();



        Bands.Add(_pageFooter);



            var coverBand = Bands["CoverBand"] as ReportHeaderBand;







            if (coverBand != null)



                coverBand.Visible = _reportOptions.IncludeCoverPage;







            _infoDetail.Visible =



                _reportOptions.IncludeBatchSummary;







            _recipeParamBand.Visible =



                _reportOptions.IncludeRecipeParameters;







            _dataLogBand.Visible =



                _reportOptions.IncludeDataLog;







            _alarmBand.Visible =



                _reportOptions.IncludeAlarms;







            _reasonBand.Visible =



                _reportOptions.IncludeReasonForChange;







            _auditBand.Visible =



                _reportOptions.IncludeAuditTrail;







            // Uncomment when charts are added



            // _chartsBand.Visible =



            //     _reportOptions.IncludeTrendCharts;







            _reportFooter.Visible =



                _reportOptions.IncludeElectronicSignatures;



        var bottomMargin = _opts.Theme != null && _opts.Theme.MarginBottom > 0 ? _opts.Theme.MarginBottom : 40;



            Bands.Add(new BottomMarginBand { HeightF = bottomMargin });



    }



    private DetailReportBand BuildRecipeParametersBand()



    {



        var headers = new[]



        {



        "Parameter Name",



        "Start Value",



        "End Value"



    };







        var weights = new[]



        {



        4.0f,



        1.5f,



        1.5f



    };







        var fields = new[]



        {



        "Name",



        "StartValue",



        "EndValue"



    };







        var aligns = new[]



        {



        DevExpress.XtraPrinting.TextAlignment.MiddleLeft,



        DevExpress.XtraPrinting.TextAlignment.MiddleCenter,



        DevExpress.XtraPrinting.TextAlignment.MiddleCenter



    };







        return BuildTableSection(



            name: "DetailReport_RecipeParameters",



            level: 0,



            title: "Recipe Parameters",



            pageBreakBefore: true,



            headers: headers,



            weights: weights,



            fields: fields,



            aligns: aligns,



            numericSrColumn: -1);



    }



    // ---------------------------------------------------------------- cover



    /// <summary>



    /// Page 1: the identity cover. Printed by a ReportHeaderBand with a page break after



    /// it, and the page header/footer are suppressed on this page so it stands alone —



    /// which is why "Page No. 2 of 10" appears on the first content page, matching the



    /// legacy printouts.



    /// </summary>



    private ReportHeaderBand BuildCoverBand()



    {



        var band = new ReportHeaderBand



        {



            HeightF = _opts.PrintCoverPage ? 560 : 0,



            Visible = _opts.PrintCoverPage,



            PageBreak = _opts.PrintCoverPage ? PageBreak.AfterBand : PageBreak.None,



            Name = "CoverBand",



        };







        // FITZPATRICK brand logo (LogoPath), centred.



        var coverH = _opts.LogoCoverHeight <= 0 ? 70f : _opts.LogoCoverHeight;



        var coverW = _opts.LogoCoverWidth <= 0 ? 260f : _opts.LogoCoverWidth;



        var y = 30f;



        if (ReportLogo.PictureBox(_opts.LogoPath, 0, y, coverH, coverW) is { } brandLogo)



        {



            brandLogo.LeftF = (_content - brandLogo.WidthF) / 2f;



            band.Controls.Add(brandLogo);



            y += coverH + 30;



        }



        else



        {



            y += 20;



        }







        var coverHeading = string.IsNullOrWhiteSpace(_recipeType) ? "BATCH REPORT" : $"{_recipeType.ToUpperInvariant()} REPORT";



            band.Controls.Add(Label(coverHeading, 0, y, _content, 28,



            ReportTheme.CoverTitle, ReportTheme.Navy, null, TextAlignmentEx.MiddleCenter));



        y += 60;







        // Secondary/customer logo (e.g. GRANULES), optional — same asset slot as the site



        // logo used elsewhere; a site without one simply skips the gap.



        var secondaryLogo = !string.IsNullOrWhiteSpace(_opts.CustomerLogoPath)



            ? _opts.CustomerLogoPath



            : _opts.SecondaryLogoPath;







        if (!string.IsNullOrWhiteSpace(secondaryLogo) &&



            !string.Equals(secondaryLogo.Trim(), _opts.LogoPath?.Trim(), StringComparison.OrdinalIgnoreCase) &&



            ReportLogo.PictureBox(secondaryLogo, 0, y, 60f, 220f) is { } customerLogo)



        {



            customerLogo.LeftF = (_content - customerLogo.WidthF) / 2f;



            band.Controls.Add(customerLogo);



            y += 90;



        }



        else



        {



            y += 20;



        }







        _coverSite = Label(string.Empty, 0, y, _content, 22,



            ReportTheme.CoverLine, ReportTheme.Navy, null, TextAlignmentEx.MiddleCenter);



        band.Controls.Add(_coverSite);



        y += 30;







        _coverModel = Label(string.Empty, 0, y, _content, 20,



            ReportTheme.CoverLine, ReportTheme.Navy, null, TextAlignmentEx.MiddleCenter);



        band.Controls.Add(_coverModel);



        y += 26;







        _coverSerial = Label(string.Empty, 0, y, _content, 20,



            ReportTheme.CoverLine, ReportTheme.Navy, null, TextAlignmentEx.MiddleCenter);



        band.Controls.Add(_coverSerial);



        y += 26;







        _coverEquipmentId = Label(string.Empty, 0, y, _content, 20,



            ReportTheme.CoverLine, ReportTheme.Navy, null, TextAlignmentEx.MiddleCenter);



        band.Controls.Add(_coverEquipmentId);







        // Footer: "A Unit of IDEX Corporation" + the Printed On/By/Page strip, pinned near



        // the bottom of the cover band (the page footer band is suppressed on this page).



        var footerY = band.HeightF - 60;



        _coverFooter = Label(string.Empty, 0, footerY, _content, 18,



            ReportTheme.ColumnHeader, ReportTheme.Navy, null, TextAlignmentEx.MiddleCenter);



        band.Controls.Add(_coverFooter);







        band.Controls.Add(Rule(0, footerY + 22, _content, ReportTheme.Line, 1f));







        _coverPrintedStrip = Label(string.Empty, 0, footerY + 26, _content, 14,



            ReportTheme.Footer, ReportTheme.Slate, null, TextAlignmentEx.MiddleCenter);



        band.Controls.Add(_coverPrintedStrip);







        return band;



    }







    // ---------------------------------------------------------------- page header



    //private PageHeaderBand BuildPageHeader()



    //{



    //    var band = new PageHeaderBand



    //    {



    //        HeightF = 190,



    //        PrintOn = PrintOnPages.NotWithReportHeader,



    //        Name = "IdentityHeader"



    //    };







    //    // The logo sits in the identity strip, left of the company/model lines. Reserving the



    //    // width up front (0 when no logo is configured) means the text below shifts right only



    //    // when there is actually something to shift around — a site without a logo keeps the



    //    // original full-width layout rather than printing an empty gutter.



    //    var logoH = _opts.LogoHeaderHeight <= 0 ? 28f : _opts.LogoHeaderHeight;



    //    const float logoMaxW = 110f;



    //    var logoW = _opts.ShowLogoInPageHeader



    //        ? ReportLogo.ReservedWidth(_opts, logoH, logoMaxW)



    //        : 0f;







    //    if (logoW > 0f && ReportLogo.PictureBox(_opts, 0, 1, logoH, logoMaxW) is { } pic)



    //        band.Controls.Add(pic);







    //    var third = _content / 3f;



    //    var leftW = third * 1.15f - logoW;







    //    //_hdrCompany = Label(string.Empty, logoW, 0, leftW, 13, ReportTheme.Footer, ReportTheme.Navy);



    //    //_hdrCompany = Label(string.Empty, 0, 0, _content, 18,



    //    //   ReportTheme.ColumnHeader, ReportTheme.Navy, null, TextAlignmentEx.MiddleCenter);



    //    //_hdrModel = Label(string.Empty, logoW, 14, leftW, 13, ReportTheme.Footer, ReportTheme.Navy);



    //    //band.Controls.Add(_hdrCompany);



    //    //band.Controls.Add(_hdrModel);







    //    //band.Controls.Add(Label("Batch Report", third * 1.15f, 2, third * 0.7f, 20,



    //    //    ReportTheme.PageTitle, ReportTheme.Navy, null, TextAlignmentEx.MiddleCenter));







    //    //_hdrSerial = Label(string.Empty, third * 1.85f, 0, _content - third * 1.85f, 13,



    //    //    ReportTheme.Footer, ReportTheme.Navy, null, TextAlignmentEx.MiddleRight);



    //    //_hdrEquipment = Label(string.Empty, third * 1.85f, 14, _content - third * 1.85f, 13,



    //    //    ReportTheme.Footer, ReportTheme.Navy, null, TextAlignmentEx.MiddleRight);



    //    //band.Controls.Add(_hdrSerial);



    //    //band.Controls.Add(_hdrEquipment);







    //    //band.Controls.Add(Rule(0, 30, _content, ReportTheme.Navy, 1f));







    //    //_hdrPrintedBy = Label(string.Empty, 0, 34, _content * 0.6f, 13, ReportTheme.Footer, ReportTheme.Slate);



    //    //band.Controls.Add(_hdrPrintedBy);







    //    //band.Controls.Add(new XRPageInfo



    //    //{



    //    //    PageInfo = DevExpress.XtraPrinting.PageInfo.NumberOfTotal,



    //    //    Format = "Page No. {0} of {1}",



    //    //    LocationF = new PointF(_content * 0.6f, 34),



    //    //    SizeF = new SizeF(_content * 0.4f, 13),



    //    //    Font = ReportTheme.Footer,



    //    //    ForeColor = ReportTheme.Slate,



    //    //    TextAlignment = DevExpress.XtraPrinting.TextAlignment.MiddleRight,



    //    //});







    //    //_hdrSignOff = Label(string.Empty, 0, 48, _content, 13, ReportTheme.Footer, ReportTheme.Slate);



    //    //band.Controls.Add(_hdrSignOff);



















    //    //_hdrPrintDate = Label(string.Empty, 0, 61, _content, 13, ReportTheme.Footer, ReportTheme.Slate);



    //    //band.Controls.Add(_hdrPrintDate);







    //    //band.Controls.Add(Rule(0, 76, _content, ReportTheme.Line, 1f));



    //    float y = 82f;







    //    XRTable table = new XRTable



    //    {



    //        LocationF = new PointF(0, y),



    //        SizeF = new SizeF(_content, 98),



    //        Borders = DevExpress.XtraPrinting.BorderSide.All



    //    };







    //    table.BeginInit();







    //    XRTableRow Row(string caption, out XRTableCell value)



    //    {



    //        var r = new XRTableRow();







    //        r.Cells.Add(new XRTableCell



    //        {



    //            Text = caption,



    //            WidthF = 140,



    //            Font = ReportTheme.ColumnHeader



    //        });







    //        value = new XRTableCell



    //        {



    //            Font = ReportTheme.Body



    //        };







    //        r.Cells.Add(value);







    //        return r;



    //    }







    //    table.Rows.Add(Row("Recipe Name", out _hdrRecipeName));



    //    table.Rows.Add(Row("Product Name", out _hdrProductName));



    //    table.Rows.Add(Row("Start User", out _hdrUserStart));



    //    table.Rows.Add(Row("End User", out _hdrUserEnd));



    //    table.Rows.Add(Row("Batch Number", out _hdrBatchNumber));



    //    table.Rows.Add(Row("Batch Start", out _hdrBatchStart));



    //    table.Rows.Add(Row("Batch Stop", out _hdrBatchStop));







    //    table.EndInit();







    //    band.Controls.Add(table);



    //    return band;



    //}



    private PageHeaderBand BuildPageHeader()



    {



        var showLogo = _opts.ShowLogoInPageHeader;



        var logoWidth = showLogo ? (_opts.LogoHeaderWidth <= 0 ? 110f : _opts.LogoHeaderWidth) : 0f;



        var logoHeight = showLogo ? (_opts.LogoHeaderHeight <= 0 ? 45f : _opts.LogoHeaderHeight) : 0f;







        var dividerY = Math.Max(logoHeight + 10f, 55f);







        bool showBatchSize = _opts.ShowBatchSize;



        bool showLotNo = _opts.ShowLotNo;



        bool hasBottomRow = showBatchSize || showLotNo;



        int rowCount = (hasBottomRow ? 5 : 4) + 1;



        float tableHeight = rowCount * 21f;







        var band = new PageHeaderBand



        {



            HeightF = dividerY + 10f + tableHeight + 10f,



            PrintOn = PrintOnPages.NotWithReportHeader,



            Name = "IdentityHeader"



        };







        bool hasLeft = false;



        bool hasRight = false;







        if (showLogo)



        {



            // Left logo



            if (Logo(_opts.LeftLogoPath, 0, 5, logoWidth, logoHeight) is { } leftLogo)



            {



                band.Controls.Add(leftLogo);



                hasLeft = true;



            }







            // Right logo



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



            "BATCH REPORT",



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



            _opts.SiteName,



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



            SizeF = new SizeF(_content, tableHeight),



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







            row.Cells.Add(new XRTableCell



            {



                Text = leftCaption,



                WidthF = 110,



                Font = ReportTheme.ColumnHeader,



                BackColor = string.IsNullOrWhiteSpace(leftCaption) ? Color.White : Color.FromArgb(240, 240, 240)



            });







            leftValue = new XRTableCell



            {



                Font = ReportTheme.Body



            };







            row.Cells.Add(leftValue);







            row.Cells.Add(new XRTableCell



            {



                Text = rightCaption,



                WidthF = 110,



                Font = ReportTheme.ColumnHeader,



                BackColor = string.IsNullOrWhiteSpace(rightCaption) ? Color.White : Color.FromArgb(240, 240, 240)



            });







            rightValue = new XRTableCell



            {



                Font = ReportTheme.Body



            };







            row.Cells.Add(rightValue);







            return row;



        }







        table.Rows.Add(AddRow("Recipe Name", out _hdrRecipeName,



                              "Batch Number", out _hdrBatchNumber));



        table.Rows.Add(AddRow("Product Name", out _hdrProductName,



                              "Batch Start", out _hdrBatchStart));



        table.Rows.Add(AddRow("Start User", out _hdrUserStart,



                              "Batch Stop", out _hdrBatchStop));



        table.Rows.Add(AddRow("End User", out _hdrUserEnd,



                              "Duration", out _hdrDuration));







        table.Rows.Add(AddRow("Machine Serial No", out _hdrSerialNumber, string.Empty, out _));

        if (hasBottomRow)



        {



            string leftCap = showBatchSize ? "Batch Size" : string.Empty;



            string rightCap = showLotNo ? "Lot No" : string.Empty;







            table.Rows.Add(AddRow(



                leftCap, out var bsCell,



                rightCap, out var lotCell));







            _hdrBatchSize = showBatchSize ? bsCell : null!;



            _hdrLotNo = showLotNo ? lotCell : null!;



        }



        else



        {



            _hdrBatchSize = null!;



            _hdrLotNo = null!;



        }







        table.EndInit();







        band.Controls.Add(table);







        return band;



    }



    //private PageHeaderBand BuildPageHeader()



    //{



    //    var band = new PageHeaderBand



    //    {



    //        HeightF = 80,



    //        PrintOn = PrintOnPages.NotWithReportHeader,



    //        Name = "IdentityHeader",



    //    };







    //    const float colW3 = 0f;



    //    var third = _content / 3f;







    //    _hdrCompany = Label(string.Empty, 0, 0, third * 1.15f, 13, ReportTheme.Footer, ReportTheme.Navy);



    //    _hdrModel = Label(string.Empty, 0, 14, third * 1.15f, 13, ReportTheme.Footer, ReportTheme.Navy);



    //    band.Controls.Add(_hdrCompany);



    //    band.Controls.Add(_hdrModel);







    //    band.Controls.Add(Label("Batch Report", third * 1.15f + colW3, 2, third * 0.7f, 20,



    //        ReportTheme.PageTitle, ReportTheme.Navy, null, TextAlignmentEx.MiddleCenter));







    //    _hdrSerial = Label(string.Empty, third * 1.85f, 0, _content - third * 1.85f, 13,



    //        ReportTheme.Footer, ReportTheme.Navy, null, TextAlignmentEx.MiddleRight);



    //    _hdrEquipment = Label(string.Empty, third * 1.85f, 14, _content - third * 1.85f, 13,



    //        ReportTheme.Footer, ReportTheme.Navy, null, TextAlignmentEx.MiddleRight);



    //    band.Controls.Add(_hdrSerial);



    //    band.Controls.Add(_hdrEquipment);







    //    band.Controls.Add(Rule(0, 30, _content, ReportTheme.Navy, 1f));







    //    _hdrPrintedBy = Label(string.Empty, 0, 34, _content * 0.6f, 13, ReportTheme.Footer, ReportTheme.Slate);



    //    band.Controls.Add(_hdrPrintedBy);







    //    band.Controls.Add(new XRPageInfo



    //    {



    //        PageInfo = DevExpress.XtraPrinting.PageInfo.NumberOfTotal,



    //        Format = "Page No. {0} of {1}",



    //        LocationF = new PointF(_content * 0.6f, 34),



    //        SizeF = new SizeF(_content * 0.4f, 13),



    //        Font = ReportTheme.Footer,



    //        ForeColor = ReportTheme.Slate,



    //        TextAlignment = DevExpress.XtraPrinting.TextAlignment.MiddleRight,



    //    });







    //    _hdrSignOff = Label(string.Empty, 0, 48, _content, 13, ReportTheme.Footer, ReportTheme.Slate);



    //    band.Controls.Add(_hdrSignOff);







    //    _hdrPrintDate = Label(string.Empty, 0, 61, _content, 13, ReportTheme.Footer, ReportTheme.Slate);



    //    band.Controls.Add(_hdrPrintDate);







    //    band.Controls.Add(Rule(0, 76, _content, ReportTheme.Line, 1f));



    //    return band;



    //}







    // ---------------------------------------------------------------- batch information



    /// <summary>



    /// The two-column identity block from page 2 of the legacy report. Bound with



    /// expressions against the single BatchHeader row, so a .repx exported from the



    /// designer keeps working against the same dataset.



    /// </summary>



    /// 



    //private DetailReportBand BuildDataLogBand()



    //{



    //    var headers = new List<string>();



    //    var fields = new List<string>();



    //    var weights = new List<float>();



    //    var aligns = new List<TextAlignment>();







    //    if (_opts.DataLogColumns.Date)



    //    {



    //        headers.Add("Date");



    //        fields.Add("Date");



    //        weights.Add(1.2f);



    //        aligns.Add(TextAlignment.MiddleCenter);



    //    }







    //    if (_opts.DataLogColumns.Time)



    //    {



    //        headers.Add("Time");



    //        fields.Add("Time");



    //        weights.Add(1.2f);



    //        aligns.Add(TextAlignment.MiddleCenter);



    //    }







    //    if (_opts.DataLogColumns.HFSAmp)



    //    {



    //        headers.Add("HFS AMP");



    //        fields.Add("HFS_AMP_TXT");



    //        weights.Add(0.9f);



    //        aligns.Add(TextAlignment.MiddleCenter);



    //    }







    //    return BuildTableSection(



    //        name: "DetailReport_DataLog",



    //        level: 2,



    //        title: "Batch DataLog",



    //        pageBreakBefore: true,



    //        headers: headers,



    //        weights: weights,



    //        fields: fields,



    //        aligns: aligns,



    //        numericSrColumn: -1);



    //}



    private DetailReportBand BuildDataLogBand()



    {



        var headers = new List<string>();



        var fields = new List<string>();



        var weights = new List<float>();



        var aligns = new List<TextAlignment>();







        void AddColumn(bool visible, string header, string field,



                       float width = 0.9f,



                       TextAlignment align = TextAlignment.MiddleCenter)



        {



            if (!visible) return;







            headers.Add(header);



            fields.Add(field);



            weights.Add(width);



            aligns.Add(align);



        }







        AddColumn(_opts.DataLogColumns.Date, "Date", "Date", 1.20f);



        AddColumn(_opts.DataLogColumns.Time, "Time", "Time", 1.20f);







        AddColumn(_opts.DataLogColumns.HFSAmp, "HFS AMP", "HFS_AMP_TXT");



        AddColumn(_opts.DataLogColumns.HFSRpm, "HFS RPM", "HFS_RPM_TXT");







        AddColumn(_opts.DataLogColumns.VFSAmp, "VFS AMP", "VFS_AMP_TXT");



        AddColumn(_opts.DataLogColumns.VFSRpm, "VFS RPM", "VFS_RPM_TXT");







        AddColumn(_opts.DataLogColumns.IFSAmp, "IFS AMP", "IFS_AMP_TXT");



        AddColumn(_opts.DataLogColumns.IFSRpm, "IFS RPM", "IFS_RPM_TXT");







        AddColumn(_opts.DataLogColumns.SBAmp, "SB AMP", "SB_AMP_TXT");



        AddColumn(_opts.DataLogColumns.SBRpm, "SB RPM", "SB_RPM_TXT");







        AddColumn(_opts.DataLogColumns.RollsAmp, "Rolls AMP", "ROLLS_AMP_TXT");



        AddColumn(_opts.DataLogColumns.RollsRpm, "Rolls RPM", "ROLLS_RPM_TXT");







        AddColumn(_opts.DataLogColumns.MillAmp, "Mill AMP", "MILL_AMP_TXT");



        AddColumn(_opts.DataLogColumns.MillRpm, "Mill RPM", "MILL_RPM_TXT");







        AddColumn(_opts.DataLogColumns.RollForce, "Roll Force", "ROLLS_FORCE_TXT", 1.10f);



        AddColumn(_opts.DataLogColumns.RollGap, "Roll Gap", "ROLLS_GAP_TXT", 1.10f);







        AddColumn(_opts.DataLogColumns.WaterInlet, _opts.DataLogColumns.WaterInletCaption, "WATER_INLET_TXT", 1.10f);



        AddColumn(_opts.DataLogColumns.WaterOutlet, _opts.DataLogColumns.WaterOutletCaption, "WATER_OUTLET_TXT", 1.10f);



        AddColumn(_opts.DataLogColumns.VacuumDeaeration, _opts.DataLogColumns.VacuumDeaerationCaption, "VACUUM_DE_AERATION_TXT", 1.20f);







        if (_opts.DataLogColumns.ShowCustomColumns && _opts.DataLogColumns.CustomColumns != null)



        {



            foreach (var cc in _opts.DataLogColumns.CustomColumns)



            {



                if (string.IsNullOrWhiteSpace(cc.Name) || !cc.Visible) continue;



                var caption = !string.IsNullOrWhiteSpace(cc.Caption) ? cc.Caption : cc.Name;



                AddColumn(true, caption, $"{cc.Name}_TXT", cc.Width > 0 ? cc.Width : 1.10f);



            }



        }







        return BuildTableSection(



            name: "DetailReport_DataLog",



            level: 2,



            title: "Batch DataLog",



            pageBreakBefore: true,



            headers: headers.ToArray(),



            weights: weights.ToArray(),



            fields: fields.ToArray(),



            aligns: aligns.ToArray(),



            numericSrColumn: -1);



    }



    private DetailBand BuildInfoDetail()



    {



        var band = new DetailBand { HeightF = 118, Name = "BatchInformation" };







        const float rowH = 14f;



        var labelW = _content * 0.17f;



        var valueW = _content * 0.33f;



        var y = 4f;







        // Empty values print an em dash, not nothing. On the PDF you sent, Product Name,



        // Execution Status, Report Status and Production Start User were all blank — and a blank



        // cell is ambiguous to a reviewer: it could mean the field was empty in the batch record



        // or that the render failed. A dash states that the field was evaluated and had no value.



        void Pair(string caption, string field, int column, float row)



        {



            var x = column == 0 ? 0f : labelW + valueW;



            var ty = y + row * rowH;



            band.Controls.Add(Label(caption + ":", x, ty, labelW, rowH,



                ReportTheme.ColumnHeader, ReportTheme.Slate));



            band.Controls.Add(Bound(Text(field), x + labelW, ty, valueW, rowH,



                ReportTheme.BodyBold, ReportTheme.Navy));



        }







        //Pair("Recipe Name", "RecipeName", 0, 0); Pair("Report Type", "ReportType", 1, 0);



        //Pair("Batch ID", "BatchId", 0, 1); Pair("Product Name", "ProductName", 1, 1);



        //Pair("Start date and Time", "StartTimeText", 0, 2); Pair("Execution Status", "ExecStatus", 1, 2);



        //Pair("End date and Time", "EndTimeText", 0, 3); Pair("Alarm Status", "AlarmStatus", 1, 3);



        //Pair("Duration", "Duration", 0, 4);







        //// Lot / Charge keeps its own expression — two fields in one cell.



        //band.Controls.Add(Label("Lot / Charge:", labelW + valueW, y + 4 * rowH, labelW, rowH,



        //    ReportTheme.ColumnHeader, ReportTheme.Slate));



        //band.Controls.Add(Bound(LotChargeExpression(), labelW * 2 + valueW, y + 4 * rowH, valueW, rowH,



        //    ReportTheme.BodyBold, ReportTheme.Navy));







        //band.Controls.Add(Bound("[StartUserCaption] + ':'", 0, y + 5 * rowH, labelW, rowH,



        //    ReportTheme.ColumnHeader, ReportTheme.Slate));



        //band.Controls.Add(Bound(Text("StartUser"), labelW, y + 5 * rowH, valueW, rowH,



        //    ReportTheme.BodyBold, ReportTheme.Navy));



        //Pair("Report Status", "ReportStatus", 1, 5);







        //band.Controls.Add(Rule(0, y + 6 * rowH + 6, _content, ReportTheme.Line, 1f));



        return band;



    }







    private static string LotChargeExpression() =>



        "Iif(IsNull([LotNo]) And IsNull([ChargeNo]), '\u2014', " +



        "FormatString('{0:0.##} / {1:0.##}', [LotNo], [ChargeNo]))";







    // ---------------------------------------------------------------- process data



    private DetailReportBand BuildProcessDataBand()



    {



        var headers = new[] { "", "Mode", "Device Path", "Start Time", "Min", "Max", "Avg", "Units" };



        var weights = new[] { 0.42f, 2.00f, 1.15f, 1.60f, 0.80f, 0.80f, 0.80f, 0.62f };



        var fields = new[] { "Sr", "Mode", "DevicePath", "StartTimeText", "MinimumText", "MaximumText", "AverageText", "Units" };



        var aligns = new[]



        {



            DevExpress.XtraPrinting.TextAlignment.MiddleRight,



            DevExpress.XtraPrinting.TextAlignment.MiddleLeft,



            DevExpress.XtraPrinting.TextAlignment.MiddleLeft,



            DevExpress.XtraPrinting.TextAlignment.MiddleLeft,



            DevExpress.XtraPrinting.TextAlignment.MiddleRight,



            DevExpress.XtraPrinting.TextAlignment.MiddleRight,



            DevExpress.XtraPrinting.TextAlignment.MiddleRight,



            DevExpress.XtraPrinting.TextAlignment.MiddleCenter,



        };







        return BuildTableSection(



            name: "DetailReport_ProcessData",



            level: 0,



            title: null,                    // flows straight on from the information block



            pageBreakBefore: false,



            headers: headers,



            weights: weights,



            fields: fields,



            aligns: aligns,



            numericSrColumn: 0);



    }







    // ---------------------------------------------------------------- setpoints



    /// <summary>



    /// The "{Recipe} Setpoints" page. The legacy layout prints five value-over-label



    /// cells across before wrapping, which is reproduced here with the detail band's



    /// multi-column mode rather than a fixed table — so the page grows naturally with the



    /// number of setpoints a recipe carries (SIP has ~10, CIP has ~40).



    /// </summary>



    private DetailReportBand BuildSetpointsBand()



    {



        var drb = new DetailReportBand { Level = 1, Name = "DetailReport_Setpoints" };







        // ---- section header: title + legend + units strip ----



        var head = new ReportHeaderBand



        {



            HeightF = 86,



            PageBreak = _opts.PageBreakBeforeSetpoints ? PageBreak.BeforeBand : PageBreak.None,



        };







        head.Controls.Add(Label($"{_recipeType} Setpoints", 0, 4, _content * 0.55f, 18,



            ReportTheme.SectionHeading, ReportTheme.Navy));







        head.Controls.Add(Label("Legend", _content * 0.58f, 4, _content * 0.42f, 14,



            ReportTheme.ColumnHeader, ReportTheme.Slate));







        var legend = new[]



        {



            "LD = Low Deviation",



            "HD = High Deviation",



            "LLD = Low Low Deviation",



            "HHD = High High Deviation",



        };



        for (var i = 0; i < legend.Length; i++)



        {



            head.Controls.Add(Label(legend[i], _content * 0.58f, 20 + i * 12, _content * 0.42f, 12,



                ReportTheme.Footer, ReportTheme.Slate));



        }







        var units = new[]



        {



            $"Temperature Units: {_opts.TemperatureUnits}",



            $"Pressure Units: {_opts.PressureUnits}",



            $"Flow Units: {_opts.FlowUnits}",



            $"Duration Units: {_opts.DurationUnits}",



        };



        for (var i = 0; i < units.Length; i++)



        {



            head.Controls.Add(Label(units[i], 0, 26 + i * 12, _content * 0.55f, 12,



                ReportTheme.Footer, ReportTheme.Slate));



        }







        head.Controls.Add(Rule(0, 78, _content, ReportTheme.Navy, 1f));



        drb.Bands.Add(head);







        // ---- the wrapped value/label grid ----



        var columns = Math.Max(1, _opts.SetpointColumnsPerRow);



        var cellW = _content / columns;







        var detail = new DetailBand { HeightF = 34 };



        detail.MultiColumn.Mode = MultiColumnMode.UseColumnCount;



        detail.MultiColumn.ColumnCount = columns;



        detail.MultiColumn.ColumnSpacing = 0;



        detail.MultiColumn.Layout = ColumnLayout.AcrossThenDown;







        var value = Bound(Blank("[Value]"), 0, 0, cellW - 4, 16,



            ReportTheme.BodyBold, ReportTheme.Navy, null, TextAlignmentEx.MiddleCenter);



        detail.Controls.Add(value);







        var label = Bound(Blank("[Label]"), 0, 16, cellW - 4, 16,



            ReportTheme.Footer, ReportTheme.Slate, null, TextAlignmentEx.MiddleCenter,



            BorderSide.Top);



        detail.Controls.Add(label);







        var empty = EmptyLabel(0, 0, cellW - 4, 32);



        detail.Controls.Add(empty);







        drb.Bands.Add(detail);



        return drb;



    }







    // ---------------------------------------------------------------- trend charts



    /// <summary>



    /// The trend section is a DetailReportBand bound to a single dummy row, whose inner



    /// DetailBand is filled at Bind() time with one title + chart + page break per tag.



    /// It is built imperatively rather than data-bound because the number of charts (and



    /// therefore the band height) is only known once the batch's trend archive has been



    /// read. A second top-level Detail-kind band is not legal, which is why this is



    /// wrapped in a DetailReportBand.



    /// </summary>



    private DetailReportBand BuildTrendChartsBand()



    {



        var drb = new DetailReportBand



        {



            Name = "DetailReport_TrendCharts",



            Level = 2,



            DataSource = new List<object> { new() },   // single dummy row => renders once



            DataMember = string.Empty,



        };







        _chartsDetail = new DetailBand { HeightF = 10, Name = "TrendCharts" };



        drb.Bands.Add(_chartsDetail);



        return drb;



    }







    private void RebuildTrendCharts(BatchReportDataSet ds)



    {



        _chartsDetail.Controls.Clear();







        if (!_opts.ShowTrendCharts || ds.IsEmpty(BatchReportDataSet.Tbl.TrendSeries))



        {



            _chartsDetail.Visible = false;



            _chartsDetail.HeightF = 10;



            return;



        }







        _chartsDetail.Visible = true;







        var chartH = _opts.TrendChartHeight <= 0 ? 500f : _opts.TrendChartHeight;



        var y = 0f;



        var first = true;







        foreach (DataRow series in ds.TrendSeries.Rows)



        {



            if (series[BatchReportDataSet.Col.IsPlaceholder] is bool ph && ph) continue;







            var tag = Convert.ToString(series["Tag"]) ?? string.Empty;







            var cfg = _opts.TrendSeries



                .FirstOrDefault(x => x.Tag.Equals(tag, StringComparison.OrdinalIgnoreCase));







            string title =



                !string.IsNullOrWhiteSpace(cfg?.Title)



                    ? cfg.Title



                    : tag.Replace("IW_", "")



                         .Replace(".Scaled", "")



                         .Replace('_', ' ');







            Color lineColor = ReportTheme.Accent;







            if (!string.IsNullOrWhiteSpace(cfg?.Color))



            {



                lineColor = ColorTranslator.FromHtml(cfg.Color);



            }



            var unitsCaption = Convert.ToString(series["UnitsCaption"]) ?? string.Empty;



            var unitsText = Convert.ToString(series["Units"]) ?? string.Empty;



            var axisMin = ToD(series["AxisMinimum"]);



            var axisMax = ToD(series["AxisMaximum"]);



            var peak = ToD(series["Peak"]);



            var rows = ds.TrendPoints.Select($"Tag='{tag.Replace("'", "''")}'", "TimeStamp ASC");







            double min = double.MaxValue;



            double max = double.MinValue;



            DateTime minTime = DateTime.MinValue;



            DateTime maxTime = DateTime.MinValue;







            foreach (DataRow r in rows)



            {



                if (r["Value"] == DBNull.Value) continue;







                double value = Convert.ToDouble(r["Value"]);



                DateTime time = Convert.ToDateTime(r["TimeStamp"]);







                if (value < min)



                {



                    min = value;



                    minTime = time;



                }







                if (value > max)



                {



                    max = value;



                    maxTime = time;



                }



            }



            // Each trended tag gets its own page, matching the legacy one-trend-per-page layout.



            // if (!first) _chartsDetail.Controls.Add(new XRPageBreak { LocationF = new PointF(0, y) });



            _chartsDetail.Controls.Add(new XRPageBreak



            {



                LocationF = new PointF(0, y)



            });



            first = false;







            _chartsDetail.Controls.Add(Label(title, 0, y, _content * 0.6f, 18,



                ReportTheme.SectionHeading, ReportTheme.Navy));







            if (!string.IsNullOrWhiteSpace(unitsCaption))



            {



                _chartsDetail.Controls.Add(Label(unitsCaption, _content * 0.6f, y + 2, _content * 0.4f, 14,



                    ReportTheme.Footer, ReportTheme.Slate, null, TextAlignmentEx.MiddleRight));



            }







            //var chart = BuildChart(ds, tag, unitsText, axisMin, axisMax);



            var chart = BuildChart(



                                    ds,



                                    tag,



                                    unitsText,



                                    axisMin,



                                    axisMax,



                                    lineColor);



            chart.LocationF = new PointF(0, y + 20);



            chart.SizeF = new SizeF(_content, chartH);



            _chartsDetail.Controls.Add(chart);



            float infoY = y + chartH + 25;







            _chartsDetail.Controls.Add(Label(



                $"Maximum : {max:0.###} {unitsText}    Time : {maxTime.ToString(_opts.DateTimeFormat, System.Globalization.CultureInfo.InvariantCulture)}",



                0, infoY, _content, 14, ReportTheme.Footer, ReportTheme.Slate));







            infoY += 15;







            _chartsDetail.Controls.Add(Label(



                $"Minimum : {min:0.###} {unitsText}    Time : {minTime.ToString(_opts.DateTimeFormat, System.Globalization.CultureInfo.InvariantCulture)}",



                0, infoY, _content, 14, ReportTheme.Footer, ReportTheme.Slate));







            infoY += 15;







            if (peak != null)



            {



                _chartsDetail.Controls.Add(Label(



                    $"Peak : {peak:0.###} {unitsText}",



                    0, infoY, _content, 14, ReportTheme.Footer, ReportTheme.Slate));



            }



            //if (peak is not null)



            //{



            //    _chartsDetail.Controls.Add(Label(



            //        $"Peak: {peak.Value.ToString(_opts.NumberFormat, System.Globalization.CultureInfo.CurrentCulture)} {unitsText}".Trim(),



            //        0, y + 22 + chartH, _content, 13, ReportTheme.Footer, ReportTheme.Slate));



            //}







            y += chartH + 80;



        }







        _chartsDetail.HeightF = Math.Max(10f, y);



    }







        private static readonly Color[] ChartPalette = new[]



        {



            Color.FromArgb(37, 99, 235),   // Vibrant Royal Blue



            Color.FromArgb(22, 163, 74),   // Vibrant Emerald Green



            Color.FromArgb(220, 38, 38),   // Vibrant Crimson Red



            Color.FromArgb(147, 51, 234),  // Vibrant Purple



            Color.FromArgb(234, 88, 12),   // Vibrant Orange



            Color.FromArgb(8, 145, 178),   // Cyan / Teal



            Color.FromArgb(219, 39, 119),  // Vibrant Pink / Magenta



            Color.FromArgb(202, 138, 4),   // Warm Amber / Gold



            Color.FromArgb(75, 85, 99),    // Slate Gray



            Color.FromArgb(13, 148, 136)   // Deep Aqua



        };







        /// <summary>



        /// Dynamically builds multi-series trend charts across multiple pages in the batch report.



        /// Fully driven by [TrendCharts] from INI (or intelligent fallback from WinCC Archive / DataLog).



        /// Combines multiple trends into a single chart per page with auto-scaled axes, unique line colors,



        /// and visible legends.



        /// </summary>



        private void RebuildDynamicTrendCharts(BatchReportDataSet ds)



        {



            _chartsDetail.Controls.Clear();







            if (!_opts.ShowTrendCharts)



            {



                _chartsDetail.Visible = false;



                _chartsDetail.HeightF = 10;



                return;



            }







            var chartsToRender = new List<Data.TrendChartDefinition>();



            if (_opts.DynamicTrendCharts != null && _opts.DynamicTrendCharts.Count > 0)



            {



                chartsToRender.AddRange(_opts.DynamicTrendCharts);



            }



            else



            {



                chartsToRender = GenerateFallbackTrendCharts(ds);



            }







            if (chartsToRender.Count == 0)



            {



                _chartsDetail.Visible = false;



                _chartsDetail.HeightF = 10;



                return;



            }







            _chartsDetail.Visible = true;



            var defaultChartH = _opts.TrendChartHeight <= 0 ? 450f : _opts.TrendChartHeight;



            var y = 0f;



            int renderedCount = 0;







            foreach (var chartDef in chartsToRender)



            {



                if (chartDef.Tags == null || chartDef.Tags.Count == 0) continue;







                var chart = BuildDynamicMultiSeriesChart(ds, chartDef.Tags, chartDef.YAxisTitle, chartDef.Source);



                if (chart.Series.Count == 0) continue;







                // Page break before this chart if configured or if it follows another chart



                if (renderedCount > 0 || chartDef.PageBreakBefore)



                {



                    _chartsDetail.Controls.Add(new XRPageBreak { LocationF = new PointF(0, y) });



                }







                string chartTitle = !string.IsNullOrWhiteSpace(chartDef.Title)



                    ? chartDef.Title



                    : $"Trend Chart {renderedCount + 1}";







                var lblTitle = Label(chartTitle, 0, y, _content, 22, ReportTheme.SectionHeading, ReportTheme.Navy);



                _chartsDetail.Controls.Add(lblTitle);



                y += 28;







                float chartHeight = chartDef.Height > 0 ? chartDef.Height : defaultChartH;



                chart.LocationF = new PointF(0, y);



                chart.SizeF = new SizeF(_content, chartHeight);



                _chartsDetail.Controls.Add(chart);







                y += chartHeight + 20;



                renderedCount++;



            }







            if (renderedCount == 0)



            {



                _chartsDetail.Visible = false;



                _chartsDetail.HeightF = 10;



                return;



            }







            _chartsDetail.HeightF = Math.Max(10f, y);



        }







        /// <summary>



        /// Builds a multi-series DevExpress XRChart combining multiple tags into one chart.



        /// Supports data points sourced from WinCC Process Archive (ds.TrendPoints) and machine process data (ds.DataLog).



        /// </summary>



        private XRChart BuildDynamicMultiSeriesChart(



            BatchReportDataSet ds,



            List<string> tags,



            string yUnits,



            string source = "Auto")



        {



            var chart = new XRChart();







            var chartSource = !string.IsNullOrWhiteSpace(source)



                ? source.Trim().ToUpperInvariant()



                : (_opts.TrendDataSource ?? "AUTO").Trim().ToUpperInvariant();







            bool allowArchive = chartSource == "AUTO" || chartSource == "WINCCARCHIVE" || chartSource == "WINCC" || chartSource == "SQL";



            bool allowDataLog = chartSource == "AUTO" || chartSource == "DATALOG";







            var dataRows = ds.DataLog.Rows.Cast<DataRow>()



                .Where(r => r[BatchReportDataSet.Col.IsPlaceholder] is bool p && !p)



                .OrderBy(r => r["TimeStamp"] == DBNull.Value ? DateTime.MinValue : Convert.ToDateTime(r["TimeStamp"]))



                .ToList();







            int seriesIdx = 0;



            foreach (var rawTag in tags)



            {



                var tag = rawTag?.Trim() ?? string.Empty;



                if (string.IsNullOrWhiteSpace(tag)) continue;







                Color seriesColor = ChartPalette[seriesIdx % ChartPalette.Length];



                seriesIdx++;







                // Resolve friendly label



                string seriesLabel = tag;



                if (_opts.TagDescriptions.TryGetValue(tag, out var desc) && !string.IsNullOrWhiteSpace(desc))



                {



                    seriesLabel = $"{desc} ({tag})";



                }



                else if (int.TryParse(tag, out var vid) && _opts.WinCcArchive.ValueIdToName.TryGetValue(vid, out var mappedName))



                {



                    seriesLabel = $"{mappedName} (Tag {vid})";



                }







                var series = new Series(seriesLabel, ViewType.Line)



                {



                    ArgumentScaleType = ScaleType.DateTime,



                    ValueScaleType = ScaleType.Numerical,



                    LabelsVisibility = DefaultBoolean.False,



                };







                bool foundData = false;







                // Source 1: Check ds.TrendPoints (WinCC Process Archive or SQL TagHistory)



                if (allowArchive && !ds.IsEmpty(BatchReportDataSet.Tbl.TrendPoints))



                {



                    DataRow[] points = null!;



                    try



                    {



                        points = ds.TrendPoints.Select($"Tag='{tag.Replace("'", "''")}'", "TimeStamp ASC");



                    }



                    catch



                    {



                        points = Array.Empty<DataRow>();



                    }







                    if (points.Length == 0 && int.TryParse(tag, out var tagNum))



                    {



                        points = ds.TrendPoints.Select($"Tag='Tag_{tagNum}'", "TimeStamp ASC");



                    }







                    if (points.Length == 0)



                    {



                        points = ds.TrendPoints.Rows.Cast<DataRow>()



                            .Where(r => string.Equals(Convert.ToString(r["Tag"])?.Trim(), tag, StringComparison.OrdinalIgnoreCase))



                            .OrderBy(r => r["TimeStamp"] == DBNull.Value ? DateTime.MinValue : Convert.ToDateTime(r["TimeStamp"]))



                            .ToArray();



                    }







                    if (points.Length > 0)



                    {



                        foreach (var r in points)



                        {



                            if (r["TimeStamp"] == DBNull.Value || r["Value"] == DBNull.Value) continue;



                            var ts = Convert.ToDateTime(r["TimeStamp"]);



                            var val = Convert.ToDouble(r["Value"]);



                            series.Points.Add(new SeriesPoint(ts, val));



                            foundData = true;



                        }



                    }



                }







                // Source 2: Check ds.DataLog columns (Machine drive currents, speeds, forces, gaps)



                if (allowDataLog && (!foundData || chartSource == "DATALOG") && dataRows.Count > 0)



                {



                    string? matchingCol = ResolveDataLogColumn(dataRows[0].Table, tag);







                    if (matchingCol != null)



                    {



                        foreach (var row in dataRows)



                        {



                            if (row["TimeStamp"] == DBNull.Value || row[matchingCol] == DBNull.Value) continue;



                            var ts = Convert.ToDateTime(row["TimeStamp"]);



                            var val = Convert.ToDouble(row[matchingCol]);



                            series.Points.Add(new SeriesPoint(ts, val));



                            foundData = true;



                        }



                    }



                }







                if (foundData && series.Points.Count > 0)



                {



                    if (series.View is LineSeriesView lv)



                    {



                        lv.Color = seriesColor;



                        lv.LineStyle.Thickness = 2;



                        lv.MarkerVisibility = DefaultBoolean.False;



                    }



                    chart.Series.Add(series);



                }



            }







            ConfigureDiagram(chart, yUnits, showLegend: chart.Series.Count > 0);



            return chart;



        }







        private string? ResolveDataLogColumn(DataTable table, string tag)



        {



            if (table == null || string.IsNullOrWhiteSpace(tag)) return null;







            // 1. Direct match



            var direct = table.Columns.Cast<DataColumn>()



                .FirstOrDefault(c => string.Equals(c.ColumnName, tag, StringComparison.OrdinalIgnoreCase))



                ?.ColumnName;



            if (direct != null) return direct;







            // 2. Normalized aliases



            var t = tag.Trim().ToUpperInvariant();



            string? alias = null;



            switch (t)



            {



                case "HFS_SPEED":



                case "HFS_RPM":



                    alias = "HFS_RPM"; break;



                case "HFS_CURRENT":



                case "HFS_AMP":



                    alias = "HFS_AMP"; break;







                case "VFS_SPEED":



                case "VFS_RPM":



                    alias = "VFS_RPM"; break;



                case "VFS_CURRENT":



                case "VFS_AMP":



                    alias = "VFS_AMP"; break;







                case "IFS_SPEED":



                case "IFS_RPM":



                    alias = "IFS_RPM"; break;



                case "IFS_CURRENT":



                case "IFS_AMP":



                    alias = "IFS_AMP"; break;







                case "SB_SPEED":



                case "SB_RPM":



                    alias = "SB_RPM"; break;



                case "SB_CURRENT":



                case "SB_AMP":



                    alias = "SB_AMP"; break;







                case "ROLLS_SPEED":



                case "ROLLS_RPM":



                    alias = "ROLLS_RPM"; break;



                case "ROLLS_CURRENT":



                case "ROLLS_AMP":



                    alias = "ROLLS_AMP"; break;







                case "MILL_SPEED":



                case "MILL_RPM":



                    alias = "MILL_RPM"; break;



                case "MILL_CURENT":



                case "MILL_CURRENT":



                case "MILL_AMP":



                    alias = "MILL_AMP"; break;







                case "ROLLS_PRESSURE":



                case "ROLLS_FORCE":



                    alias = "ROLLS_FORCE"; break;



                case "ROLLS_GAP":



                    alias = "ROLLS_GAP"; break;







                case "WATER_INLET":



                case "WATER_INLET_TEMP":



                case "AI_WATER_INLET_TEMPERATURE":



                    alias = "WATER_INLET"; break;







                case "WATER_OUTLET":



                case "WATER_OUTLET_TEMP":



                case "AI_WATER_OUTLET_TEMPERATURE":



                    alias = "WATER_OUTLET"; break;







                case "VACUUM_DE_AERATION":



                case "VACUUM_DEAERATION":



                case "VACUUM_FLOW":



                case "AI_VACUUM_DE_AERATION_FLOW":



                    alias = "VACUUM_DE_AERATION"; break;



            }







            if (alias != null && table.Columns.Contains(alias))



            {



                return alias;



            }







            if (_opts.DataLogColumns.CustomColumns != null)



            {



                var customMatch = _opts.DataLogColumns.CustomColumns



                    .FirstOrDefault(c => string.Equals(c.Name, tag, StringComparison.OrdinalIgnoreCase));



                if (customMatch != null && table.Columns.Contains(customMatch.Name))



                {



                    return customMatch.Name;



                }



            }







            return null;



        }







        /// <summary>



        /// Auto-generates fallback multi-trend charts when no custom [TrendCharts] section exists.



        /// </summary>



        private List<Data.TrendChartDefinition> GenerateFallbackTrendCharts(BatchReportDataSet ds)



        {



            var list = new List<Data.TrendChartDefinition>();







            // Check 1: WinCC Archive tags configured in _opts.WinCcArchive.TagIds



            if (!string.IsNullOrWhiteSpace(_opts.WinCcArchive.TagIds))



            {



                var tagIds = _opts.WinCcArchive.TagIds



                    .Split(new[] { ';', ',', '|' }, StringSplitOptions.RemoveEmptyEntries)



                    .Select(t => t.Trim())



                    .Where(t => !string.IsNullOrWhiteSpace(t))



                    .ToList();







                if (tagIds.Count > 0)



                {



                    if (tagIds.Count <= 4)



                    {



                        list.Add(new Data.TrendChartDefinition



                        {



                            Title = "WinCC Process Archive Trends",



                            Tags = tagIds,



                            YAxisTitle = "Process Values",



                            Height = 450f,



                            PageBreakBefore = true



                        });



                    }



                    else



                    {



                        for (int i = 0; i < tagIds.Count; i += 4)



                        {



                            var chunk = tagIds.Skip(i).Take(4).ToList();



                            list.Add(new Data.TrendChartDefinition



                            {



                                Title = $"WinCC Process Archive Trends - Group {list.Count + 1}",



                                Tags = chunk,



                                YAxisTitle = "Process Values",



                                Height = 450f,



                                PageBreakBefore = true



                            });



                        }



                    }



                    return list;



                }



            }







            // Check 2: TrendSeries in dataset



            if (!ds.IsEmpty(BatchReportDataSet.Tbl.TrendSeries))



            {



                var allTags = ds.TrendSeries.Rows.Cast<DataRow>()



                    .Where(r => !(r[BatchReportDataSet.Col.IsPlaceholder] is bool p && p))



                    .Select(r => Convert.ToString(r["Tag"])?.Trim())



                    .Where(t => !string.IsNullOrWhiteSpace(t))



                    .Select(t => t!)



                    .ToList();







                if (allTags.Count > 0)



                {



                    list.Add(new Data.TrendChartDefinition



                    {



                        Title = "Process Trend Charts",



                        Tags = allTags,



                        YAxisTitle = "Process Values",



                        Height = 450f,



                        PageBreakBefore = true



                    });



                    return list;



                }



            }







            // Check 3: Fitzpatrick DataLog columns



            var dataRows = ds.DataLog.Rows.Cast<DataRow>()



                .Where(r => r[BatchReportDataSet.Col.IsPlaceholder] is bool p && !p)



                .ToList();







            if (dataRows.Count > 0)



            {



                list.Add(new Data.TrendChartDefinition



                {



                    Title = "LOAD TRENDS",



                    Tags = new List<string> { "HFS_AMP", "VFS_AMP", "ROLLS_AMP", "MILL_AMP", "IFS_AMP" },



                    YAxisTitle = "Current (A)",



                    Height = 420f,



                    PageBreakBefore = true



                });







                list.Add(new Data.TrendChartDefinition



                {



                    Title = "SPEED TRENDS",



                    Tags = new List<string> { "HFS_RPM", "VFS_RPM", "ROLLS_RPM", "MILL_RPM", "IFS_RPM" },



                    YAxisTitle = "Speed (RPM)",



                    Height = 420f,



                    PageBreakBefore = true



                });







                list.Add(new Data.TrendChartDefinition



                {



                    Title = "ROLL COMPACTOR GAP & FORCE",



                    Tags = new List<string> { "ROLLS_GAP", "ROLLS_FORCE" },



                    YAxisTitle = "Process Values",



                    Height = 420f,



                    PageBreakBefore = true



                });



            }







            return list;



        }







        private XRChart BuildMultiSeriesChart(



        List<DataRow> rows,



        (string Label, string Column, Color Color)[] drives,



        string yUnits)



    {



        var chart = new XRChart();







        foreach (var (label, col, color) in drives)



        {



            var series = new Series(label, ViewType.Line)



            {



                ArgumentScaleType = ScaleType.DateTime,



                ValueScaleType    = ScaleType.Numerical,



                LabelsVisibility  = DefaultBoolean.False,



            };







            foreach (var row in rows)



            {



                if (row["TimeStamp"] == DBNull.Value) continue;



                var ts  = Convert.ToDateTime(row["TimeStamp"]);



                if (!row.Table.Columns.Contains(col) || row[col] == DBNull.Value) continue;



                var val = Convert.ToDouble(row[col]);



                series.Points.Add(new SeriesPoint(ts, val));



            }







            if (series.View is LineSeriesView lv)



            {



                lv.Color            = color;



                lv.LineStyle.Thickness = 2;



                lv.MarkerVisibility = DefaultBoolean.False;



            }



            chart.Series.Add(series);



        }







        ConfigureDiagram(chart, yUnits);



        return chart;



    }







    /// <summary>Builds a single-series line chart from DataLog rows.</summary>



    private XRChart BuildSingleSeriesChart(



        List<DataRow> rows,



        string seriesName,



        string column,



        Color color,



        string yUnits)



    {



        return BuildMultiSeriesChart(rows,



            new[] { (seriesName, column, color) },



            yUnits);



    }







    /// <summary>Applies common XY diagram settings to a chart.</summary>



    private void ConfigureDiagram(XRChart chart, string yUnits, bool showLegend = false)



    {



        if (showLegend)



        {



            chart.Legend.Visibility = DefaultBoolean.True;



            chart.Legend.AlignmentHorizontal = LegendAlignmentHorizontal.Center;



            chart.Legend.AlignmentVertical = LegendAlignmentVertical.BottomOutside;



            chart.Legend.Direction = LegendDirection.LeftToRight;



            chart.Legend.Font = new Font("Segoe UI", 8.5F, FontStyle.Regular);



            chart.Legend.TextColor = Color.FromArgb(51, 65, 85);



            chart.Legend.Border.Visibility = DefaultBoolean.False;



        }



        else



        {



            chart.Legend.Visibility = DefaultBoolean.False;



        }



        chart.BorderColor        = ReportTheme.Line;



        chart.Borders            = BorderSide.All;







        if (chart.Diagram is XYDiagram d)



        {



            d.AxisX.Label.TextPattern                        = "{A:" + (!string.IsNullOrWhiteSpace(_opts.DateTimeFormat) ? _opts.DateTimeFormat : "dd.MM.yyyy HH:mm:ss") + "}";



            d.AxisX.Label.Angle                              = -45;



            d.AxisX.GridLines.Visible                        = false;



            d.AxisX.DateTimeScaleOptions.MeasureUnit         = DateTimeMeasureUnit.Minute;



            d.AxisX.DateTimeScaleOptions.GridAlignment       = DateTimeGridAlignment.Minute;



            d.AxisX.WholeRange.Auto                          = true;



            d.AxisX.VisualRange.Auto                         = true;







            d.AxisY.GridLines.Visible  = true;



            d.AxisY.WholeRange.Auto    = true;



            if (!string.IsNullOrWhiteSpace(yUnits))



            {



                d.AxisY.Title.Visibility = DefaultBoolean.True;



                d.AxisY.Title.Text       = yUnits;



            }



        }



    }











    //private XRChart BuildChart(BatchReportDataSet ds, string tag, string units, double? axisMin, double? axisMax)



    private XRChart BuildChart(



    BatchReportDataSet ds,



    string tag,



    string units,



    double? axisMin,



    double? axisMax,



    Color lineColor)



    {



        var chart = new XRChart();







        var series = new Series(string.IsNullOrWhiteSpace(tag) ? "Trend" : tag, ViewType.Line)



        {



            ArgumentScaleType = ScaleType.DateTime,



            ValueScaleType = ScaleType.Numerical,



        };







        // DataTable.Select takes a filter string, so the tag has to be escaped by



        // doubling single quotes — built here rather than interpolated inline to keep



        // the quoting readable.



        var filter = "[Tag] = '" + tag.Replace("'", "''") + "'";



        var ordered = ds.TrendPoints.Select(filter, "TimeStamp ASC");



        double min = double.MaxValue;



        double max = double.MinValue;







        DateTime minTime = DateTime.MinValue;



        DateTime maxTime = DateTime.MinValue;



        foreach (var row in ordered)



        {



            var value = Convert.ToDouble(row["Value"]);



            var time = Convert.ToDateTime(row["TimeStamp"]);







            if (value < min)



            {



                min = value;



                minTime = time;



            }







            if (value > max)



            {



                max = value;



                maxTime = time;



            }



            if (row["Value"] == DBNull.Value) continue;



            var v = Convert.ToDouble(row["Value"], System.Globalization.CultureInfo.InvariantCulture);



            System.Diagnostics.Debug.WriteLine(



                $"{Convert.ToDateTime(row["TimeStamp"]):yyyy-MM-dd HH:mm:ss.fff}");



            if (row["TimeStamp"] != DBNull.Value)



                series.Points.Add(new SeriesPoint(Convert.ToDateTime(row["TimeStamp"]), v));



            else



                series.Points.Add(new SeriesPoint(Convert.ToString(row["TimeText"]) ?? string.Empty, v));



        }



        System.Diagnostics.Debug.WriteLine($"Tag={tag} Count={ordered.Length}");



        if (series.View is LineSeriesView lineView)



        {



            lineView.Color = lineColor;



            lineView.LineStyle.Thickness = 2;



            lineView.MarkerVisibility = DefaultBoolean.False;



            series.LabelsVisibility = DefaultBoolean.False;



        }















        chart.Series.Add(series);



        System.Diagnostics.Debug.WriteLine(series.Points.Count);



        chart.Legend.Visibility = DefaultBoolean.False;



        chart.BorderColor = ReportTheme.Line;



        chart.Borders = BorderSide.All;







        if (chart.Diagram is XYDiagram diagram)



        {



            diagram.AxisX.Label.TextPattern = "{A:" + (!string.IsNullOrWhiteSpace(_opts.TimeFormat) ? _opts.TimeFormat : "HH:mm:ss") + "}";



            diagram.AxisX.Label.Angle = -45;



            diagram.AxisX.GridLines.Visible = false;



            diagram.AxisY.GridLines.Visible = true;



            diagram.AxisX.DateTimeScaleOptions.MeasureUnit = DateTimeMeasureUnit.Second;



            diagram.AxisX.DateTimeScaleOptions.GridAlignment = DateTimeGridAlignment.Second;







            if (!string.IsNullOrWhiteSpace(units))



            {



                diagram.AxisY.Title.Visibility = DefaultBoolean.True;



                diagram.AxisY.Title.Text = units;



            }







            diagram.AxisX.WholeRange.Auto = true;



            diagram.AxisX.VisualRange.Auto = true;



        }







        return chart;



    }







    private static double? ToD(object? v) =>



        v is null || v == DBNull.Value



            ? null



            : Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture);







    // ---------------------------------------------------------------- alarms



    /// <summary>



    /// "Batch Alarms" — sourced from the CCS database on the local clock. Column set and



    /// ordering match the legacy page exactly (newest first, Status carrying WinCC's



    /// <c>+</c>/<c>-</c> convention).



    /// </summary>



    private DetailReportBand BuildAlarmsBand()



    {



        var headers = new[] { "", "Date", "Time", "Type", "Status", "Message text" };



        var weights = new[] { 0.35f, 1.05f, 0.90f, 0.80f, 0.65f, 4.00f };



        var fields = new[] { "Sr", "Date", "Time", "Type", "Status", "MessageText" };



        var aligns = new[]



        {



            DevExpress.XtraPrinting.TextAlignment.MiddleRight,



            DevExpress.XtraPrinting.TextAlignment.MiddleLeft,



            DevExpress.XtraPrinting.TextAlignment.MiddleLeft,



            DevExpress.XtraPrinting.TextAlignment.MiddleLeft,



            DevExpress.XtraPrinting.TextAlignment.MiddleCenter,



            DevExpress.XtraPrinting.TextAlignment.MiddleLeft,



        };







        var alarmBand = BuildTableSection(



            name: "DetailReport_Alarms",



            level: 3,



            title: "Batch Alarms",



            pageBreakBefore: _opts.PageBreakBeforeAlarms,



            headers: headers,



            weights: weights,



            fields: fields,



            aligns: aligns,



            numericSrColumn: 0);







        // Add C/G/QS/CG legend footnote at the end of the Alarms section



        var alarmFooter = new GroupFooterBand { HeightF = 28 };



        var legendText =



            "C \u2013 Come in,  G \u2013 Went Out,  QS \u2013 Acknowledged,  " +



            "CG \u2013 Come in and went Out,  " +



            "Acknowledge System \u2013 will come when Previous CG alarm is not acknowledged by user.";



        var legendLbl = Label(legendText, 0, 4, _content, 20,



            ReportTheme.Footer, ReportTheme.Slate);



        legendLbl.Multiline = true;



        legendLbl.CanGrow   = true;



        legendLbl.Borders   = BorderSide.All;



        legendLbl.BorderColor = ReportTheme.Line;



        alarmFooter.Controls.Add(legendLbl);



        alarmBand.Bands.Add(alarmFooter);







        return alarmBand;



    }







    // ---------------------------------------------------------------- audit



    /// <summary>



    /// "Audit Logs" — sourced from the separate WinCC audit database (cl_traildata) over



    /// the same batch window, shifted by the configured -330 minutes inside the SQL.



    /// </summary>



    //private DetailReportBand BuildAuditBand()



    //{



    //    var headers = new[] { "", "Date", "Time", "Event", "User" };



    //    var weights = new[] { 0.35f, 1.05f, 0.90f, 1.45f, 1.10f };



    //    var fields = new[] { "Sr", "Date", "Time", "Event", "User" };



    //    var aligns = new[]



    //    {



    //        DevExpress.XtraPrinting.TextAlignment.MiddleRight,



    //        DevExpress.XtraPrinting.TextAlignment.MiddleLeft,



    //        DevExpress.XtraPrinting.TextAlignment.MiddleCenter,



    //        DevExpress.XtraPrinting.TextAlignment.MiddleCenter,



    //        DevExpress.XtraPrinting.TextAlignment.MiddleLeft,



    //    };







    //    return BuildTableSection(



    //        name: "DetailReport_Audit",



    //        level: 4,



    //        title: "Audit Logs",



    //        pageBreakBefore: _opts.PageBreakBeforeAudit,



    //        headers: headers,



    //        weights: weights,



    //        fields: fields,



    //        aligns: aligns,



    //        numericSrColumn: 0);



    //}



    // private DetailReportBand BuildAuditBand()
    // {
    // var colOpts = _opts.AuditColumns ?? new Configuration.ReportingOptions.AuditColumnOptions();
    // var entries = colOpts.GetActiveEntries();
    // if (entries == null || entries.Count == 0)
    // {
    // colOpts.Date = true;
    // colOpts.Time = true;
    // colOpts.Event = true;
    // colOpts.OldValue = true;
    // colOpts.NewValue = true;
    // colOpts.User = true;
    // entries = colOpts.GetActiveEntries();
    // }

    // var headersList = new List<string>();
    // var fieldsList = new List<string>();
    // var weightsList = new List<float>();
    // var alignsList = new List<TextAlignment>();

    // foreach (var entry in entries)
    // {
    // headersList.Add(entry.Header);
    // fieldsList.Add(entry.FieldName);
    // weightsList.Add(entry.Weight);
    // bool isCenter = entry.FieldName.IndexOf("Date", StringComparison.OrdinalIgnoreCase) >= 0
    // || entry.FieldName.IndexOf("Time", StringComparison.OrdinalIgnoreCase) >= 0
    // || entry.FieldName.IndexOf("ID", StringComparison.OrdinalIgnoreCase) >= 0
    // || entry.FieldName.IndexOf("User", StringComparison.OrdinalIgnoreCase) >= 0
    // || entry.FieldName.IndexOf("IP", StringComparison.OrdinalIgnoreCase) >= 0;
    // alignsList.Add(isCenter ? TextAlignment.MiddleCenter : TextAlignment.MiddleLeft);
    // }

    // var headers = headersList.ToArray();
    // var fields = fieldsList.ToArray();
    // var weights = weightsList.ToArray();
    // var aligns = alignsList.ToArray();

    //    var band = BuildTableSection(



    //        name: "DetailReport_Audit",



    //        level: 4,



    //        title: "Audit Trail",



    //        pageBreakBefore: _opts.PageBreakBeforeAudit,



    //        headers: headers,



    //        weights: weights,



    //        fields: fields,



    //        aligns: aligns,



    //        numericSrColumn: 0);







    //    //----------------------------------------------------



    //    // Beautify only Audit table



    //    //----------------------------------------------------







    //    var detail = band.Bands.OfType<DetailBand>().FirstOrDefault();







    //    if (detail != null)



    //    {



    //        detail.HeightF = 28f;







    //        if (detail.Controls.OfType<XRTable>().FirstOrDefault() is XRTable table)



    //        {



    //            table.BeginInit();







    //            foreach (XRTableCell cell in table.Rows[0].Cells)



    //            {



    //                cell.Padding = new DevExpress.XtraPrinting.PaddingInfo(5, 5, 3, 3);



    //                cell.Multiline = true;



    //                cell.CanGrow = true;



    //                cell.WordWrap = true;



    //                cell.Borders = DevExpress.XtraPrinting.BorderSide.All;



    //                cell.BorderColor = Color.Gainsboro;



    //            }







    //            // Event column



    //            var eventCell = table.Rows[0].Cells[3];







    //            eventCell.TextAlignment =



    //                DevExpress.XtraPrinting.TextAlignment.MiddleLeft;







    //            eventCell.Padding =



    //                new DevExpress.XtraPrinting.PaddingInfo(8, 4, 3, 3);







    //            eventCell.Font = new Font(



    //                "Segoe UI",



    //                9F,



    //                FontStyle.Regular);







    //            table.EndInit();



    //        }



    //    }







    //    //----------------------------------------------------



    //    // Header styling



    //    //----------------------------------------------------







    //    var header = band.Bands.OfType<GroupHeaderBand>().FirstOrDefault();







    //    if (header != null)



    //    {



    //        header.HeightF = 28f;







    //        if (header.Controls.OfType<XRTable>().FirstOrDefault() is XRTable table)



    //        {



    //            table.BeginInit();







    //            foreach (XRTableCell cell in table.Rows[0].Cells)



    //            {



    //                cell.BackColor = Color.FromArgb(32, 45, 68);



    //                cell.ForeColor = Color.White;



    //                cell.Font = new Font("Segoe UI", 9F, FontStyle.Bold);



    //                cell.Padding = new DevExpress.XtraPrinting.PaddingInfo(4, 4, 3, 3);



    //            }







    //            table.EndInit();



    //        }



    //    }







    //    return band;



    //}



    private DetailReportBand BuildAuditBand()
    {
        var colOpts = _opts.AuditColumns ?? new Configuration.ReportingOptions.AuditColumnOptions();
        var entries = colOpts.GetActiveEntries();
        if (entries == null || entries.Count == 0)
        {
            colOpts.Date = true;
            colOpts.Time = true;
            colOpts.Event = true;
            colOpts.OldValue = true;
            colOpts.NewValue = true;
            colOpts.User = true;
            entries = colOpts.GetActiveEntries();
        }

        var headersList = new List<string>();
        var fieldsList = new List<string>();
        var weightsList = new List<float>();
        var alignsList = new List<TextAlignment>();

        foreach (var entry in entries)
        {
            headersList.Add(entry.Header);
            fieldsList.Add(entry.Field);
            weightsList.Add(entry.Weight);
            bool isCenter = entry.Field.IndexOf("Date", StringComparison.OrdinalIgnoreCase) >= 0
                || entry.Field.IndexOf("Time", StringComparison.OrdinalIgnoreCase) >= 0
                || entry.Field.IndexOf("ID", StringComparison.OrdinalIgnoreCase) >= 0
                || entry.Field.IndexOf("User", StringComparison.OrdinalIgnoreCase) >= 0
                || entry.Field.IndexOf("IP", StringComparison.OrdinalIgnoreCase) >= 0;
            alignsList.Add(isCenter ? TextAlignment.MiddleCenter : TextAlignment.MiddleLeft);
        }

        var headers = headersList.ToArray();
        var fields = fieldsList.ToArray();
        var weights = weightsList.ToArray();
        var aligns = alignsList.ToArray();

        var band = BuildTableSection(

            name: "DetailReport_Audit",

            level: 4,

            title: "Audit Trail",

            pageBreakBefore: _opts.PageBreakBeforeAudit,

            headers: headers,

            weights: weights,

            fields: fields,

            aligns: aligns,

            numericSrColumn: -1);



        var header = band.Bands.OfType<GroupHeaderBand>().FirstOrDefault();



        if (header?.Controls.OfType<XRTable>().FirstOrDefault() is XRTable headerTable)

        {

            for (int i = 0; i < headerTable.Rows[0].Cells.Count; i++)

            {

                var cell = headerTable.Rows[0].Cells[i];

                cell.BackColor = Color.FromArgb(33, 45, 70);

                cell.ForeColor = Color.White;

                cell.Font = new Font("Segoe UI", 9, FontStyle.Bold);

                cell.Borders = BorderSide.All;

                cell.BorderColor = Color.WhiteSmoke;

                cell.TextAlignment = i < aligns.Length ? aligns[i] : TextAlignment.MiddleCenter;

            }

        }



        var detail = band.Bands.OfType<DetailBand>().FirstOrDefault();



        if (detail?.Controls.OfType<XRTable>().FirstOrDefault() is XRTable detailTable)

        {

            for (int i = 0; i < detailTable.Rows[0].Cells.Count; i++)

            {

                var cell = detailTable.Rows[0].Cells[i];

                cell.Font = new Font("Segoe UI", 9);

                cell.Borders = BorderSide.All;

                cell.BorderColor = Color.Gainsboro;

                cell.Multiline = true;

                cell.WordWrap = true;

                cell.CanGrow = true;

                cell.TextAlignment = i < aligns.Length ? aligns[i] : TextAlignment.MiddleCenter;

            }

        }



        return band;

    }



    // ---------------------------------------------------------------- shared table builder



    /// <summary>



    /// Builds one bordered, repeating-header table section.



    ///



    /// <para>Band structure, chosen to reproduce the legacy pagination:</para>



    /// <list type="bullet">



    ///   <item><description><b>ReportHeaderBand</b> — the section title ("Batch Alarms",



    ///   "Audit Logs"). Prints once, optionally forcing a new page. This is why a



    ///   continuation page shows only the column header and not the title again.</description></item>



    ///   <item><description><b>GroupHeaderBand</b> with <c>RepeatEveryPage</c> — the column



    ///   header row, reprinted at the top of every continuation page.</description></item>



    ///   <item><description><b>DetailBand</b> — one bordered row per record, plus the



    ///   overlaid "no data" label that appears only for the placeholder row.</description></item>



    /// </list>



    /// </summary>



    private DetailReportBand BuildTableSection(



        string name, int level, string? title, bool pageBreakBefore,



        string[] headers, float[] weights, string[] fields,



        DevExpress.XtraPrinting.TextAlignment[] aligns,



        int numericSrColumn)



    {



        var drb = new DetailReportBand { Level = level, Name = name };







        if (title is not null || pageBreakBefore)



        {



            var titleBand = new ReportHeaderBand



            {



                HeightF = title is null ? 6 : 26,



                PageBreak = pageBreakBefore ? PageBreak.BeforeBand : PageBreak.None,



            };



            if (title is not null)



            {



                titleBand.Controls.Add(Label(title, 0, 4, _content, 18,



                    ReportTheme.SectionHeading, ReportTheme.Navy));



            }



            drb.Bands.Add(titleBand);



        }







        var head = new GroupHeaderBand { HeightF = 20, RepeatEveryPage = true };



        var (htab, hrow) = Row(0, 2, _content, 16, weights,



            ReportTheme.ColumnHeader, ReportTheme.White, ReportTheme.Navy);



        for (var i = 0; i < headers.Length; i++)



            SetCell(hrow.Cells[i], headers[i], aligns[i]);



        head.Controls.Add(htab);



        drb.Bands.Add(head);







        var detail = new DetailBand { HeightF = 15 };



        var (dtab, drow) = Row(0, 0, _content, 15, weights,



            ReportTheme.Body, ReportTheme.Navy, null, BorderSide.All);



        for (var i = 0; i < fields.Length; i++)



        {



            drow.Cells[i].CanGrow = true;



            var expr = i == numericSrColumn



                ? $"Iif([{BatchReportDataSet.Col.IsPlaceholder}], '', FormatString('{{0}}', [{fields[i]}]))"



                : Blank($"[{fields[i]}]");



            BindCell(drow.Cells[i], expr, aligns[i]);



        }



        detail.Controls.Add(dtab);



        detail.Controls.Add(EmptyLabel(0, 0, _content, 15));



        drb.Bands.Add(detail);







        return drb;



    }







    /// <summary>



    /// Wraps a field expression so the placeholder row prints blank instead of the raw



    /// nulls that would otherwise show as "—".



    /// </summary>



    private static string Blank(string fieldExpression) =>



        $"Iif([{BatchReportDataSet.Col.IsPlaceholder}], '', {fieldExpression})";







    /// <summary>



    /// The centred "no data available" line that replaces the row content when a section



    /// legitimately has nothing to show. It is bound to <c>IsPlaceholder</c> rather than



    /// toggled in code, so it survives a round trip through the End-User Designer.



    /// </summary>



    private XRLabel EmptyLabel(float x, float y, float w, float h)



    {



        var lbl = new XRLabel



        {



            Text = _opts.NoDataText,



            LocationF = new PointF(x, y),



            SizeF = new SizeF(w, h),



            Font = ReportTheme.EmptyNotice,



            ForeColor = ReportTheme.Slate,



            BackColor = ReportTheme.White,



            TextAlignment = DevExpress.XtraPrinting.TextAlignment.MiddleCenter,



            Borders = BorderSide.All,



            BorderColor = ReportTheme.Line,



        };



        lbl.ExpressionBindings.Add(new ExpressionBinding(



            "BeforePrint", "Visible", $"[{BatchReportDataSet.Col.IsPlaceholder}]"));



        return lbl;



    }







    // ---------------------------------------------------------------- footers



    private ReportFooterBand BuildReportFooter()



    {



        var band = new ReportFooterBand { HeightF = 58, PrintAtBottom = false };



        band.Controls.Add(Rule(0, 4, _content, ReportTheme.Line, 1f));



        band.Controls.Add(Label("\u2014 End of Report \u2014", 0, 8, _content, 14,



            ReportTheme.ColumnHeader, ReportTheme.Slate, null, TextAlignmentEx.MiddleCenter));



        _pageFooterPrinted = Label(



            string.Empty,



            0,



            0,



            _content,



            15,



            ReportTheme.Footer,



            ReportTheme.Slate);







        band.Controls.Add(_pageFooterPrinted);



        _footerProvenance = new XRLabel



        {



            Text = string.Empty,



            LocationF = new PointF(0, 24),



            SizeF = new SizeF(_content, 28),



            Font = ReportTheme.Footer,



            ForeColor = ReportTheme.Slate,



            Multiline = true,



            CanGrow = true,



        };



        // band.Controls.Add(_footerProvenance);



        return band;



    }



    private PageFooterBand BuildPageFooter()



    {



        var band = new PageFooterBand



        {



            HeightF = 22



        };







        band.Controls.Add(Rule(0, 2, _content, ReportTheme.Line, 1f));







        _pageFooterPrinted = Label(



            "",



            0,



            6,



            _content * 0.6f,



            12,



            ReportTheme.Footer,



            ReportTheme.Slate);







        band.Controls.Add(_pageFooterPrinted);



        _signCheckedBy = Label(



            "",



            20,



            25,



            300,



            18,



            ReportTheme.Body,



            ReportTheme.Navy);







        band.Controls.Add(_signCheckedBy);



        _signVerifiedBy = Label(



            "",



            380,



            25,



            300,



            18,



            ReportTheme.Body,



            ReportTheme.Navy);







        band.Controls.Add(_signVerifiedBy);



        band.Controls.Add(new XRPageInfo



        {



            PageInfo = DevExpress.XtraPrinting.PageInfo.NumberOfTotal,



            Format = "Page {0} of {1}",



            LocationF = new PointF(_content * 0.6f, 6),



            SizeF = new SizeF(_content * 0.4f, 12),



            Font = ReportTheme.Footer,



            ForeColor = ReportTheme.Slate,



            TextAlignment = DevExpress.XtraPrinting.TextAlignment.MiddleRight



        });







        return band;



    }



    private DetailReportBand BuildReasonForChangeBand()



    {



        var headers = new[]



        {



        "No.",



        "Date",



        "Time",



        "Parameter",



        "Old Value",



        "New Value",



        "Reason",



        "User"



    };







        var weights = new[]



        {



            0.35f,



            0.90f,



            0.80f,



            2.20f,   // Parameter



            1.00f,   // Old



            1.00f,   // New



            3.80f,   // Reason



            1.10f    // User



        };







        var fields = new[]



        {



        "Sr",



        "Date",



        "Time",



        "Parameter",



        "OldValue",



        "NewValue",



        "Reason",



        "User"



    };







        var aligns = new[]



        {



        TextAlignment.MiddleCenter,



        TextAlignment.MiddleCenter,



        TextAlignment.MiddleCenter,



        TextAlignment.MiddleLeft,



        TextAlignment.MiddleCenter,



        TextAlignment.MiddleCenter,



        TextAlignment.MiddleLeft,



        TextAlignment.MiddleCenter



    };







        var band = BuildTableSection(



            name: "DetailReport_ReasonForChange",



            level: 5,



            title: "Reason For Change",



            pageBreakBefore: true,



            headers: headers,



            weights: weights,



            fields: fields,



            aligns: aligns,



            numericSrColumn: 0);







        //--------------------------------------------------



        // Detail Formatting



        //--------------------------------------------------







        var header = band.Bands.OfType<GroupHeaderBand>().FirstOrDefault();







        if (header?.Controls.OfType<XRTable>().FirstOrDefault() is XRTable headerTable)



        {



            foreach (XRTableCell cell in headerTable.Rows[0].Cells)



            {



                cell.BackColor = Color.FromArgb(33, 45, 70);



                cell.ForeColor = Color.White;



                cell.Font = new Font("Segoe UI", 9, FontStyle.Bold);



                cell.Borders = BorderSide.All;



                cell.BorderColor = Color.WhiteSmoke;



                cell.TextAlignment = TextAlignment.MiddleCenter;



            }







            headerTable.Rows[0].Cells[3].TextAlignment = TextAlignment.MiddleLeft;



            headerTable.Rows[0].Cells[6].TextAlignment = TextAlignment.MiddleLeft;



        }







        var detail = band.Bands.OfType<DetailBand>().FirstOrDefault();







        if (detail?.Controls.OfType<XRTable>().FirstOrDefault() is XRTable detailTable)



        {



            //detail.HeightF = 18f;







            foreach (XRTableCell cell in detailTable.Rows[0].Cells)



            {



                cell.Font = new Font("Segoe UI", 9);



                cell.Borders = BorderSide.All;



                cell.BorderColor = Color.Gainsboro;



                cell.Multiline = true;



                cell.WordWrap = true;



                cell.CanGrow = true;



                cell.TextAlignment = TextAlignment.MiddleCenter;



            }







            detailTable.Rows[0].Cells[3].TextAlignment = TextAlignment.MiddleLeft;



            detailTable.Rows[0].Cells[6].TextAlignment = TextAlignment.MiddleLeft;



        }



        return band;



    }



    private XRPictureBox? Logo(string? path, float x, float y, float w, float h)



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



            LocationF = new PointF(x, y),



            SizeF = new SizeF(w, h),



            Sizing = DevExpress.XtraPrinting.ImageSizeMode.ZoomImage



        };



    }



    private void ApplyReportOptions()



    {



        var coverBand = Bands["CoverBand"] as ReportHeaderBand;



        if (coverBand != null)



            coverBand.Visible = _reportOptions.IncludeCoverPage;







        _infoDetail.Visible = _reportOptions.IncludeBatchSummary;



        _recipeParamBand.Visible = _reportOptions.IncludeRecipeParameters;



        _dataLogBand.Visible = _reportOptions.IncludeDataLog;



        _alarmBand.Visible = _reportOptions.IncludeAlarms;



        _reasonBand.Visible = _reportOptions.IncludeReasonForChange;



        _auditBand.Visible = _reportOptions.IncludeAuditTrail;



        _chartsBand.Visible = _reportOptions.IncludeTrendCharts;







        _reportFooter.Visible = _reportOptions.IncludeElectronicSignatures;







        _signCheckedBy.Visible = _reportOptions.IncludeElectronicSignatures;



        _signVerifiedBy.Visible = _reportOptions.IncludeElectronicSignatures;



    }



    //private PageFooterBand BuildPageFooter()



    //{



    //    var band = new PageFooterBand { HeightF = 22, PrintOn = PrintOnPages.NotWithReportHeader };



    //    band.Controls.Add(Rule(0, 2, _content, ReportTheme.Line, 1f));



    //    band.Controls.Add(Label($"{_recipeType} Batch Report",



    //        _content * 0.6f, 6, _content * 0.4f, 12, ReportTheme.Footer, ReportTheme.Slate,



    //        null, TextAlignmentEx.MiddleRight));



    //    return band;



    //}



}