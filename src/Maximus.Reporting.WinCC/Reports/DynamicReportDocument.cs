using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Printing;
using System.Globalization;
using System.IO;
using System.Linq;
using DevExpress.Utils;
using DevExpress.XtraCharts;
using DevExpress.XtraPrinting;
using DevExpress.XtraReports.UI;
using Maximus.Reporting.WinCC.Configuration;
using Maximus.Reporting.WinCC.Data;
using static Maximus.Reporting.WinCC.Reports.ReportBuilderKit;

namespace Maximus.Reporting.WinCC.Reports
{
    /// <summary>
    /// 100% Dynamic, metadata-driven DevExpress report document generator for WinCC.
    /// Renders pharmaceutical batch reports (Fitzpatrick CCS Roller Compactor,
    /// Tablet Press, Fluid Bed Dryer, Bin Blender, etc.) driven by database
    /// templates (08_global_pharma_dynamic_reporting_schema and 09_seed_global_pharma_and_ccs_templates).
    /// Fully compliant with 21 CFR Part 11 and EU Annex 11.
    /// </summary>
    public sealed class DynamicReportDocument : XtraReport
    {
        private readonly BatchReportModel _model;
        private readonly ReportingOptions _opts;
        private readonly ReportOptions _reportOptions;
        private readonly ReportTemplateModel _template;
        private readonly float _contentWidth;

        // INI-first identity and configuration properties (falls back to DB seed data if INI is unset)
        private string CompanyName =>
            !string.IsNullOrWhiteSpace(_opts.CompanyName) ? _opts.CompanyName : (_model.SiteConfiguration?.CompanyName ?? "Velox Automation");

        private string SiteName =>
            !string.IsNullOrWhiteSpace(_opts.SiteName) ? _opts.SiteName : (_model.SiteConfiguration?.SiteName ?? "");

        private string MachineModel =>
            !string.IsNullOrWhiteSpace(_opts.MachineModel) ? _opts.MachineModel : (_model.EquipmentProfile?.Model ?? _model.Machine ?? "CCS720");

        private string SerialNumber =>
            !string.IsNullOrWhiteSpace(_opts.SerialNumber) ? _opts.SerialNumber : (_model.EquipmentProfile?.SerialNumber ?? "");

        private string EquipmentId =>
            !string.IsNullOrWhiteSpace(_opts.EquipmentId) ? _opts.EquipmentId : (_model.EquipmentProfile?.AssetId ?? "");

        private string EquipmentName =>
            !string.IsNullOrWhiteSpace(_opts.EquipmentName) ? _opts.EquipmentName : (_model.EquipmentProfile?.Name ?? "Roller Compactor");

        private string FooterText =>
            !string.IsNullOrWhiteSpace(_opts.FooterText) ? _opts.FooterText : (_model.SiteConfiguration?.FooterText ?? "");

        private string? CoverLogoPath =>
            !string.IsNullOrWhiteSpace(_opts.LogoPath) ? _opts.LogoPath : _model.SiteConfiguration?.LogoPath;

        private string DateTimeFormatString =>
            !string.IsNullOrWhiteSpace(_opts.DateTimeFormat) ? _opts.DateTimeFormat : "dd-MMM-yyyy HH:mm:ss";

        private string DateFormatString =>
            !string.IsNullOrWhiteSpace(_opts.DateFormat) ? _opts.DateFormat : "dd-MMM-yyyy";

        private string TimeFormatString =>
            !string.IsNullOrWhiteSpace(_opts.TimeFormat) ? _opts.TimeFormat : "HH:mm:ss";

        private string NoDataTextString =>
            !string.IsNullOrWhiteSpace(_opts.NoDataText) ? _opts.NoDataText : "No data available";

        public DynamicReportDocument(BatchReportModel model, ReportingOptions opts, ReportOptions reportOptions)
        {
            _model = model;
            _opts = opts;
            _reportOptions = reportOptions ?? ReportOptions.Default;
            _template = model.Template ?? CreateDefaultCcsTemplate(model);

            // Apply [Theme] section from INI
            if (_opts.Theme != null)
            {
                ReportTheme.ApplyTheme(_opts.Theme);
            }

            // Page setup - prioritize INI PageSize if configured
            var isLetter = (!string.IsNullOrWhiteSpace(_opts.PageSize) && _opts.PageSize.Equals("Letter", StringComparison.OrdinalIgnoreCase)) ||
                           string.Equals(_template.PageSize, "Letter", StringComparison.OrdinalIgnoreCase);
            PaperKind = isLetter ? System.Drawing.Printing.PaperKind.Letter : System.Drawing.Printing.PaperKind.A4;
            Landscape = string.Equals(_template.Orientation, "Landscape", StringComparison.OrdinalIgnoreCase);
            Margins = new Margins(40, 40, 40, 40);

            var pageWidth = Landscape ? (isLetter ? 1100f : 1169f) : (isLetter ? 850f : 827f);
            _contentWidth = pageWidth - Margins.Left - Margins.Right;

            DisplayName = $"{_model.RecipeType} Batch Report - {_model.BatchId}";

            // 21 CFR Part 11 Draft Watermark until approved
            if (!_model.IsApproved && (_opts.DraftWatermarkUntilApproved || _template.RequireSignOff))
            {
                Watermark.Text = "DRAFT";
                Watermark.Font = new Font(ReportTheme.FontFamily, 64f, FontStyle.Bold);
                Watermark.ForeColor = Color.FromArgb(40, 220, 38, 38);
                Watermark.ShowBehind = true;
            }

            BuildDocument();
        }

        private void BuildDocument()
        {
            // 1. Page Header (Repeating on all pages except cover)
            Bands.Add(BuildPageHeader());

            // Root DetailBand required by DevExpress document engine
            Bands.Add(new DetailBand { HeightF = 0, Visible = false });

            // 2. Process Sections in Order
            var sections = _template.Sections.OrderBy(s => s.SortOrder).ToList();
            if (sections.Count == 0)
            {
                sections = CreateDefaultSections();
            }

            foreach (var section in sections)
            {
                if (!section.Visible) continue;

                var st = section.SectionType != null ? section.SectionType.ToUpperInvariant() : "";
                switch (st)
                {
                    case "COVERPAGE":
                    case "COVER":
                        if (_opts.PrintCoverPage && (_reportOptions == null || _reportOptions.IncludeCoverPage))
                        {
                            Bands.Add(BuildCoverBand(section));
                        }
                        break;
                    case "RECIPEPARAMETERS":
                    case "PARAMETERS":
                        if ((_reportOptions == null || _reportOptions.IncludeRecipeParameters) &&
                            BuildRecipeParametersBand(section) is { } paramBand)
                        {
                            Bands.Add(paramBand);
                        }
                        break;
                    case "PROCESSDATALOG":
                    case "DATALOG":
                        if ((_reportOptions == null || _reportOptions.IncludeDataLog) &&
                            BuildProcessDataLogBand(section) is { } dataLogBand)
                        {
                            Bands.Add(dataLogBand);
                        }
                        break;
                    case "ALARMS":
                    case "ALARMS_ARCHIVE":
                        if ((_reportOptions == null || _reportOptions.IncludeAlarms) &&
                            BuildAlarmsBand(section) is { } alarmBand)
                        {
                            Bands.Add(alarmBand);
                        }
                        break;
                    case "AUDITTRAIL":
                    case "AUDIT":
                        if ((_reportOptions == null || _reportOptions.IncludeAuditTrail) &&
                            BuildAuditTrailBand(section) is { } auditBand)
                        {
                            Bands.Add(auditBand);
                        }
                        break;
                    case "TRENDCHARTS":
                    case "CHARTS":
                        if (_opts.ShowTrendCharts && (_reportOptions == null || _reportOptions.IncludeTrendCharts) &&
                            BuildTrendChartsBand(section) is { } chartBand)
                        {
                            Bands.Add(chartBand);
                        }
                        break;
                    case "SIGNATURES":
                        if ((_reportOptions == null || _reportOptions.IncludeElectronicSignatures) &&
                            BuildSignaturesBand(section) is { } sigBand)
                        {
                            Bands.Add(sigBand);
                        }
                        break;
                    default:
                        Bands.Add(BuildGenericSectionBand(section));
                        break;
                }
            }

            // 3. Page Footer
            Bands.Add(BuildPageFooter());
        }

        // ------------------------------------------------------------------------
        // COVER PAGE
        // ------------------------------------------------------------------------
        private ReportHeaderBand BuildCoverBand(ReportTemplateSectionModel sec)
        {
            var band = new ReportHeaderBand
            {
                HeightF = 850f,
                PageBreak = PageBreak.AfterBand
            };

            var company = CompanyName;
            var site = SiteName;
            var modelName = MachineModel;
            var serial = SerialNumber;
            var assetId = EquipmentId;
            var footer = FooterText;

            float y = 40f;

            var logoPath = CoverLogoPath;
            var coverH = _opts.LogoCoverHeight <= 0 ? 70f : _opts.LogoCoverHeight;
            var coverW = _opts.LogoCoverWidth <= 0 ? 260f : _opts.LogoCoverWidth;

            if (CreateLogoBox(logoPath, (_contentWidth - coverW) / 2f, y, coverW, coverH) is { } brandLogo)
            {
                band.Controls.Add(brandLogo);
                y += coverH + 20f;
            }

            band.Controls.Add(Label((company ?? "").ToUpperInvariant(), 0, y, _contentWidth, 24, ReportTheme.Title, ReportTheme.Navy, null, TextAlignmentEx.MiddleCenter));
            y += 28f;
            band.Controls.Add(Label(site ?? "", 0, y, _contentWidth, 18, ReportTheme.Subtitle, ReportTheme.Slate, null, TextAlignmentEx.MiddleCenter));
            y += 35f;
            band.Controls.Add(Rule(0, y, _contentWidth, ReportTheme.Accent, 2f));
            y += 40f;

            band.Controls.Add(Label((sec.Title ?? "BATCH REPORT").ToUpperInvariant(), 0, y, _contentWidth, 36, ReportTheme.CoverTitle, ReportTheme.Navy, null, TextAlignmentEx.MiddleCenter));
            y += 45f;
            band.Controls.Add(Label($"BATCH ID: {_model.BatchId}", 0, y, _contentWidth, 22, ReportTheme.SectionHeading, ReportTheme.Accent, null, TextAlignmentEx.MiddleCenter));
            y += 60f;

            float startX = (_contentWidth - 500f) / 2f;
            if (startX < 0) startX = 20f;
            float w = 500f;

            void AddMetaRow(string label, string? val)
            {
                band.Controls.Add(Label(label, startX, y, 200f, 22, ReportTheme.BodyBold, ReportTheme.Slate, ReportTheme.HeaderFill, TextAlignmentEx.MiddleLeft, BorderSide.All));
                band.Controls.Add(Label(val ?? "—", startX + 200f, y, 300f, 22, ReportTheme.Body, ReportTheme.Navy, null, TextAlignmentEx.MiddleLeft, BorderSide.All));
                y += 23f;
            }

            AddMetaRow("Equipment Name :", EquipmentName);
            AddMetaRow("Machine Model :", modelName);
            AddMetaRow("Serial Number :", serial);
            AddMetaRow("Asset Tag / Equip ID :", assetId);
            AddMetaRow("Recipe Name :", _model.RecipeName);
            AddMetaRow("Product Name :", _model.ProductName);
            AddMetaRow("Batch / Lot Number :", _model.LotNo ?? _model.BatchId);
            AddMetaRow("Batch Start Time :", _model.StartTime.HasValue ? _model.StartTime.Value.ToString(DateTimeFormatString) : "—");
            AddMetaRow("Batch End Time :", _model.EndTime.HasValue ? _model.EndTime.Value.ToString(DateTimeFormatString) : "In Progress");
            AddMetaRow("Execution Duration :", _model.TotalTime ?? _model.Duration);
            AddMetaRow("Start Operator :", _model.StartUser ?? _model.Operator);

            y += 40f;

            band.Controls.Add(Label("REGULATORY SIGN-OFF STATUS", startX, y, w, 18, ReportTheme.ColumnHeader, ReportTheme.Navy, ReportTheme.HeaderFill, TextAlignmentEx.MiddleCenter, BorderSide.All));
            y += 20f;
            foreach (var sig in _model.SignOffs)
            {
                var statusText = sig.IsSigned ? $"Signed by {sig.SignedBy} on {sig.SignedOn?.ToString(DateTimeFormatString)}" : "Pending";
                var statusColor = sig.IsSigned ? ReportTheme.Ok : ReportTheme.Warn;
                band.Controls.Add(Label(sig.Caption, startX, y, 200f, 20, ReportTheme.BodyBold, ReportTheme.Slate, null, TextAlignmentEx.MiddleLeft, BorderSide.All));
                band.Controls.Add(Label(statusText, startX + 200f, y, 300f, 20, ReportTheme.Body, statusColor, null, TextAlignmentEx.MiddleLeft, BorderSide.All));
                y += 21f;
            }

            y += 40f;
            if (!string.IsNullOrWhiteSpace(footer))
            {
                band.Controls.Add(Label(footer, 0, y, _contentWidth, 16, ReportTheme.Footer, ReportTheme.Slate, null, TextAlignmentEx.MiddleCenter));
            }

            return band;
        }

        // ------------------------------------------------------------------------
        // PAGE HEADER (Repeating)
        // ------------------------------------------------------------------------
        private PageHeaderBand BuildPageHeader()
        {
            var showLogo = _opts.ShowLogoInPageHeader;
            var logoW = showLogo ? (_opts.LogoHeaderWidth <= 0 ? 110f : _opts.LogoHeaderWidth) : 0f;
            var logoH = showLogo ? (_opts.LogoHeaderHeight <= 0 ? 45f : _opts.LogoHeaderHeight) : 0f;

            var leftPath = !string.IsNullOrWhiteSpace(_opts.LeftLogoPath) ? _opts.LeftLogoPath : _opts.LogoPath;
            var rightPath = _opts.RightLogoPath;

            bool hasLeft = false;
            bool hasRight = false;

            var ruleY = Math.Max(logoH + 5f, 42f);
            var band = new PageHeaderBand { HeightF = ruleY + 12f };

            if (showLogo)
            {
                if (CreateLogoBox(leftPath, 0, 0, logoW, logoH) is { } leftLogo)
                {
                    band.Controls.Add(leftLogo);
                    hasLeft = true;
                }

                if (CreateLogoBox(rightPath, _contentWidth - logoW, 0, logoW, logoH) is { } rightLogo)
                {
                    band.Controls.Add(rightLogo);
                    hasRight = true;
                }
            }

            float textX = hasLeft ? logoW + 10f : 0f;
            float textW = _contentWidth - (hasLeft ? logoW + 10f : 0f) - (hasRight ? logoW + 10f : 0f);

            var company = CompanyName;
            var modelName = MachineModel;

            band.Controls.Add(Label($"{company} - {modelName} Batch Report", textX, 0, textW * 0.6f, 16, ReportTheme.BodyBold, ReportTheme.Navy));
            band.Controls.Add(Label($"Batch: {_model.BatchId}  |  Recipe: {_model.RecipeName ?? _model.RecipeType}", textX + textW * 0.6f, 0, textW * 0.4f, 16, ReportTheme.Body, ReportTheme.Slate, null, TextAlignmentEx.TopRight));

            var startTimeStr = _model.StartTime.HasValue ? _model.StartTime.Value.ToString(DateTimeFormatString) : "—";
            band.Controls.Add(Label($"Product: {_model.ProductName ?? "—"}  |  Start: {startTimeStr}", textX, 18, textW * 0.6f, 16, ReportTheme.Body, ReportTheme.Slate));
            band.Controls.Add(Label($"Printed: {DateTime.Now.ToString(DateTimeFormatString)} by {Environment.UserName}", textX + textW * 0.6f, 18, textW * 0.4f, 16, ReportTheme.Footer, ReportTheme.Slate, null, TextAlignmentEx.TopRight));

            band.Controls.Add(Rule(0, ruleY, _contentWidth, ReportTheme.Line, 1f));
            return band;
        }

        // ------------------------------------------------------------------------
        // RECIPE PARAMETERS BAND
        // ------------------------------------------------------------------------
        private DetailReportBand? BuildRecipeParametersBand(ReportTemplateSectionModel sec)
        {
            var paramsList = _model.RecipeParameters;
            if (paramsList.Count == 0 && !_opts.ShowEmptySections && !sec.ShowIfEmpty)
            {
                return null;
            }

            var detailReport = new DetailReportBand
            {
                PageBreak = (_opts.PageBreakBeforeSetpoints || sec.PageBreakBefore) ? PageBreak.BeforeBand : PageBreak.None
            };

            var header = new ReportHeaderBand { HeightF = 35f };
            header.Controls.Add(Label((sec.Title ?? "").ToUpperInvariant(), 0, 5, _contentWidth, 20, ReportTheme.SectionHeading, ReportTheme.Navy, ReportTheme.HeaderFill, TextAlignmentEx.MiddleLeft));
            header.Controls.Add(Rule(0, 27, _contentWidth, ReportTheme.Accent, 1.5f));

            float wName = _contentWidth * 0.45f;
            float wUnits = _contentWidth * 0.15f;
            float wStart = _contentWidth * 0.20f;
            float wEnd = _contentWidth * 0.20f;

            header.Controls.Add(Label("PARAMETER NAME", 0, 30, wName, 18, ReportTheme.ColumnHeader, ReportTheme.Navy, ReportTheme.HeaderFill, TextAlignmentEx.MiddleLeft, BorderSide.All));
            header.Controls.Add(Label("UNITS", wName, 30, wUnits, 18, ReportTheme.ColumnHeader, ReportTheme.Navy, ReportTheme.HeaderFill, TextAlignmentEx.MiddleCenter, BorderSide.All));
            header.Controls.Add(Label("START VALUE", wName + wUnits, 30, wStart, 18, ReportTheme.ColumnHeader, ReportTheme.Navy, ReportTheme.HeaderFill, TextAlignmentEx.MiddleRight, BorderSide.All));
            header.Controls.Add(Label("END VALUE", wName + wUnits + wStart, 30, wEnd, 18, ReportTheme.ColumnHeader, ReportTheme.Navy, ReportTheme.HeaderFill, TextAlignmentEx.MiddleRight, BorderSide.All));
            header.HeightF = 50f;
            detailReport.Bands.Add(header);

            var detail = new DetailBand { HeightF = 16f };
            if (paramsList.Count == 0)
            {
                detail.Controls.Add(Label(NoDataTextString, 0, 0, _contentWidth, 20, ReportTheme.EmptyNotice, ReportTheme.Slate, null, TextAlignmentEx.MiddleCenter));
                detail.HeightF = 25f;
                detailReport.Bands.Add(detail);
                return detailReport;
            }

            float y = 0;
            bool alt = false;
            foreach (var p in paramsList)
            {
                var back = alt ? ReportTheme.ZebraFill : Color.White;
                detail.Controls.Add(Label(p.Name, 0, y, wName, 16, ReportTheme.Body, ReportTheme.Navy, back, TextAlignmentEx.MiddleLeft, BorderSide.All));
                detail.Controls.Add(Label(p.Units ?? "—", wName, y, wUnits, 16, ReportTheme.Body, ReportTheme.Slate, back, TextAlignmentEx.MiddleCenter, BorderSide.All));
                detail.Controls.Add(Label(p.StartValue ?? "—", wName + wUnits, y, wStart, 16, ReportTheme.Body, ReportTheme.Navy, back, TextAlignmentEx.MiddleRight, BorderSide.All));
                detail.Controls.Add(Label(p.EndValue ?? "—", wName + wUnits + wStart, y, wEnd, 16, ReportTheme.Body, ReportTheme.Navy, back, TextAlignmentEx.MiddleRight, BorderSide.All));
                y += 16f;
                alt = !alt;
            }
            detail.HeightF = y + 5f;
            detailReport.Bands.Add(detail);

            return detailReport;
        }

        // ------------------------------------------------------------------------
        // PROCESS DATA LOG BAND (Dynamic Columns!)
        // ------------------------------------------------------------------------
        private DetailReportBand? BuildProcessDataLogBand(ReportTemplateSectionModel sec)
        {
            var logs = _model.DataLogs;
            if (logs.Count == 0 && !_opts.ShowEmptySections && !sec.ShowIfEmpty)
            {
                return null;
            }

            var detailReport = new DetailReportBand
            {
                PageBreak = (_opts.PageBreakBeforeDataLog || sec.PageBreakBefore) ? PageBreak.BeforeBand : PageBreak.None
            };

            var header = new ReportHeaderBand { HeightF = 55f };
            header.Controls.Add(Label((sec.Title ?? "").ToUpperInvariant(), 0, 5, _contentWidth, 20, ReportTheme.SectionHeading, ReportTheme.Navy, ReportTheme.HeaderFill, TextAlignmentEx.MiddleLeft));
            header.Controls.Add(Rule(0, 27, _contentWidth, ReportTheme.Accent, 1.5f));

            var fields = sec.Fields.Where(f => f.Visible).OrderBy(f => f.SortOrder).ToList();
            if (fields.Count == 0)
            {
                fields = _template.Fields.Where(f => f.TableSource == "ProcessDataLog" && f.Visible).OrderBy(f => f.SortOrder).ToList();
            }
            if (fields.Count == 0)
            {
                fields = GenerateDefaultDataLogFields();
            }

            fields = fields.Where(f => !string.Equals(f.SourceField, "DATE", StringComparison.OrdinalIgnoreCase)
                                    && !string.Equals(f.SourceField, "DATETEXT", StringComparison.OrdinalIgnoreCase)
                                    && !string.Equals(f.SourceField, "TIME", StringComparison.OrdinalIgnoreCase)
                                    && !string.Equals(f.SourceField, "TIMETEXT", StringComparison.OrdinalIgnoreCase)
                                    && !string.Equals(f.SourceField, "TIMESTAMP", StringComparison.OrdinalIgnoreCase)).ToList();

            bool showDate = _opts?.DataLogColumns?.Date ?? true;
            bool showTime = _opts?.DataLogColumns?.Time ?? true;
            if (!showDate && !showTime)
            {
                showDate = true;
                showTime = true;
            }

            float wDate = showDate ? 70f : 0f;
            float wTime = showTime ? 60f : 0f;
            float remainingWidth = _contentWidth - wDate - wTime;
            int colCount = Math.Max(1, fields.Count);
            float wCol = remainingWidth / colCount;

            float curX = 0f;
            if (showDate)
            {
                header.Controls.Add(Label("DATE", curX, 32, wDate, 20, ReportTheme.ColumnHeader, ReportTheme.Navy, ReportTheme.HeaderFill, TextAlignmentEx.MiddleCenter, BorderSide.All));
                curX += wDate;
            }
            if (showTime)
            {
                header.Controls.Add(Label("TIME", curX, 32, wTime, 20, ReportTheme.ColumnHeader, ReportTheme.Navy, ReportTheme.HeaderFill, TextAlignmentEx.MiddleCenter, BorderSide.All));
                curX += wTime;
            }

            foreach (var f in fields)
            {
                var caption = string.IsNullOrWhiteSpace(f.Units) ? f.Label : $"{f.Label}\n({f.Units})";
                header.Controls.Add(Label(caption, curX, 32, wCol, 20, ReportTheme.ColumnHeader, ReportTheme.Navy, ReportTheme.HeaderFill, TextAlignmentEx.MiddleCenter, BorderSide.All));
                curX += wCol;
            }
            detailReport.Bands.Add(header);

            var detail = new DetailBand { HeightF = 16f };
            if (logs.Count == 0)
            {
                detail.Controls.Add(Label(NoDataTextString, 0, 0, _contentWidth, 20, ReportTheme.EmptyNotice, ReportTheme.Slate, null, TextAlignmentEx.MiddleCenter));
                detail.HeightF = 25f;
                detailReport.Bands.Add(detail);
                return detailReport;
            }

            float y = 0;
            bool alt = false;
            foreach (var row in logs)
            {
                var back = alt ? ReportTheme.ZebraFill : Color.White;
                curX = 0f;

                if (showDate)
                {
                    var dateStr = (!string.IsNullOrWhiteSpace(row.DateText) ? row.DateText :
                                  (!string.IsNullOrWhiteSpace(row.Date) ? row.Date :
                                  (row.TimeStamp?.ToString(DateFormatString)))) ?? "—";
                    detail.Controls.Add(Label(dateStr, curX, y, wDate, 16, ReportTheme.Body, ReportTheme.Slate, back, TextAlignmentEx.MiddleCenter, BorderSide.All));
                    curX += wDate;
                }

                if (showTime)
                {
                    var timeStr = (!string.IsNullOrWhiteSpace(row.TimeText) ? row.TimeText :
                                  (!string.IsNullOrWhiteSpace(row.Time) ? row.Time :
                                  (row.TimeStamp?.ToString(TimeFormatString)))) ?? "—";
                    detail.Controls.Add(Label(timeStr, curX, y, wTime, 16, ReportTheme.Body, ReportTheme.Slate, back, TextAlignmentEx.MiddleCenter, BorderSide.All));
                    curX += wTime;
                }

                foreach (var f in fields)
                {
                    var rawVal = row.GetValue(f.SourceField);
                    var formatted = FormatValue(rawVal, f.DataType, f.FormatString);
                    var align = (f.Alignment ?? "").Equals("Right", StringComparison.OrdinalIgnoreCase) ? TextAlignmentEx.MiddleRight :
                                (f.Alignment ?? "").Equals("Center", StringComparison.OrdinalIgnoreCase) ? TextAlignmentEx.MiddleCenter : TextAlignmentEx.MiddleLeft;

                    detail.Controls.Add(Label(formatted, curX, y, wCol, 16, ReportTheme.Body, ReportTheme.Navy, back, align, BorderSide.All));
                    curX += wCol;
                }
                y += 16f;
                alt = !alt;
            }

            detail.HeightF = y + 5f;
            detailReport.Bands.Add(detail);
            return detailReport;
        }

        // ------------------------------------------------------------------------
        // ALARMS BAND
        // ------------------------------------------------------------------------
        private DetailReportBand? BuildAlarmsBand(ReportTemplateSectionModel sec)
        {
            var alarms = _model.Alarms;
            if (alarms.Count == 0 && !_opts.ShowEmptySections && !sec.ShowIfEmpty)
            {
                return null;
            }

            var detailReport = new DetailReportBand
            {
                PageBreak = (_opts.PageBreakBeforeAlarms || sec.PageBreakBefore) ? PageBreak.BeforeBand : PageBreak.None
            };

            var header = new ReportHeaderBand { HeightF = 50f };
            header.Controls.Add(Label((sec.Title ?? "").ToUpperInvariant(), 0, 5, _contentWidth, 20, ReportTheme.SectionHeading, ReportTheme.Navy, ReportTheme.HeaderFill, TextAlignmentEx.MiddleLeft));
            header.Controls.Add(Rule(0, 27, _contentWidth, ReportTheme.Accent, 1.5f));

            float wDate = 75f;
            float wTime = 65f;
            float wType = 60f;
            float wStatus = 45f;
            float wMsg = _contentWidth - wDate - wTime - wType - wStatus;

            header.Controls.Add(Label("DATE", 0, 30, wDate, 18, ReportTheme.ColumnHeader, ReportTheme.Navy, ReportTheme.HeaderFill, TextAlignmentEx.MiddleCenter, BorderSide.All));
            header.Controls.Add(Label("TIME", wDate, 30, wTime, 18, ReportTheme.ColumnHeader, ReportTheme.Navy, ReportTheme.HeaderFill, TextAlignmentEx.MiddleCenter, BorderSide.All));
            header.Controls.Add(Label("TYPE", wDate + wTime, 30, wType, 18, ReportTheme.ColumnHeader, ReportTheme.Navy, ReportTheme.HeaderFill, TextAlignmentEx.MiddleCenter, BorderSide.All));
            header.Controls.Add(Label("STATE", wDate + wTime + wType, 30, wStatus, 18, ReportTheme.ColumnHeader, ReportTheme.Navy, ReportTheme.HeaderFill, TextAlignmentEx.MiddleCenter, BorderSide.All));
            header.Controls.Add(Label("ALARM MESSAGE / DESCRIPTION", wDate + wTime + wType + wStatus, 30, wMsg, 18, ReportTheme.ColumnHeader, ReportTheme.Navy, ReportTheme.HeaderFill, TextAlignmentEx.MiddleLeft, BorderSide.All));
            detailReport.Bands.Add(header);

            var detail = new DetailBand { HeightF = 16f };
            if (alarms.Count == 0)
            {
                detail.Controls.Add(Label(NoDataTextString, 0, 0, _contentWidth, 20, ReportTheme.EmptyNotice, ReportTheme.Ok, null, TextAlignmentEx.MiddleCenter));
                detail.HeightF = 25f;
                detailReport.Bands.Add(detail);
                return detailReport;
            }

            float y = 0;
            bool alt = false;
            foreach (var a in alarms)
            {
                var back = alt ? ReportTheme.ZebraFill : Color.White;
                var isCameIn = string.Equals(a.State, "+", StringComparison.OrdinalIgnoreCase);
                var stateColor = isCameIn ? ReportTheme.Alarm : ReportTheme.Ok;

                detail.Controls.Add(Label(a.DateText ?? "—", 0, y, wDate, 16, ReportTheme.Body, ReportTheme.Navy, back, TextAlignmentEx.MiddleCenter, BorderSide.All));
                detail.Controls.Add(Label(a.TimeText ?? "—", wDate, y, wTime, 16, ReportTheme.Body, ReportTheme.Navy, back, TextAlignmentEx.MiddleCenter, BorderSide.All));
                detail.Controls.Add(Label(a.AlarmType ?? "Alarm", wDate + wTime, y, wType, 16, ReportTheme.Body, ReportTheme.Slate, back, TextAlignmentEx.MiddleCenter, BorderSide.All));
                detail.Controls.Add(Label(isCameIn ? "IN" : "OUT", wDate + wTime + wType, y, wStatus, 16, ReportTheme.BodyBold, stateColor, back, TextAlignmentEx.MiddleCenter, BorderSide.All));
                detail.Controls.Add(Label(a.Message ?? "—", wDate + wTime + wType + wStatus, y, wMsg, 16, ReportTheme.Body, ReportTheme.Navy, back, TextAlignmentEx.MiddleLeft, BorderSide.All));

                y += 16f;
                alt = !alt;
            }

            detail.HeightF = y + 5f;
            detailReport.Bands.Add(detail);
            return detailReport;
        }

        // ------------------------------------------------------------------------
        // AUDIT TRAIL BAND (21 CFR Part 11)
        // ------------------------------------------------------------------------
        private DetailReportBand? BuildAuditTrailBand(ReportTemplateSectionModel sec)
        {
            var audit = _model.AuditTrail;
            if (audit.Count == 0 && !_opts.ShowEmptySections && !sec.ShowIfEmpty)
            {
                return null;
            }

            var detailReport = new DetailReportBand
            {
                PageBreak = (_opts.PageBreakBeforeAudit || sec.PageBreakBefore) ? PageBreak.BeforeBand : PageBreak.None
            };

            var header = new ReportHeaderBand { HeightF = 50f };
            header.Controls.Add(Label((sec.Title ?? "").ToUpperInvariant(), 0, 5, _contentWidth, 20, ReportTheme.SectionHeading, ReportTheme.Navy, ReportTheme.HeaderFill, TextAlignmentEx.MiddleLeft));
            header.Controls.Add(Rule(0, 27, _contentWidth, ReportTheme.Accent, 1.5f));

            float wDate = 75f;
            float wTime = 65f;
            float wUser = 90f;
            float wOld = 90f;
            float wNew = 90f;
            float wEvent = _contentWidth - wDate - wTime - wUser - wOld - wNew;

            header.Controls.Add(Label("DATE", 0, 30, wDate, 18, ReportTheme.ColumnHeader, ReportTheme.Navy, ReportTheme.HeaderFill, TextAlignmentEx.MiddleCenter, BorderSide.All));
            header.Controls.Add(Label("TIME", wDate, 30, wTime, 18, ReportTheme.ColumnHeader, ReportTheme.Navy, ReportTheme.HeaderFill, TextAlignmentEx.MiddleCenter, BorderSide.All));
            header.Controls.Add(Label("PARAMETER / EVENT", wDate + wTime, 30, wEvent, 18, ReportTheme.ColumnHeader, ReportTheme.Navy, ReportTheme.HeaderFill, TextAlignmentEx.MiddleLeft, BorderSide.All));
            header.Controls.Add(Label("OLD VALUE", wDate + wTime + wEvent, 30, wOld, 18, ReportTheme.ColumnHeader, ReportTheme.Navy, ReportTheme.HeaderFill, TextAlignmentEx.MiddleLeft, BorderSide.All));
            header.Controls.Add(Label("NEW VALUE", wDate + wTime + wEvent + wOld, 30, wNew, 18, ReportTheme.ColumnHeader, ReportTheme.Navy, ReportTheme.HeaderFill, TextAlignmentEx.MiddleLeft, BorderSide.All));
            header.Controls.Add(Label("USER", wDate + wTime + wEvent + wOld + wNew, 30, wUser, 18, ReportTheme.ColumnHeader, ReportTheme.Navy, ReportTheme.HeaderFill, TextAlignmentEx.MiddleCenter, BorderSide.All));
            detailReport.Bands.Add(header);

            var detail = new DetailBand { HeightF = 16f };
            if (audit.Count == 0)
            {
                detail.Controls.Add(Label(NoDataTextString, 0, 0, _contentWidth, 20, ReportTheme.EmptyNotice, ReportTheme.Slate, null, TextAlignmentEx.MiddleCenter));
                detail.HeightF = 25f;
                detailReport.Bands.Add(detail);
                return detailReport;
            }

            float y = 0;
            bool alt = false;
            foreach (var r in audit)
            {
                var back = alt ? ReportTheme.ZebraFill : Color.White;
                detail.Controls.Add(Label(r.DateText ?? "—", 0, y, wDate, 16, ReportTheme.Body, ReportTheme.Navy, back, TextAlignmentEx.MiddleCenter, BorderSide.All));
                detail.Controls.Add(Label(r.TimeText ?? "—", wDate, y, wTime, 16, ReportTheme.Body, ReportTheme.Navy, back, TextAlignmentEx.MiddleCenter, BorderSide.All));
                detail.Controls.Add(Label(r.Event ?? "—", wDate + wTime, y, wEvent, 16, ReportTheme.Body, ReportTheme.Navy, back, TextAlignmentEx.MiddleLeft, BorderSide.All));
                detail.Controls.Add(Label(r.OldValue ?? "—", wDate + wTime + wEvent, y, wOld, 16, ReportTheme.Body, ReportTheme.Slate, back, TextAlignmentEx.MiddleLeft, BorderSide.All));
                detail.Controls.Add(Label(r.NewValue ?? "—", wDate + wTime + wEvent + wOld, y, wNew, 16, ReportTheme.Body, ReportTheme.Navy, back, TextAlignmentEx.MiddleLeft, BorderSide.All));
                detail.Controls.Add(Label(r.UserName ?? "—", wDate + wTime + wEvent + wOld + wNew, y, wUser, 16, ReportTheme.Body, ReportTheme.Navy, back, TextAlignmentEx.MiddleCenter, BorderSide.All));

                y += 16f;
                alt = !alt;
            }

            detail.HeightF = y + 5f;
            detailReport.Bands.Add(detail);
            return detailReport;
        }

        // ------------------------------------------------------------------------
        // DYNAMIC TREND CHARTS BAND
        // ------------------------------------------------------------------------
        private DetailReportBand? BuildTrendChartsBand(ReportTemplateSectionModel sec)
        {
            var detailReport = new DetailReportBand
            {
                PageBreak = sec.PageBreakBefore ? PageBreak.BeforeBand : PageBreak.None
            };

            var header = new ReportHeaderBand { HeightF = 35f };
            header.Controls.Add(Label((sec.Title ?? "").ToUpperInvariant(), 0, 5, _contentWidth, 20, ReportTheme.SectionHeading, ReportTheme.Navy, ReportTheme.HeaderFill, TextAlignmentEx.MiddleLeft));
            header.Controls.Add(Rule(0, 27, _contentWidth, ReportTheme.Accent, 1.5f));
            detailReport.Bands.Add(header);

            var detail = new DetailBand { HeightF = 100f };

            var charts = BuildChartsFromDynamicConfig();
            if (charts.Count == 0)
            {
                charts = sec.Charts.Where(c => c.Visible).OrderBy(c => c.SortOrder).ToList();
            }
            if (charts.Count == 0)
            {
                charts = _template.Charts.Where(c => c.Visible).OrderBy(c => c.SortOrder).ToList();
            }

            // Dynamic chart definition fallback based on TrendDataSource or available telemetry
            if (charts.Count == 0)
            {
                var preferredSource = (_opts.TrendDataSource ?? "Auto").Trim().ToUpperInvariant();
                if (preferredSource == "DATALOG")
                {
                    charts = CreateDefaultCcsCharts();
                }
                else if (preferredSource == "WINCCARCHIVE" || preferredSource == "WINCC" || preferredSource == "SQL")
                {
                    if (_model.Trends.Count > 0)
                        charts = GenerateWinCcArchiveChartsFromTrends(_model.Trends);
                    else if (_model.DataSet != null && _model.DataSet.TrendPoints.Rows.Count > 0)
                        charts = GenerateWinCcArchiveChartsFromDataSet(_model.DataSet);
                }
                else // "Auto"
                {
                    if (_model.DataLogs.Count > 0)
                    {
                        charts = CreateDefaultCcsCharts();
                    }
                    else if (_model.Trends.Count > 0)
                    {
                        charts = GenerateWinCcArchiveChartsFromTrends(_model.Trends);
                    }
                    else if (_model.DataSet != null && _model.DataSet.TrendPoints.Rows.Count > 0)
                    {
                        charts = GenerateWinCcArchiveChartsFromDataSet(_model.DataSet);
                    }
                }
            }

            bool hasData = _model.DataLogs.Count > 0 || _model.Trends.Count > 0 || (_model.DataSet != null && _model.DataSet.TrendPoints.Rows.Count > 0);
            if (charts.Count == 0 || !hasData)
            {
                if (!_opts.ShowEmptySections && !sec.ShowIfEmpty)
                {
                    return null;
                }
                detail.Controls.Add(Label(NoDataTextString, 0, 10, _contentWidth, 20, ReportTheme.EmptyNotice, ReportTheme.Slate, null, TextAlignmentEx.MiddleCenter));
                detail.HeightF = 40f;
                detailReport.Bands.Add(detail);
                return detailReport;
            }

            float y = 10f;
            float defaultChartH = _opts.TrendChartHeight > 0 ? (float)_opts.TrendChartHeight : 600f;

            int renderedCount = 0;
            foreach (var chartCfg in charts)
            {
                float chartH = _opts.TrendChartHeight > 0 ? (float)_opts.TrendChartHeight : (chartCfg.Height > 0 ? chartCfg.Height : defaultChartH);

                if (renderedCount > 0 || chartCfg.PageBreakBefore)
                {
                    detail.Controls.Add(new XRPageBreak { LocationF = new PointF(0, y) });
                    y += 5f;
                }

                var chart = new XRChart
                {
                    LocationF = new PointF(0, y),
                    SizeF = new SizeF(_contentWidth, chartH),
                    BorderColor = ReportTheme.Line,
                    Borders = BorderSide.All
                };

                // Chart Title
                chart.Titles.Add(new ChartTitle
                {
                    Text = (chartCfg.Title ?? "").ToUpperInvariant(),
                    Font = ReportTheme.SectionHeading,
                    TextColor = ReportTheme.Navy,
                    Alignment = StringAlignment.Center
                });

                var chartSource = !string.IsNullOrWhiteSpace(chartCfg.DataSource)
                    ? chartCfg.DataSource.Trim().ToUpperInvariant()
                    : (_opts.TrendDataSource ?? "AUTO").Trim().ToUpperInvariant();

                bool allowDataLog = chartSource == "AUTO" || chartSource == "DATALOG";
                bool allowArchive = chartSource == "AUTO" || chartSource == "WINCCARCHIVE" || chartSource == "WINCC" || chartSource == "SQL";

                // Add series first so DevExpress instantiates the XYDiagram
                foreach (var s in chartCfg.Series.OrderBy(s => s.SortOrder))
                {
                    var series = new Series(s.Title, ViewType.Line)
                    {
                        ArgumentScaleType = ScaleType.DateTime,
                        ValueScaleType = ScaleType.Numerical,
                        LabelsVisibility = DefaultBoolean.False
                    };
                    if (series.View is LineSeriesView lineView)
                    {
                        try
                        {
                            lineView.Color = ColorTranslator.FromHtml(s.ColorHex);
                        }
                        catch
                        {
                            lineView.Color = Color.Blue;
                        }
                        lineView.LineStyle.Thickness = s.LineWidth;
                        lineView.MarkerVisibility = DefaultBoolean.False;
                    }

                    // ── Dynamic Series Data Point Extraction ──
                    // Source 1: Check CCS Machine DataLog table columns
                    if (allowDataLog && _model.DataLogs.Count > 0)
                    {
                        foreach (var log in _model.DataLogs)
                        {
                            var ptTime = ResolveDataLogTime(log);
                            if (!ptTime.HasValue) continue;

                            var valObj = log.GetValue(s.SourceTag);
                            if (valObj != null && double.TryParse(valObj.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var dVal))
                            {
                                series.Points.Add(new SeriesPoint(ptTime.Value, dVal));
                            }
                        }
                    }

                    // Source 2: Check WinCC Process Archive / TagHistory (_model.Trends)
                    if (allowArchive && series.Points.Count == 0 && _model.Trends.Count > 0)
                    {
                        var matchedTrends = _model.Trends
                            .Where(t => string.Equals(t.Tag, s.SourceTag, StringComparison.OrdinalIgnoreCase)
                                     || string.Equals(t.Description, s.SourceTag, StringComparison.OrdinalIgnoreCase))
                            .ToList();

                        if (matchedTrends.Count == 0 && int.TryParse(s.SourceTag, out var vid))
                        {
                            matchedTrends = _model.Trends
                                .Where(t => string.Equals(t.Tag, vid.ToString(), StringComparison.OrdinalIgnoreCase)
                                         || string.Equals(t.Tag, $"Tag_{vid}", StringComparison.OrdinalIgnoreCase))
                                .ToList();
                        }

                        foreach (var tr in matchedTrends)
                        {
                            if (tr.Value.HasValue)
                            {
                                DateTime? ptTime = null;
                                if (!string.IsNullOrWhiteSpace(tr.TimeText))
                                {
                                    if (DateTime.TryParse(tr.TimeText, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt) ||
                                        DateTime.TryParse(tr.TimeText, CultureInfo.CurrentCulture, DateTimeStyles.None, out dt))
                                    {
                                        ptTime = dt;
                                    }
                                    else if (TimeSpan.TryParse(tr.TimeText, out var ts))
                                    {
                                        ptTime = (_model.StartTime?.Date ?? DateTime.Today).Add(ts);
                                    }
                                }
                                if (ptTime.HasValue)
                                {
                                    series.Points.Add(new SeriesPoint(ptTime.Value, tr.Value.Value));
                                }
                            }
                        }
                    }

                    // Source 3: Check WinCC Process Archive in _model.DataSet.TrendPoints
                    if (allowArchive && series.Points.Count == 0 && _model.DataSet != null && _model.DataSet.TrendPoints.Rows.Count > 0)
                    {
                        var tagKey = (s.SourceTag ?? "").Replace("'", "''");
                        var rows = _model.DataSet.TrendPoints.Select($"Tag='{tagKey}'", "TimeStamp ASC");
                        if (rows.Length == 0 && int.TryParse(s.SourceTag, out var tagNum))
                        {
                            rows = _model.DataSet.TrendPoints.Select($"Tag='{tagNum}' OR Tag='Tag_{tagNum}'", "TimeStamp ASC");
                        }
                        if (rows.Length == 0)
                        {
                            rows = _model.DataSet.TrendPoints.Rows.Cast<DataRow>()
                                .Where(r => string.Equals(Convert.ToString(r["Tag"])?.Trim(), s.SourceTag, StringComparison.OrdinalIgnoreCase))
                                .OrderBy(r => r["TimeStamp"] == DBNull.Value ? DateTime.MinValue : Convert.ToDateTime(r["TimeStamp"]))
                                .ToArray();
                        }

                        foreach (DataRow row in rows)
                        {
                            if (row["Value"] != DBNull.Value && double.TryParse(row["Value"].ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var val))
                            {
                                DateTime? ptTime = null;
                                if (row.Table.Columns.Contains("TimeStamp") && row["TimeStamp"] != DBNull.Value)
                                {
                                    ptTime = Convert.ToDateTime(row["TimeStamp"]);
                                }
                                else if (row.Table.Columns.Contains("TimeText") && row["TimeText"] != DBNull.Value)
                                {
                                    var sTime = row["TimeText"].ToString();
                                    if (DateTime.TryParse(sTime, out var dt)) ptTime = dt;
                                    else if (TimeSpan.TryParse(sTime, out var ts)) ptTime = (_model.StartTime?.Date ?? DateTime.Today).Add(ts);
                                }

                                if (ptTime.HasValue)
                                {
                                    series.Points.Add(new SeriesPoint(ptTime.Value, val));
                                }
                            }
                        }
                    }

                    if (series.Points.Count > 0)
                    {
                        chart.Series.Add(series);
                    }
                }

                // If no series had points, add all configured series as empty so the legend and coordinate grid still render
                if (chart.Series.Count == 0 && chartCfg.Series.Count > 0)
                {
                    foreach (var s in chartCfg.Series.OrderBy(s => s.SortOrder))
                    {
                        var emptySeries = new Series(s.Title, ViewType.Line)
                        {
                            ArgumentScaleType = ScaleType.DateTime,
                            ValueScaleType = ScaleType.Numerical,
                            LabelsVisibility = DefaultBoolean.False
                        };
                        chart.Series.Add(emptySeries);
                    }
                }

                // Configure XY Diagram safely on the existing instance
                if (chart.Diagram is XYDiagram diagram)
                {
                    diagram.AxisX.Title.Text = "Process Time";
                    diagram.AxisX.Title.Visibility = DefaultBoolean.True;
                    diagram.AxisX.Label.Angle = -45;
                    diagram.AxisX.GridLines.Visible = false;
                    diagram.AxisY.GridLines.Visible = true;

                    diagram.AxisX.DateTimeScaleOptions.MeasureUnit = DateTimeMeasureUnit.Second;
                    diagram.AxisX.DateTimeScaleOptions.GridAlignment = DateTimeGridAlignment.Minute;
                    diagram.AxisX.Label.TextPattern = "{A:" + (!string.IsNullOrWhiteSpace(_opts.TimeFormat) ? _opts.TimeFormat : "HH:mm:ss") + "}";

                    diagram.AxisX.WholeRange.Auto = true;
                    diagram.AxisX.VisualRange.Auto = true;

                    diagram.AxisY.Title.Text = chartCfg.PrimaryAxisTitle ?? "Value";
                    diagram.AxisY.Title.Visibility = DefaultBoolean.True;
                    if (chartCfg.PrimaryAxisMin.HasValue) diagram.AxisY.WholeRange.MinValue = chartCfg.PrimaryAxisMin.Value;
                    if (chartCfg.PrimaryAxisMax.HasValue) diagram.AxisY.WholeRange.MaxValue = chartCfg.PrimaryAxisMax.Value;
                    diagram.AxisY.WholeRange.Auto = !chartCfg.PrimaryAxisMin.HasValue && !chartCfg.PrimaryAxisMax.HasValue;

                    // Configure Secondary Y Axis if configured (e.g. Roll Gap mm alongside Roll Force kN/cm)
                    if (!string.IsNullOrWhiteSpace(chartCfg.SecondaryAxisTitle))
                    {
                        var secAxis = new SecondaryAxisY("SecondaryY")
                        {
                            Title = { Text = chartCfg.SecondaryAxisTitle, Visibility = DefaultBoolean.True }
                        };
                        diagram.SecondaryAxesY.Add(secAxis);

                        foreach (var s in chartCfg.Series.Where(s => s.UseSecondaryAxis))
                        {
                            var ser = chart.Series[s.Title];
                            if (ser?.View is LineSeriesView lsv)
                            {
                                lsv.AxisY = secAxis;
                            }
                        }
                    }
                }

                detail.Controls.Add(chart);
                y += chartH + 25f;
                renderedCount++;
            }

            detail.HeightF = y + 10f;
            detailReport.Bands.Add(detail);
            return detailReport;
        }

        private DateTime? ResolveDataLogTime(DataLogRow log)
        {
            if (log.TimeStamp.HasValue)
            {
                var t = log.TimeStamp.Value;
                return t.Kind == DateTimeKind.Utc ? t.ToLocalTime() : t;
            }

            if (!string.IsNullOrWhiteSpace(log.DateText) && !string.IsNullOrWhiteSpace(log.TimeText))
            {
                var combined = $"{log.DateText.Trim()} {log.TimeText.Trim()}";
                if (DateTime.TryParse(combined, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt) ||
                    DateTime.TryParse(combined, CultureInfo.CurrentCulture, DateTimeStyles.None, out dt))
                {
                    return dt;
                }
            }

            if (!string.IsNullOrWhiteSpace(log.TimeText))
            {
                if (TimeSpan.TryParse(log.TimeText, out var ts))
                {
                    var baseDate = _model.StartTime?.Date ?? DateTime.Today;
                    return baseDate.Add(ts);
                }
                if (DateTime.TryParse(log.TimeText, out var dt))
                {
                    var baseDate = _model.StartTime?.Date ?? DateTime.Today;
                    return baseDate.Add(dt.TimeOfDay);
                }
            }

            return null;
        }

        // ------------------------------------------------------------------------
        // SIGNATURES BAND (21 CFR Part 11 / EU Annex 11 Compliance)
        // ------------------------------------------------------------------------
        private ReportFooterBand BuildSignaturesBand(ReportTemplateSectionModel sec)
        {
            var band = new ReportFooterBand
            {
                HeightF = 200f,
                PageBreak = sec.PageBreakBefore ? PageBreak.BeforeBand : PageBreak.None
            };

            float y = 15f;
            band.Controls.Add(Label((sec.Title ?? "").ToUpperInvariant(), 0, y, _contentWidth, 20, ReportTheme.SectionHeading, ReportTheme.Navy, ReportTheme.HeaderFill, TextAlignmentEx.MiddleLeft));
            y += 22f;
            band.Controls.Add(Rule(0, y, _contentWidth, ReportTheme.Accent, 1.5f));
            y += 15f;

            band.Controls.Add(Label(
                "ELECTRONIC SIGNATURE RECORD (21 CFR Part 11 / EU Annex 11 Compliant)\r\n" +
                "By signing below, the undersigned acknowledges that this batch record has been reviewed in accordance with approved SOPs.",
                0, y, _contentWidth, 24, ReportTheme.Footer, ReportTheme.Slate, null, TextAlignmentEx.TopLeft));
            y += 30f;

            var signOffs = new List<BatchSignOffRecord>(_model.SignOffs ?? Enumerable.Empty<BatchSignOffRecord>());
            if (signOffs.Count == 0)
            {
                signOffs.Add(new BatchSignOffRecord
                {
                    StepNumber = 1,
                    RoleName = "Operator",
                    Caption = "Operator:",
                    Meaning = "Batch Execution Operator",
                    SignedBy = _model.Operator
                });
                signOffs.Add(new BatchSignOffRecord
                {
                    StepNumber = 2,
                    RoleName = "QA Officer",
                    Caption = "QA Reviewer:",
                    Meaning = "QA Disposition Approval",
                    SignedBy = _model.ApprovedBy,
                    SignedOn = _model.ApprovedOn
                });
            }

            int count = Math.Max(1, signOffs.Count);
            float boxW = (_contentWidth - ((count - 1) * 15f)) / count;

            for (int i = 0; i < count; i++)
            {
                var sig = signOffs[i];
                float boxX = i * (boxW + 15f);
                float curY = y;

                band.Controls.Add(Label(sig.Caption.ToUpperInvariant(), boxX, curY, boxW, 18, ReportTheme.ColumnHeader, ReportTheme.Navy, ReportTheme.HeaderFill, TextAlignmentEx.MiddleCenter, BorderSide.All));
                curY += 19f;

                var signStatus = sig.IsSigned ? "DIGITALLY SIGNED" : "PENDING SIGNATURE";
                var statusColor = sig.IsSigned ? ReportTheme.Ok : ReportTheme.Warn;
                band.Controls.Add(Label(signStatus, boxX, curY, boxW, 18, ReportTheme.BodyBold, statusColor, null, TextAlignmentEx.MiddleCenter, BorderSide.Left | BorderSide.Right));
                curY += 19f;

                band.Controls.Add(Label($"Name: {sig.SignedBy ?? "—"}", boxX, curY, boxW, 16, ReportTheme.Body, ReportTheme.Navy, null, TextAlignmentEx.MiddleLeft, BorderSide.Left | BorderSide.Right));
                curY += 17f;

                var dateStr = sig.SignedOn.HasValue ? sig.SignedOn.Value.ToString(DateTimeFormatString) : "—";
                band.Controls.Add(Label($"Date: {dateStr}", boxX, curY, boxW, 16, ReportTheme.Body, ReportTheme.Slate, null, TextAlignmentEx.MiddleLeft, BorderSide.Left | BorderSide.Right));
                curY += 17f;

                band.Controls.Add(Label($"Meaning: {sig.Meaning}", boxX, curY, boxW, 20, ReportTheme.Footer, ReportTheme.Slate, null, TextAlignmentEx.MiddleLeft, BorderSide.Left | BorderSide.Right | BorderSide.Bottom));
            }

            band.HeightF = y + 100f;
            return band;
        }

        private DetailReportBand BuildGenericSectionBand(ReportTemplateSectionModel sec)
        {
            var detailReport = new DetailReportBand();
            var header = new ReportHeaderBand { HeightF = 30f };
            header.Controls.Add(Label((sec.Title ?? "").ToUpperInvariant(), 0, 5, _contentWidth, 20, ReportTheme.SectionHeading, ReportTheme.Navy, ReportTheme.HeaderFill, TextAlignmentEx.MiddleLeft));
            detailReport.Bands.Add(header);
            return detailReport;
        }

        // ------------------------------------------------------------------------
        // PAGE FOOTER (Attribution on every page)
        // ------------------------------------------------------------------------
        private PageFooterBand BuildPageFooter()
        {
            var band = new PageFooterBand { HeightF = 30f };
            band.Controls.Add(Rule(0, 2, _contentWidth, ReportTheme.Line, 1f));

            var site = SiteName;
            var printedBy = !string.IsNullOrWhiteSpace(_model.PrintedBy) ? _model.PrintedBy : Environment.UserName;
            band.Controls.Add(Label(
                $"CONTROLLED GMP DOCUMENT - {site} - Batch: {_model.BatchId} - Printed: {DateTime.Now.ToString(DateTimeFormatString)} by {printedBy}",
                0, 8, _contentWidth * 0.75f, 14, ReportTheme.Footer, ReportTheme.Slate));

            band.Controls.Add(new XRPageInfo
            {
                PageInfo = PageInfo.NumberOfTotal,
                Format = "Page {0} of {1}",
                LocationF = new PointF(_contentWidth * 0.75f, 8),
                SizeF = new SizeF(_contentWidth * 0.25f, 14),
                Font = ReportTheme.Footer,
                ForeColor = ReportTheme.Slate,
                TextAlignment = TextAlignment.MiddleRight
            });

            return band;
        }

        // ------------------------------------------------------------------------
        // HELPERS & FALLBACKS
        // ------------------------------------------------------------------------
        private static string FormatValue(object? value, string dataType, string? formatString)
        {
            if (value == null || value is DBNull) return "—";
            try
            {
                var dt = dataType != null ? dataType.ToUpperInvariant() : "";
                if (dt == "NUMBER" && value is IFormattable num)
                    return num.ToString(formatString ?? "0.00", null);
                if (dt == "DATETIME" && value is DateTime dtm)
                    return dtm.ToString(formatString ?? "dd-MMM-yyyy HH:mm:ss");
                if (dt == "BOOL" && value is bool b)
                    return b ? "YES" : "NO";
                return value.ToString() ?? "—";
            }
            catch
            {
                return value.ToString() ?? "—";
            }
        }

        private static ReportTemplateModel CreateDefaultCcsTemplate(BatchReportModel model)
        {
            var t = new ReportTemplateModel
            {
                TemplateKey = "CCS-STANDARD",
                Name = "CCS Roller Compactor Standard",
                RecipeType = model.RecipeType,
                PageSize = "A4",
                Orientation = "Portrait",
                RequireSignOff = true,
                ShowEmptySections = true
            };
            t.Sections = CreateDefaultSections();
            return t;
        }

        private static List<ReportTemplateSectionModel> CreateDefaultSections()
        {
            return new List<ReportTemplateSectionModel>
            {
                new ReportTemplateSectionModel { SectionKey = "Cover", Title = "BATCH REPORT", SectionType = "CoverPage", SortOrder = 1, PageBreakBefore = false },
                new ReportTemplateSectionModel { SectionKey = "Params", Title = "RECIPE PARAMETERS", SectionType = "RecipeParameters", SortOrder = 2, PageBreakBefore = true },
                new ReportTemplateSectionModel { SectionKey = "Alarms", Title = "BATCH ALARMS", SectionType = "Alarms", SortOrder = 3, PageBreakBefore = true },
                new ReportTemplateSectionModel { SectionKey = "DataLog", Title = "BATCH DATALOG", SectionType = "ProcessDataLog", SortOrder = 4, PageBreakBefore = true },
                new ReportTemplateSectionModel { SectionKey = "Audit", Title = "AUDIT LOGS", SectionType = "AuditTrail", SortOrder = 5, PageBreakBefore = true },
                new ReportTemplateSectionModel { SectionKey = "Charts", Title = "PROCESS TREND CHARTS", SectionType = "TrendCharts", SortOrder = 6, PageBreakBefore = true },
                new ReportTemplateSectionModel { SectionKey = "Signatures", Title = "BATCH SIGN-OFF", SectionType = "Signatures", SortOrder = 7, PageBreakBefore = false },
            };
        }

        private List<ReportTemplateChartModel> BuildChartsFromDynamicConfig()
        {
            var list = new List<ReportTemplateChartModel>();
            if (_opts.DynamicTrendCharts == null || _opts.DynamicTrendCharts.Count == 0) return list;

            var colors = new[] { "#1976D2", "#D32F2F", "#388E3C", "#F57C00", "#7B1FA2", "#00BCD4", "#E91E63", "#009688" };
            int cOrder = 1;
            foreach (var def in _opts.DynamicTrendCharts)
            {
                var chart = new ReportTemplateChartModel
                {
                    Title = def.Title,
                    PrimaryAxisTitle = !string.IsNullOrWhiteSpace(def.YAxisTitle) ? def.YAxisTitle : "Process Values",
                    Height = def.Height > 0 ? def.Height : (_opts.TrendChartHeight > 0 ? (float)_opts.TrendChartHeight : 450f),
                    PageBreakBefore = def.PageBreakBefore,
                    DataSource = !string.IsNullOrWhiteSpace(def.Source) ? def.Source : _opts.TrendDataSource,
                    SortOrder = cOrder++,
                    Visible = true
                };

                int sOrder = 1;
                foreach (var tag in def.Tags)
                {
                    var label = _opts.DescriptionFor(tag);
                    if (string.IsNullOrWhiteSpace(label)) label = tag;

                    chart.Series.Add(new ReportTemplateChartSeriesModel
                    {
                        SourceTag = tag,
                        Title = label,
                        ColorHex = colors[(sOrder - 1) % colors.Length],
                        LineWidth = 2,
                        SortOrder = sOrder++
                    });
                }
                list.Add(chart);
            }
            return list;
        }

        private List<ReportTemplateChartModel> CreateDefaultCcsCharts()
        {
            var model = _model.Machine ?? _model.EquipmentProfile?.Model ?? "CCS720";
            var is1025 = model.IndexOf("1025", StringComparison.OrdinalIgnoreCase) >= 0;

            var loadChart = new ReportTemplateChartModel
            {
                Title = "LOAD TRENDS",
                Height = 600f,
                SortOrder = 1,
                PrimaryAxisTitle = "Current (Amps)",
                PageBreakBefore = true,
                Visible = true
            };
            loadChart.Series.Add(new ReportTemplateChartSeriesModel { SourceTag = "HFS_CURRENT", Title = "HFS Current", SeriesType = "Line", ColorHex = "#1976D2", LineWidth = 2, SortOrder = 1 });
            loadChart.Series.Add(new ReportTemplateChartSeriesModel { SourceTag = "VFS_CURRENT", Title = "VFS Current", SeriesType = "Line", ColorHex = "#D32F2F", LineWidth = 2, SortOrder = 2 });
            if (is1025)
            {
                loadChart.Series.Add(new ReportTemplateChartSeriesModel { SourceTag = "IFS_CURRENT", Title = "IFS Current", SeriesType = "Line", ColorHex = "#00BCD4", LineWidth = 2, SortOrder = 3 });
                loadChart.Series.Add(new ReportTemplateChartSeriesModel { SourceTag = "SB_CURRENT", Title = "Sheet Breaker Current", SeriesType = "Line", ColorHex = "#9C27B0", LineWidth = 2, SortOrder = 4 });
            }
            loadChart.Series.Add(new ReportTemplateChartSeriesModel { SourceTag = "ROLLS_CURRENT", Title = "Rolls Current", SeriesType = "Line", ColorHex = "#388E3C", LineWidth = 2, SortOrder = 5 });
            loadChart.Series.Add(new ReportTemplateChartSeriesModel { SourceTag = "MILL_CURENT", Title = "Mill Current", SeriesType = "Line", ColorHex = "#F57C00", LineWidth = 2, SortOrder = 6 });

            var speedChart = new ReportTemplateChartModel
            {
                Title = "SPEED TRENDS",
                Height = 600f,
                SortOrder = 2,
                PrimaryAxisTitle = "Speed (RPM)",
                PageBreakBefore = true,
                Visible = true
            };
            speedChart.Series.Add(new ReportTemplateChartSeriesModel { SourceTag = "HFS_SPEED", Title = "HFS Speed", SeriesType = "Line", ColorHex = "#1976D2", LineWidth = 2, SortOrder = 1 });
            speedChart.Series.Add(new ReportTemplateChartSeriesModel { SourceTag = "VFS_SPEED", Title = "VFS Speed", SeriesType = "Line", ColorHex = "#D32F2F", LineWidth = 2, SortOrder = 2 });
            if (is1025)
            {
                speedChart.Series.Add(new ReportTemplateChartSeriesModel { SourceTag = "IFS_SPEED", Title = "IFS Speed", SeriesType = "Line", ColorHex = "#00BCD4", LineWidth = 2, SortOrder = 3 });
                speedChart.Series.Add(new ReportTemplateChartSeriesModel { SourceTag = "SB_SPEED", Title = "Sheet Breaker Speed", SeriesType = "Line", ColorHex = "#9C27B0", LineWidth = 2, SortOrder = 4 });
            }
            speedChart.Series.Add(new ReportTemplateChartSeriesModel { SourceTag = "ROLLS_SPEED", Title = "Rolls Speed", SeriesType = "Line", ColorHex = "#388E3C", LineWidth = 2, SortOrder = 5 });
            speedChart.Series.Add(new ReportTemplateChartSeriesModel { SourceTag = "MILL_SPEED", Title = "Mill Speed", SeriesType = "Line", ColorHex = "#F57C00", LineWidth = 2, SortOrder = 6 });

            var rollChart = new ReportTemplateChartModel
            {
                Title = "ROLL GAP & FORCE TRENDS",
                Height = 600f,
                SortOrder = 3,
                PrimaryAxisTitle = "Roll Force (kN/cm)",
                SecondaryAxisTitle = "Roll Gap (mm)",
                PageBreakBefore = true,
                Visible = true
            };
            rollChart.Series.Add(new ReportTemplateChartSeriesModel { SourceTag = "ROLLS_FORCE", Title = "Roll Force (kN/cm)", SeriesType = "Line", ColorHex = "#C2185B", LineWidth = 2, UseSecondaryAxis = false, SortOrder = 1 });
            rollChart.Series.Add(new ReportTemplateChartSeriesModel { SourceTag = "ROLLS_GAP", Title = "Roll Gap (mm)", SeriesType = "Line", ColorHex = "#7B1FA2", LineWidth = 2, UseSecondaryAxis = true, SortOrder = 2 });

            return new List<ReportTemplateChartModel> { loadChart, speedChart, rollChart };
        }

        private List<ReportTemplateChartModel> GenerateWinCcArchiveChartsFromTrends(List<TrendRow> trends)
        {
            var distinctTags = trends
                .Select(t => t.Tag)
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var list = new List<ReportTemplateChartModel>();
            var colors = new[] { "#1976D2", "#D32F2F", "#388E3C", "#F57C00", "#7B1FA2", "#0097A7" };

            for (int i = 0; i < distinctTags.Count; i += 4)
            {
                var chunk = distinctTags.Skip(i).Take(4).ToList();
                var chart = new ReportTemplateChartModel
                {
                    Title = distinctTags.Count <= 4 ? "WinCC Process Archive Trends" : $"WinCC Process Archive Trends - Group {list.Count + 1}",
                    Height = 600f,
                    SortOrder = list.Count + 1,
                    PrimaryAxisTitle = "Process Values",
                    PageBreakBefore = true,
                    Visible = true
                };

                int sOrder = 1;
                foreach (var tag in chunk)
                {
                    var sample = trends.FirstOrDefault(t => string.Equals(t.Tag, tag, StringComparison.OrdinalIgnoreCase));
                    var label = sample?.Description ?? _opts.DescriptionFor(tag);
                    if (string.IsNullOrWhiteSpace(label)) label = tag!;

                    chart.Series.Add(new ReportTemplateChartSeriesModel
                    {
                        SourceTag = tag!,
                        Title = label,
                        SeriesType = "Line",
                        ColorHex = colors[(sOrder - 1) % colors.Length],
                        LineWidth = 2,
                        SortOrder = sOrder++
                    });
                }

                list.Add(chart);
            }

            return list;
        }

        private List<ReportTemplateChartModel> GenerateWinCcArchiveChartsFromDataSet(BatchReportDataSet ds)
        {
            var distinctTags = ds.TrendPoints.Rows.Cast<DataRow>()
                .Select(r => Convert.ToString(r["Tag"])?.Trim())
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var list = new List<ReportTemplateChartModel>();
            var colors = new[] { "#1976D2", "#D32F2F", "#388E3C", "#F57C00", "#7B1FA2", "#0097A7" };

            for (int i = 0; i < distinctTags.Count; i += 4)
            {
                var chunk = distinctTags.Skip(i).Take(4).ToList();
                var chart = new ReportTemplateChartModel
                {
                    Title = distinctTags.Count <= 4 ? "WinCC Process Archive Trends" : $"WinCC Process Archive Trends - Group {list.Count + 1}",
                    Height = 600f,
                    SortOrder = list.Count + 1,
                    PrimaryAxisTitle = "Process Values",
                    PageBreakBefore = true,
                    Visible = true
                };

                int sOrder = 1;
                foreach (var tag in chunk)
                {
                    var label = _opts.DescriptionFor(tag);
                    if (string.IsNullOrWhiteSpace(label)) label = tag!;

                    chart.Series.Add(new ReportTemplateChartSeriesModel
                    {
                        SourceTag = tag!,
                        Title = label,
                        SeriesType = "Line",
                        ColorHex = colors[(sOrder - 1) % colors.Length],
                        LineWidth = 2,
                        SortOrder = sOrder++
                    });
                }

                list.Add(chart);
            }

            return list;
        }

        private List<ReportTemplateFieldModel> GenerateDefaultDataLogFields()
        {
            var cols = _opts.DataLogColumns;
            var list = new List<ReportTemplateFieldModel>();
            int order = 1;

            void AddIf(bool enabled, string source, string label, string units, string align = "Right", string fmt = "0.0")
            {
                if (enabled)
                {
                    list.Add(new ReportTemplateFieldModel
                    {
                        TableSource = "ProcessDataLog",
                        SourceField = source,
                        Label = label,
                        Units = units,
                        DataType = "Number",
                        FormatString = fmt,
                        Alignment = align,
                        SortOrder = order++,
                        Visible = true
                    });
                }
            }

            AddIf(cols.HFSAmp, "HFS_CURRENT", "HFS Current", _opts.CurrentUnits);
            AddIf(cols.HFSRpm, "HFS_SPEED", "HFS Speed", _opts.SpeedUnits, fmt: "0");
            AddIf(cols.VFSAmp, "VFS_CURRENT", "VFS Current", _opts.CurrentUnits);
            AddIf(cols.VFSRpm, "VFS_SPEED", "VFS Speed", _opts.SpeedUnits, fmt: "0");
            AddIf(cols.IFSAmp, "IFS_CURRENT", "IFS Current", _opts.CurrentUnits);
            AddIf(cols.IFSRpm, "IFS_SPEED", "IFS Speed", _opts.SpeedUnits, fmt: "0");
            AddIf(cols.RollsAmp, "ROLLS_CURRENT", "Rolls Current", _opts.CurrentUnits);
            AddIf(cols.RollsRpm, "ROLLS_SPEED", "Rolls Speed", _opts.SpeedUnits, fmt: "0");
            AddIf(cols.RollForce, "ROLLS_FORCE", "Roll Force", _opts.ForceUnits);
            AddIf(cols.RollGap, "ROLLS_GAP", "Roll Gap", _opts.GapUnits);
            AddIf(cols.MillAmp, "MILL_CURENT", "Mill Current", _opts.CurrentUnits);
            AddIf(cols.MillRpm, "MILL_SPEED", "Mill Speed", _opts.SpeedUnits, fmt: "0");
            AddIf(cols.WaterInlet, "WATER_INLET", cols.WaterInletCaption, _opts.TemperatureUnits, fmt: _opts.DataLogNumberFormats.WaterInlet);
            AddIf(cols.WaterOutlet, "WATER_OUTLET", cols.WaterOutletCaption, _opts.TemperatureUnits, fmt: _opts.DataLogNumberFormats.WaterOutlet);
            AddIf(cols.VacuumDeaeration, "VACUUM_DE_AERATION", cols.VacuumDeaerationCaption, _opts.FlowUnits ?? "LPM", fmt: _opts.DataLogNumberFormats.VacuumDeaeration);

            if (cols.ShowCustomColumns && cols.CustomColumns != null)
            {
                foreach (var cc in cols.CustomColumns)
                {
                    if (string.IsNullOrWhiteSpace(cc.Name) || !cc.Visible) continue;
                    AddIf(true, cc.Name, !string.IsNullOrWhiteSpace(cc.Caption) ? cc.Caption : cc.Name, "", fmt: cc.Format);
                }
            }

            if (list.Count == 0)
            {
                list.Add(new ReportTemplateFieldModel { SourceField = "HFS_CURRENT", Label = "HFS Current", Units = "A", SortOrder = 1, Visible = true, Alignment = "Right" });
                list.Add(new ReportTemplateFieldModel { SourceField = "HFS_SPEED", Label = "HFS Speed", Units = "RPM", SortOrder = 2, Visible = true, Alignment = "Right" });
                list.Add(new ReportTemplateFieldModel { SourceField = "VFS_CURRENT", Label = "VFS Current", Units = "A", SortOrder = 3, Visible = true, Alignment = "Right" });
                list.Add(new ReportTemplateFieldModel { SourceField = "VFS_SPEED", Label = "VFS Speed", Units = "RPM", SortOrder = 4, Visible = true, Alignment = "Right" });
                list.Add(new ReportTemplateFieldModel { SourceField = "ROLLS_FORCE", Label = "Roll Force", Units = "kN/cm", SortOrder = 5, Visible = true, Alignment = "Right" });
                list.Add(new ReportTemplateFieldModel { SourceField = "ROLLS_GAP", Label = "Roll Gap", Units = "mm", SortOrder = 6, Visible = true, Alignment = "Right" });
            }

            return list;
        }

        private XRPictureBox? CreateLogoBox(string? path, float x, float y, float w, float h)
        {
            if (string.IsNullOrWhiteSpace(path)) return null;

            string? resolved = null;
            if (Path.IsPathRooted(path) && File.Exists(path))
            {
                resolved = path;
            }
            else
            {
                var candidates = new[]
                {
                    Path.Combine(Directory.GetCurrentDirectory(), path),
                    Path.Combine(AppDomain.CurrentDomain.BaseDirectory, path),
                    Path.Combine(AppContext.BaseDirectory, path),
                    Path.Combine(Path.GetDirectoryName(typeof(DynamicReportDocument).Assembly.Location) ?? "", path),
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Velox", "Maximus.Reporting", path),
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Velox", "Maximus.Reporting", "Assets", Path.GetFileName(path))
                };

                foreach (var c in candidates)
                {
                    if (!string.IsNullOrWhiteSpace(c) && File.Exists(c))
                    {
                        resolved = c;
                        break;
                    }
                }
            }

            if (resolved == null || !File.Exists(resolved)) return null;

            return new XRPictureBox
            {
                ImageUrl = resolved,
                LocationF = new PointF(x, y),
                SizeF = new SizeF(w, h),
                Sizing = DevExpress.XtraPrinting.ImageSizeMode.ZoomImage
            };
        }
    }
}
