using System.Data;



using System.Data.SqlClient;



using System.Diagnostics;



using System.Globalization;



using System.Threading.Tasks;



using DevExpress.Utils;



using System;

using System.Collections.Generic;

using System.Drawing;

using System.IO;

using System.Linq;

using System.Windows.Forms;

using DevExpress.XtraEditors;

using DevExpress.XtraEditors.Controls;

using DevExpress.XtraTab;



namespace Maximus.Reporting.BlenderWinCC

{

    /// <summary>

    /// Interactive configuration manager form for Maximus.Reporting.BlenderWinCC.ini.

    /// Provides friendly UI tabs for all system configuration options plus a raw INI editor.

    /// </summary>

    public sealed class IniConfigEditorForm : XtraForm

    {

        private readonly XtraTabControl _tabControl = new XtraTabControl();

        private readonly SimpleButton _btnSaveAndApply = new SimpleButton();

        private readonly SimpleButton _btnSaveStay = new SimpleButton();

        private readonly SimpleButton _btnReload = new SimpleButton();

        private readonly LabelControl _lblPath = new LabelControl();

        private readonly LabelControl _lblStatus = new LabelControl();



        // ── Tab 1: Database Connections ──────────────────────────────────────

        private TextEdit _txtCcsConn = null!;

        private SpinEdit _spinCcsTimeout = null!;

        private SpinEdit _spinCcsAlarmOffset = null!;

        private SpinEdit _spinCcsTrendOffset = null!;

        private SpinEdit _spinCcsMaxParamId = null!;

        private SpinEdit _spinCcsMaxTrendRows = null!;

        private SpinEdit _spinCcsMaxTrendSeries = null!;

        private TextEdit _txtCcsProvider = null!;

        private TextEdit _txtCcsMachine = null!;



        private CheckEdit _chkAuditEnabled = null!;

        private TextEdit _txtAuditConn = null!;

        private SpinEdit _spinAuditOffset = null!;

        private TextEdit _txtAuditProvider = null!;



        private CheckEdit _chkAlarmEnabled = null!;

        private TextEdit _txtAlarmConn = null!;

        private TextEdit _txtAlarmPattern = null!;

        private SpinEdit _spinAlarmOffset = null!;

        private TextEdit _txtAlarmProvider = null!;

        private TextEdit _txtAlarmTable = null!;



        // ── Tab 2: Machine Details ───────────────────────────────────────────

        private TextEdit _txtMachine = null!;

        private TextEdit _txtSiteName = null!;

        private TextEdit _txtSerialNumber = null!;

        private TextEdit _txtEquipmentId = null!;

        private TextEdit _txtModelCaption = null!;

        private TextEdit _txtCompanyName = null!;

        private TextEdit _txtSystemName = null!;

        private TextEdit _txtEquipmentName = null!;

        private TextEdit _txtFooterText = null!;

        private ComboBoxEdit _comboBlenderReportFormat = null!;

        private TextEdit _txtReportTitle = null!;

        private TextEdit _txtProductCode = null!;

        private TextEdit _txtPrintIntervalMin = null!;

        private TextEdit _txtLogoPath = null!;

        private TextEdit _txtCustomerLogoPath = null!;

        private TextEdit _txtLeftLogoPath = null!;

        private TextEdit _txtRightLogoPath = null!;



        // ── Tab 3: Report Layout & Sections ──────────────────────────────────

        private CheckEdit _chkPrintCoverPage = null!;

        private CheckEdit _chkShowEmptySections = null!;

        private CheckEdit _chkEnableDynamicReporting = null!;

        private TextEdit _txtNoDataText = null!;

        private CheckEdit _chkShowTrendCharts = null!;

        private SpinEdit _spinTrendChartHeight = null!;

        private CheckEdit _chkPageBreakAlarms = null!;

        private CheckEdit _chkPageBreakAudit = null!;

        private CheckEdit _chkPageBreakSetpoints = null!;

        private CheckEdit _chkPageBreakDataLog = null!;

        private CheckEdit _chkPageBreakReason = null!;

        private SpinEdit _spinSetpointColsPerRow = null!;

        private TextEdit _txtSecBatchSummaryTitle = null!;

        private TextEdit _txtSecRecipeParamsTitle = null!;

        private TextEdit _txtSecDataLogTitle = null!;

        private TextEdit _txtSecAlarmsTitle = null!;

        private TextEdit _txtSecReasonTitle = null!;

        private TextEdit _txtSecAuditTitle = null!;

        private TextEdit _txtSignOffCheckedLabel = null!;

        private TextEdit _txtSignOffApprovedLabel = null!;

        private ComboBoxEdit _comboUiDefaultTab = null!;

        private CheckEdit _chkUiShowAlarmTab = null!;

        private SpinEdit _spinFilterDaysBack = null!;

        private SpinEdit _spinFilterMaxBatchRows = null!;

        private CheckEdit _chkShowLogoInHeader = null!;

        private CheckEdit _chkShowBatchSize = null!;

        private CheckEdit _chkShowLotNo = null!;

        private SpinEdit _spinLogoHeaderHeight = null!;

        private SpinEdit _spinLogoHeaderWidth = null!;

        private SpinEdit _spinLogoCoverHeight = null!;

        private SpinEdit _spinLogoCoverWidth = null!;

        private readonly Dictionary<string, CheckEdit> _headerFieldCheckboxes = new(StringComparer.OrdinalIgnoreCase);

        private static readonly (string Key, string Label)[] ReportHeaderFieldDefinitions =
        {
            ("ShowEquipmentName", "Equipment Name"),
            ("ShowEquipmentId",   "Equipment ID"),
            ("ShowMachineModel",  "Machine Model"),
            ("ShowSerialNumber",  "Serial Number"),
            ("ShowSystemName",    "System Name"),
            ("ShowRecipeName",    "Recipe Name"),
            ("ShowProductName",   "Product Name"),
            ("ShowProductCode",   "Product Code"),
            ("ShowBatchNumber",   "Batch No / Number"),
            ("ShowStartTime",     "Start Date && Time"),
            ("ShowEndTime",       "End Date && Time"),
            ("ShowStartUser",     "Start User"),
            ("ShowEndUser",       "End User"),
            ("ShowDuration",      "Duration"),
            ("ShowPrintInterval", "Print Interval (Min)"),
            ("ShowNoOfStages",    "No. Of Stages"),
            ("ShowBatchSize",     "Batch Size"),
            ("ShowLotNo",         "Lot No"),
            ("ShowPrintedBy",     "Printed By"),
        };



        // ── Tab 4: Compliance, Security & Formats ────────────────────────────

        private TextEdit _txtDesignerPassword = null!;

        private CheckEdit _chkAllowDesign = null!;

        private CheckEdit _chkRequireSignOff = null!;

        private CheckEdit _chkDraftWatermark = null!;

        private TextEdit _txtWatermarkText = null!;



        private ComboBoxEdit _comboSkin = null!;

        private ComboBoxEdit _comboPageSize = null!;

        private TextEdit _txtTemplateDir = null!;

        private TextEdit _txtExportDir = null!;

        private TextEdit _txtDataSetDir = null!;

        private CheckEdit _chkExportDataSetXml = null!;



        private TextEdit _txtDateFormat = null!;

        private TextEdit _txtTimeFormat = null!;

        private TextEdit _txtDateTimeFormat = null!;

        private TextEdit _txtNumberFormat = null!;



        private TextEdit _txtSpeedUnits = null!;

        private TextEdit _txtCurrentUnits = null!;

        private TextEdit _txtForceUnits = null!;

        private TextEdit _txtGapUnits = null!;

        private TextEdit _txtDurationUnits = null!;

        private TextEdit _txtTempUnits = null!;

        private TextEdit _txtPressureUnits = null!;

        private TextEdit _txtFlowUnits = null!;



        // ── Tab 5: Batch Dialog Defaults ─────────────────────────────────────

        private CheckEdit _chkAskPreview = null!;

        private CheckEdit _chkAskPrint = null!;

        private CheckEdit _chkAskExport = null!;

        private CheckEdit _chkDefCover = null!;

        private CheckEdit _chkDefSummary = null!;

        private CheckEdit _chkDefParams = null!;

        private CheckEdit _chkDefDataLog = null!;

        private CheckEdit _chkDefAlarms = null!;

        private CheckEdit _chkDefReason = null!;

        private CheckEdit _chkDefAudit = null!;

        private CheckEdit _chkDefTrends = null!;

        private CheckEdit _chkDefSignatures = null!;



        // ── Tab 6: Themes & Appearance ───────────────────────────────────────

        private ColorPickEdit _colorPickerPrimary = null!;

        private ColorPickEdit _colorPickerAccent = null!;

        private ColorPickEdit _colorPickerHeaderFill = null!;

        private ColorPickEdit _colorPickerZebra = null!;

        private ColorPickEdit _colorPickerLine = null!;

        private ColorPickEdit _colorPickerAlarm = null!;

        private ComboBoxEdit _comboFont = null!;

        private SpinEdit _spinTitleFontSize = null!;

        private SpinEdit _spinHeadingFontSize = null!;

        private SpinEdit _spinBodyFontSize = null!;

        private SpinEdit _spinColHeaderFontSize = null!;

        private SpinEdit _spinMarginLeft = null!;

        private SpinEdit _spinMarginRight = null!;

        private SpinEdit _spinMarginTop = null!;

        private SpinEdit _spinMarginBottom = null!;



        // ── Tab 7: Export & File Naming ───────────────────────────────────────

        private TextEdit _txtFileNamePattern = null!;

        private TextEdit _txtAutoExportDir = null!;

        private CheckEdit _chkOpenFolderExport = null!;



        // ── Tab 8: Recipe Trends & Grids ─────────────────────────────────────

        private TextEdit _txtTrendTagOrder = null!;

        private MemoEdit _memoTagDescriptions = null!;

        private CheckEdit _chkAuditColDate = null!;

        private CheckEdit _chkAuditColTime = null!;

        private CheckEdit _chkAuditColEvent = null!;

        private CheckEdit _chkAuditColOldVal = null!;

        private CheckEdit _chkAuditColNewVal = null!;

        private CheckEdit _chkAuditColComment = null!;

        private CheckEdit _chkAuditColTags = null!;

        private CheckEdit _chkAuditColUser = null!;

        private CheckedListBoxControl _chkListExtendedAuditCols = null!;

        private static readonly string[] ExtendedAuditColumnKeys =
        {
            "ID", "ProjectID", "ProjectName", "DateTime", "TimeZoneOffset",
            "WindowsUser", "ApplicationUser", "ComputerName", "CategoryID", "SubCategoryID",
            "TargetID", "TargetName", "SpecificChangeID", "ModificationID", "OperatorMsgID",
            "Reason", "AuditType", "Legacy_ProjectGUID", "Legacy_DatabaseName", "Legacy_ApplicationName",
            "Legacy_TableName", "Legacy_FieldName", "Legacy_EventType", "Legacy_EventItem",
            "LocalIPAddress", "RemoteIPAddress", "ProductName", "ApplicationName",
            "TrackingCheckSum", "TrailID", "Misc"
        };



        // DataLog toggles

        private CheckEdit _chkDlDate = null!;

        private CheckEdit _chkDlTime = null!;

        private CheckEdit _chkDlHFSAmp = null!;

        private CheckEdit _chkDlHFSRpm = null!;

        private CheckEdit _chkDlVFSAmp = null!;

        private CheckEdit _chkDlVFSRpm = null!;

        private CheckEdit _chkDlIFSAmp = null!;

        private CheckEdit _chkDlIFSRpm = null!;

        private CheckEdit _chkDlSBAmp = null!;

        private CheckEdit _chkDlSBRpm = null!;

        private CheckEdit _chkDlRollsAmp = null!;

        private CheckEdit _chkDlRollsRpm = null!;

        private CheckEdit _chkDlMillAmp = null!;

        private CheckEdit _chkDlMillRpm = null!;

        private CheckEdit _chkDlRollForce = null!;

        private CheckEdit _chkDlRollGap = null!;

        private CheckEdit _chkDlWaterInlet = null!;

        private CheckEdit _chkDlWaterOutlet = null!;

        private CheckEdit _chkDlVacuumDeaeration = null!;

        private CheckEdit _chkDlShowCustomColumns = null!;

        private TextEdit _txtDlCustomColumns = null!;

        private TextEdit _txtDlWaterInletCaption = null!;

        private TextEdit _txtDlWaterOutletCaption = null!;

        private TextEdit _txtDlVacuumCaption = null!;

        private TextEdit _txtDlAmpFormat = null!;

        private TextEdit _txtDlRpmFormat = null!;

        private TextEdit _txtDlRollForceFormat = null!;

        private TextEdit _txtDlRollGapFormat = null!;

        private TextEdit _txtDlWaterInletFormat = null!;

        private TextEdit _txtDlWaterOutletFormat = null!;

        private TextEdit _txtDlVacuumFormat = null!;

        private TextEdit _txtProfileDrives = null!;

        private CheckEdit _chkProfileRollForce = null!;

        private CheckEdit _chkProfileRollGap = null!;

        private CheckEdit _chkProfileRollGapControl = null!;

        private CheckEdit _chkProfileLoadTrend = null!;

        private CheckEdit _chkProfileSpeedTrend = null!;

        private CheckEdit _chkArShowSr = null!;

        private CheckEdit _chkArShowDate = null!;

        private CheckEdit _chkArShowTime = null!;

        private CheckEdit _chkArShowType = null!;

        private CheckEdit _chkArShowStatus = null!;

        private CheckEdit _chkArShowMessage = null!;

        private CheckEdit _chkArShowSource = null!;

        private CheckEdit _chkArShowDuration = null!;

        private CheckEdit _chkArShowPriority = null!;

        private CheckEdit _chkArShowUser = null!;

        private DataGridView _gridBatchCols = null!;

        private DataGridView _gridAlarmCols = null!;

        private CheckedListBoxControl _chkListCustomColumns = null!;

        private SimpleButton _btnCustomColsShowAll = null!;

        private SimpleButton _btnCustomColsHideAll = null!;

        private bool _isUpdatingCustomColsUi = false;



        private sealed class CustomColumnItem

        {

            public string Name { get; set; } = "";

            public string Caption { get; set; } = "";

            public string Format { get; set; } = "0.0";

            public string Width { get; set; } = "1.10";

            public bool Visible { get; set; } = true;



            public override string ToString() =>

                string.IsNullOrWhiteSpace(Caption) || Caption.Equals(Name, StringComparison.OrdinalIgnoreCase)

                    ? $"{Name}  [{Format}, width {Width}]"

                    : $"{Name}  —  \"{Caption}\"  [{Format}, width {Width}]";

        }



        // -- Dynamic Multi-Trend Charts & Multi-Page Layout

        private readonly List<Data.TrendChartDefinition> _dynamicTrendCharts = new List<Data.TrendChartDefinition>();

        private ComboBoxEdit _comboTrendDataSource = null!;

        private ListBoxControl _lstTrendCharts = null!;

        private TextEdit _txtChartTitle = null!;

        private ComboBoxEdit _comboChartSource = null!;

        private TextEdit _txtChartTags = null!;

        private TextEdit _txtChartYAxis = null!;

        private SpinEdit _spinChartHeight = null!;

        private CheckEdit _chkChartPageBreak = null!;

        private SimpleButton _btnAddChart = null!;

        private SimpleButton _btnRemoveChart = null!;

        private SimpleButton _btnBrowseChartTags = null!;

        private SimpleButton _btnInsertDataLogColumns = null!;

        private SimpleButton _btnSampleCharts = null!;

        private SimpleButton _btnSampleDataLogCharts = null!;

        private int _currentChartIndex = -1;

        private bool _isUpdatingChartUi = false;



        // -- Tab 8: WinCC Historical Process Archive ([WinCcArchive] & [WinCcArchiveRecipeTags])

        private ComboBoxEdit _comboTrendSourceMode = null!;

        private TextEdit _txtWinCcArchiveConn = null!;

        private TextEdit _txtWinCcLinkedServer = null!;

        private SpinEdit _spinWinCcInterval = null!;

        private SpinEdit _spinWinCcAggMode = null!;

        private TextEdit _txtWinCcTimestep = null!;

        private TextEdit _txtWinCcTagIds = null!;

        private SimpleButton _btnBrowseWinCcTags = null!;

        private DateEdit _dtWinCcTestFrom = null!;

        private DateEdit _dtWinCcTestTo = null!;

        private SimpleButton _btnTestWinCcFetch = null!;

        private LabelControl _lblTestWinCcStatus = null!;

        private readonly Dictionary<int, string> _discoveredWinCcTags = new Dictionary<int, string>();



        // ── Tab 9: SQL Query Overrides ───────────────────────────────────────

        private MemoEdit _memoQueryBatchList = null!;

        private MemoEdit _memoQueryBatchHeader = null!;

        private MemoEdit _memoQueryDataLog = null!;

        private MemoEdit _memoQueryRecipeParams = null!;

        private MemoEdit _memoQueryBlenderStages = null!;

        private MemoEdit _memoQueryCcsAlarms = null!;

        private MemoEdit _memoQueryTrends = null!;

        private MemoEdit _memoQueryAudit = null!;

        private MemoEdit _memoQueryWinCcAlarms = null!;

        private MemoEdit _memoQueryReason = null!;



        // ── Tab 10: Raw INI ──────────────────────────────────────────────────

        private MemoEdit _memoRawIni = null!;

        private bool _rawTabActive;

        private bool _isDirty;



        public string CurrentIniPath { get; private set; }



        public IniConfigEditorForm(string iniPath)

        {

            CurrentIniPath = string.IsNullOrWhiteSpace(iniPath)

                ? Configuration.IniFile.ResolveDefaultPath()

                : iniPath;



            Text = "CCS System Configuration Manager";

            var workArea = Screen.PrimaryScreen?.WorkingArea ?? SystemInformation.WorkingArea;

            int targetW = Math.Min(1060, Math.Max(720, (int)(workArea.Width * 0.94)));

            int targetH = Math.Min(760, Math.Max(500, (int)(workArea.Height * 0.92)));

            Size = new Size(targetW, targetH);

            MinimumSize = new Size(Math.Min(750, workArea.Width), Math.Min(480, workArea.Height));

            StartPosition = FormStartPosition.CenterScreen;

            AutoScaleMode = AutoScaleMode.Dpi;





            ShowIcon = false;

            ShowInTaskbar = false;

            MaximizeBox = true;

            MinimizeBox = false;



            var topPanel = new PanelControl { Dock = DockStyle.Top, Height = 64 };

            var title = new LabelControl

            {

                Text = "CCS System Configuration Manager",

                Font = new Font("Segoe UI", 12F, FontStyle.Bold),

                Location = new Point(14, 10)

            };

            var subtitle = new LabelControl

            {

                Text = "Configure Fitzpatrick CCS roller-compactor database connections, report templates, visual styles and query parameters without recompiling",

                Font = new Font("Segoe UI", 8.5F, FontStyle.Regular),

                Location = new Point(14, 34),

                Appearance = { ForeColor = ColorTranslator.FromHtml("#64748b") }

            };



            _lblPath.Location = new Point(540, 14);

            _lblPath.Size = new Size(300, 16);

            _lblPath.Text = Path.GetFileName(CurrentIniPath);

            _lblPath.Appearance.ForeColor = ColorTranslator.FromHtml("#475569");

            _lblPath.Appearance.Font = new Font("Segoe UI", 8.5F, FontStyle.Italic);



            var pnlTopActions = new PanelControl

            {

                Dock = DockStyle.Right,

                Width = 320,

                BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder

            };



            _btnSaveAndApply.Text = "Save && Apply";

            _btnSaveAndApply.Font = new Font("Segoe UI", 9F, FontStyle.Bold);

            _btnSaveAndApply.Size = new Size(115, 32);

            _btnSaveAndApply.Location = new Point(10, 16);

            _btnSaveAndApply.Click += (_, _) =>

            {

                if (SaveToDisk())

                {

                    DialogResult = DialogResult.OK;

                    Close();

                }

            };



            _btnSaveStay.Text = "Save";

            _btnSaveStay.Font = new Font("Segoe UI", 9F, FontStyle.Regular);

            _btnSaveStay.Size = new Size(80, 32);

            _btnSaveStay.Location = new Point(135, 16);

            _btnSaveStay.Click += (_, _) => SaveToDisk();



            _btnReload.Text = "Reload";

            _btnReload.Size = new Size(80, 32);

            _btnReload.Location = new Point(225, 16);

            _btnReload.Click += (_, _) => LoadFromIni();



            pnlTopActions.Controls.AddRange(new Control[] { _btnSaveAndApply, _btnSaveStay, _btnReload });

            topPanel.Controls.AddRange(new Control[] { title, subtitle, _lblPath, pnlTopActions });



            var bottomPanel = new PanelControl { Dock = DockStyle.Bottom, Height = 38 };

            var pnlBottomActions = new PanelControl

            {

                Dock = DockStyle.Right,

                Width = 320,

                BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder

            };



            var btnBtmSaveAndApply = new SimpleButton

            {

                Text = "Save && Apply",

                Font = new Font("Segoe UI", 9F, FontStyle.Bold),

                Size = new Size(115, 28),

                Location = new Point(10, 5)

            };

            btnBtmSaveAndApply.Click += (_, _) =>

            {

                if (SaveToDisk())

                {

                    DialogResult = DialogResult.OK;

                    Close();

                }

            };



            var btnBtmSave = new SimpleButton

            {

                Text = "Save",

                Font = new Font("Segoe UI", 9F, FontStyle.Regular),

                Size = new Size(80, 28),

                Location = new Point(135, 5)

            };

            btnBtmSave.Click += (_, _) => SaveToDisk();



            var btnBtmClose = new SimpleButton

            {

                Text = "Close",

                Font = new Font("Segoe UI", 9F, FontStyle.Regular),

                Size = new Size(80, 28),

                Location = new Point(225, 5)

            };

            btnBtmClose.Click += (_, _) => Close();



            pnlBottomActions.Controls.AddRange(new Control[] { btnBtmSaveAndApply, btnBtmSave, btnBtmClose });



            _lblStatus.Dock = DockStyle.Fill;

            _lblStatus.Padding = new Padding(10, 8, 0, 0);

            _lblStatus.Text = "Ready";



            bottomPanel.Controls.AddRange(new Control[] { _lblStatus, pnlBottomActions });



            _tabControl.Dock = DockStyle.Fill;

            _tabControl.MultiLine = DevExpress.Utils.DefaultBoolean.True;

            _tabControl.SelectedPageChanging += TabControl_SelectedPageChanging;



            BuildTabs();



            Controls.Add(_tabControl);

            Controls.Add(topPanel);

            Controls.Add(bottomPanel);



            LoadFromIni();

        }



        private void BuildTabs()

        {

            var tab1 = new XtraTabPage { Text = "Database Connections" };

            BuildDatabaseTab(tab1);



            var tab2 = new XtraTabPage { Text = "Machine Details" };

            BuildMachineTab(tab2);



            var tab3 = new XtraTabPage { Text = "Report Layout && Sections" };

            BuildLayoutTab(tab3);



            var tab4 = new XtraTabPage { Text = "Compliance, Security && Formats" };

            BuildComplianceTab(tab4);



            var tab5 = new XtraTabPage { Text = "Batch Dialog Defaults" };

            BuildBatchDialogTab(tab5);



            var tab6 = new XtraTabPage { Text = "Theme && Appearance" };

            BuildThemeTab(tab6);



            var tab7 = new XtraTabPage { Text = "Export && File Naming" };

            BuildExportTab(tab7);



            var tab8 = new XtraTabPage { Text = "Dynamic Trends && Grids" };

            BuildTrendsAndGridsTab(tab8);

            var tabGrids = new XtraTabPage { Text = "Batch && Alarm Grids" };

            BuildGridsTab(tabGrids);



            var tabWinCc = new XtraTabPage { Text = "WinCC Process Archive" };

            BuildWinCcArchiveTab(tabWinCc);



            var tab9 = new XtraTabPage { Text = "SQL Query Overrides" };

            BuildQueriesTab(tab9);



            var tab10 = new XtraTabPage { Text = "Raw INI" };

            BuildRawIniTab(tab10);



            _tabControl.TabPages.AddRange(new[] { tab1, tab2, tab3, tab4, tab5, tab6, tab7, tab8, tabGrids, tabWinCc, tab9, tab10 });

        }



        private void BuildDatabaseTab(XtraTabPage page)

        {

            var scroll = new XtraScrollableControl { Dock = DockStyle.Fill };



            // [CCS] Group

            var grpCcs = new GroupControl

            {

                Text = "Primary CCS Database Connection ([CCS]) — Batch_Summary, TagHistory, AlarmHistory",

                Location = new Point(14, 12),

                Size = new Size(990, 235),

                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right

            };

            grpCcs.Controls.Add(new LabelControl { Text = "SQL Server Connection String:", Location = new Point(15, 32) });

            _txtCcsConn = new TextEdit { Location = new Point(15, 52), Size = new Size(950, 24), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };

            _txtCcsConn.EditValueChanged += (_, _) => _isDirty = true;

            grpCcs.Controls.Add(_txtCcsConn);



            grpCcs.Controls.Add(new LabelControl { Text = "Command Timeout (sec):", Location = new Point(15, 90) });

            _spinCcsTimeout = new SpinEdit { Location = new Point(15, 110), Size = new Size(120, 24) };

            _spinCcsTimeout.Properties.MinValue = 5; _spinCcsTimeout.Properties.MaxValue = 3600;

            _spinCcsTimeout.EditValueChanged += (_, _) => _isDirty = true;

            grpCcs.Controls.Add(_spinCcsTimeout);



            grpCcs.Controls.Add(new LabelControl { Text = "Alarm Offset (min):", Location = new Point(160, 90) });

            _spinCcsAlarmOffset = new SpinEdit { Location = new Point(160, 110), Size = new Size(120, 24) };

            _spinCcsAlarmOffset.Properties.MinValue = -1440; _spinCcsAlarmOffset.Properties.MaxValue = 1440;

            _spinCcsAlarmOffset.EditValueChanged += (_, _) => _isDirty = true;

            grpCcs.Controls.Add(_spinCcsAlarmOffset);



            grpCcs.Controls.Add(new LabelControl { Text = "Trend Offset (min):", Location = new Point(305, 90) });

            _spinCcsTrendOffset = new SpinEdit { Location = new Point(305, 110), Size = new Size(120, 24) };

            _spinCcsTrendOffset.Properties.MinValue = -1440; _spinCcsTrendOffset.Properties.MaxValue = 1440;

            _spinCcsTrendOffset.EditValueChanged += (_, _) => _isDirty = true;

            grpCcs.Controls.Add(_spinCcsTrendOffset);



            grpCcs.Controls.Add(new LabelControl { Text = "Max Recipe Param ID:", Location = new Point(450, 90) });

            _spinCcsMaxParamId = new SpinEdit { Location = new Point(450, 110), Size = new Size(120, 24) };

            _spinCcsMaxParamId.Properties.MinValue = 1; _spinCcsMaxParamId.Properties.MaxValue = 10000;

            _spinCcsMaxParamId.EditValueChanged += (_, _) => _isDirty = true;

            grpCcs.Controls.Add(_spinCcsMaxParamId);



            grpCcs.Controls.Add(new LabelControl { Text = "Max Trend Rows / Tag:", Location = new Point(595, 90) });

            _spinCcsMaxTrendRows = new SpinEdit { Location = new Point(595, 110), Size = new Size(120, 24) };

            _spinCcsMaxTrendRows.Properties.MinValue = 100; _spinCcsMaxTrendRows.Properties.MaxValue = 100000;

            _spinCcsMaxTrendRows.EditValueChanged += (_, _) => _isDirty = true;

            grpCcs.Controls.Add(_spinCcsMaxTrendRows);



            grpCcs.Controls.Add(new LabelControl { Text = "Max Trend Series:", Location = new Point(740, 90) });

            _spinCcsMaxTrendSeries = new SpinEdit { Location = new Point(740, 110), Size = new Size(120, 24) };

            _spinCcsMaxTrendSeries.Properties.MinValue = 1; _spinCcsMaxTrendSeries.Properties.MaxValue = 32;

            _spinCcsMaxTrendSeries.EditValueChanged += (_, _) => _isDirty = true;

            grpCcs.Controls.Add(_spinCcsMaxTrendSeries);

            grpCcs.Controls.Add(new LabelControl { Text = "Provider:", Location = new Point(15, 148) });

            _txtCcsProvider = new TextEdit { Location = new Point(15, 168), Size = new Size(180, 24) };

            _txtCcsProvider.EditValueChanged += (_, _) => _isDirty = true;

            grpCcs.Controls.Add(_txtCcsProvider);

            grpCcs.Controls.Add(new LabelControl { Text = "CCS Machine Filter:", Location = new Point(220, 148) });

            _txtCcsMachine = new TextEdit { Location = new Point(220, 168), Size = new Size(200, 24) };

            _txtCcsMachine.EditValueChanged += (_, _) => _isDirty = true;

            grpCcs.Controls.Add(_txtCcsMachine);



            scroll.Controls.Add(grpCcs);



            // [Audit] Group

            var grpAudit = new GroupControl

            {

                Text = "WinCC Audit Trail Database Connection ([Audit]) — cl_traildata",

                Location = new Point(14, 258),

                Size = new Size(990, 160),

                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right

            };

            _chkAuditEnabled = new CheckEdit { Text = "Enable Audit Trail Database Logging", Location = new Point(15, 30), Size = new Size(300, 22) };

            _chkAuditEnabled.EditValueChanged += (_, _) => _isDirty = true;

            grpAudit.Controls.Add(_chkAuditEnabled);



            grpAudit.Controls.Add(new LabelControl { Text = "Audit Connection String:", Location = new Point(15, 60) });

            _txtAuditConn = new TextEdit { Location = new Point(15, 80), Size = new Size(950, 24), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };

            _txtAuditConn.EditValueChanged += (_, _) => _isDirty = true;

            grpAudit.Controls.Add(_txtAuditConn);



            grpAudit.Controls.Add(new LabelControl { Text = "Audit UTC Offset (min):", Location = new Point(15, 114) });

            _spinAuditOffset = new SpinEdit { Location = new Point(160, 112), Size = new Size(120, 24) };

            _spinAuditOffset.Properties.MinValue = -1440; _spinAuditOffset.Properties.MaxValue = 1440;

            _spinAuditOffset.EditValueChanged += (_, _) => _isDirty = true;

            grpAudit.Controls.Add(_spinAuditOffset);

            grpAudit.Controls.Add(new LabelControl { Text = "Provider:", Location = new Point(320, 114) });

            _txtAuditProvider = new TextEdit { Location = new Point(390, 112), Size = new Size(160, 24) };

            _txtAuditProvider.EditValueChanged += (_, _) => _isDirty = true;

            grpAudit.Controls.Add(_txtAuditProvider);



            scroll.Controls.Add(grpAudit);



            // [Alarm] Group

            var grpAlarm = new GroupControl

            {

                Text = "Rotating WinCC Alarm Archive Database ([Alarm]) — MsArcLong",

                Location = new Point(14, 430),

                Size = new Size(990, 210),

                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right

            };

            _chkAlarmEnabled = new CheckEdit { Text = "Enable WinCC Alarm Archive Database", Location = new Point(15, 30), Size = new Size(300, 22) };

            _chkAlarmEnabled.EditValueChanged += (_, _) => _isDirty = true;

            grpAlarm.Controls.Add(_chkAlarmEnabled);



            grpAlarm.Controls.Add(new LabelControl { Text = "Master / Instance Connection String:", Location = new Point(15, 60) });

            _txtAlarmConn = new TextEdit { Location = new Point(15, 80), Size = new Size(950, 24), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };

            _txtAlarmConn.EditValueChanged += (_, _) => _isDirty = true;

            grpAlarm.Controls.Add(_txtAlarmConn);



            grpAlarm.Controls.Add(new LabelControl { Text = "Database Pattern:", Location = new Point(15, 120) });

            _txtAlarmPattern = new TextEdit { Location = new Point(130, 118), Size = new Size(240, 24) };

            _txtAlarmPattern.EditValueChanged += (_, _) => _isDirty = true;

            grpAlarm.Controls.Add(_txtAlarmPattern);



            grpAlarm.Controls.Add(new LabelControl { Text = "Alarm UTC Offset (min):", Location = new Point(410, 120) });

            _spinAlarmOffset = new SpinEdit { Location = new Point(560, 118), Size = new Size(120, 24) };

            _spinAlarmOffset.Properties.MinValue = -1440; _spinAlarmOffset.Properties.MaxValue = 1440;

            _spinAlarmOffset.EditValueChanged += (_, _) => _isDirty = true;

            grpAlarm.Controls.Add(_spinAlarmOffset);

            grpAlarm.Controls.Add(new LabelControl { Text = "Provider:", Location = new Point(15, 160) });

            _txtAlarmProvider = new TextEdit { Location = new Point(130, 158), Size = new Size(160, 24) };

            _txtAlarmProvider.EditValueChanged += (_, _) => _isDirty = true;

            grpAlarm.Controls.Add(_txtAlarmProvider);

            grpAlarm.Controls.Add(new LabelControl { Text = "Alarm Table:", Location = new Point(320, 160) });

            _txtAlarmTable = new TextEdit { Location = new Point(410, 158), Size = new Size(200, 24) };

            _txtAlarmTable.EditValueChanged += (_, _) => _isDirty = true;

            grpAlarm.Controls.Add(_txtAlarmTable);



            scroll.Controls.Add(grpAlarm);

            page.Controls.Add(scroll);

        }



        private void BuildMachineTab(XtraTabPage page)

        {

            var scroll = new XtraScrollableControl { Dock = DockStyle.Fill };

            var grp = new GroupControl

            {

                Text = "Plant & Machine Identification ([Report])",

                Location = new Point(14, 12),

                Size = new Size(990, 640),

                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right

            };



            int y = 35;

            void AddRow(string label, ref TextEdit edit, string tip = "")

            {

                grp.Controls.Add(new LabelControl { Text = label, Location = new Point(20, y + 4), Size = new Size(160, 20) });

                edit = new TextEdit { Location = new Point(190, y), Size = new Size(500, 24) };

                edit.EditValueChanged += (_, _) => _isDirty = true;

                grp.Controls.Add(edit);

                if (!string.IsNullOrEmpty(tip))

                {

                    grp.Controls.Add(new LabelControl { Text = tip, Location = new Point(700, y + 4), Appearance = { ForeColor = Color.Gray, Font = new Font("Segoe UI", 8F, FontStyle.Italic) } });

                }

                y += 36;

            }



            AddRow("Machine Model:", ref _txtMachine, "e.g. CCS720, CCS1025, CCS320");

            AddRow("Site / Facility:", ref _txtSiteName, "Plant or customer site name");

            AddRow("Serial Number:", ref _txtSerialNumber, "Equipment serial number");

            AddRow("Equipment ID:", ref _txtEquipmentId, "Plant tag, e.g. GMB/MF/320");

            AddRow("Model Caption:", ref _txtModelCaption, "Default: Machine Model");

            AddRow("Company Name:", ref _txtCompanyName, "Printed on cover and page headers");

            AddRow("System Name:", ref _txtSystemName, "e.g. Maximus Data Service");

            AddRow("Equipment Name:", ref _txtEquipmentName, "e.g. Roller Compactor");

            AddRow("Footer Text:", ref _txtFooterText, "e.g. A Unit of IDEX Corporation");

            grp.Controls.Add(new LabelControl { Text = "Blender Report Format:", Location = new Point(20, y + 4), Size = new Size(160, 20) });

            _comboBlenderReportFormat = new ComboBoxEdit { Location = new Point(190, y), Size = new Size(500, 24) };

            _comboBlenderReportFormat.Properties.Items.AddRange(new[] { "Aurobindo", "ProductionReport", "IbcBlender", "CcsStandard" });

            _comboBlenderReportFormat.EditValueChanged += (_, _) =>
            {
                _isDirty = true;
                if (_comboBlenderReportFormat.ContainsFocus && _txtReportTitle != null)
                {
                    var curTitle = _txtReportTitle.Text.Trim();
                    if (string.Equals(curTitle, "PRODUCTION REPORT", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(curTitle, "IBC BLENDER BATCH REPORT", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(curTitle, "BATCH REPORT", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(curTitle, "CCS BATCH REPORT", StringComparison.OrdinalIgnoreCase))
                    {
                        _txtReportTitle.Text = string.Empty;
                    }
                }
            };

            grp.Controls.Add(_comboBlenderReportFormat);

            grp.Controls.Add(new LabelControl { Text = "Aurobindo, ProductionReport, IbcBlender, or CcsStandard", Location = new Point(700, y + 4), Appearance = { ForeColor = Color.Gray, Font = new Font("Segoe UI", 8F, FontStyle.Italic) } });

            y += 36;

            AddRow("Report Title Override:", ref _txtReportTitle, "e.g. PRODUCTION REPORT or IBC BLENDER BATCH REPORT");

            AddRow("Product Code:", ref _txtProductCode, "Printed in IBC Blender Recipe Details (e.g. 31000082)");

            AddRow("Print Interval (Min):", ref _txtPrintIntervalMin, "Printed in Production Report Batch Details (e.g. 1)");

            AddRow("Primary Logo Path:", ref _txtLogoPath, "Top brand logo on cover (e.g. Fitzpatrick)");

            AddRow("Customer Logo Path:", ref _txtCustomerLogoPath, "Secondary customer logo below BATCH REPORT on cover");

            AddRow("Left Logo Path:", ref _txtLeftLogoPath, "Optional secondary left logo");

            AddRow("Right Logo Path:", ref _txtRightLogoPath, "Optional secondary right logo");



            scroll.Controls.Add(grp);

            page.Controls.Add(scroll);

        }



        private void BuildLayoutTab(XtraTabPage page)

        {

            var scroll = new XtraScrollableControl { Dock = DockStyle.Fill };

            var grp = new GroupControl

            {

                Text = "Report Layout & Section Visibility ([Report])",

                Location = new Point(14, 12),

                Size = new Size(990, 405),

                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right

            };



            int y = 35;

            _chkPrintCoverPage = new CheckEdit { Text = "Print Standalone Cover Page", Location = new Point(20, y), Size = new Size(300, 22) };

            _chkPrintCoverPage.EditValueChanged += (_, _) => _isDirty = true;

            grp.Controls.Add(_chkPrintCoverPage);



            _chkShowEmptySections = new CheckEdit { Text = "Show Empty Sections (with 'No Data' notice)", Location = new Point(350, y), Size = new Size(330, 22) };

            _chkShowEmptySections.EditValueChanged += (_, _) => _isDirty = true;

            grp.Controls.Add(_chkShowEmptySections);



            _chkEnableDynamicReporting = new CheckEdit { Text = "Enable Dynamic DB Templates (08/09 Schema)", Location = new Point(690, y), Size = new Size(290, 22) };

            _chkEnableDynamicReporting.EditValueChanged += (_, _) => _isDirty = true;

            grp.Controls.Add(_chkEnableDynamicReporting);

            y += 36;



            grp.Controls.Add(new LabelControl { Text = "No Data Placeholder Text:", Location = new Point(20, y + 4) });

            _txtNoDataText = new TextEdit { Location = new Point(190, y), Size = new Size(300, 24) };

            _txtNoDataText.EditValueChanged += (_, _) => _isDirty = true;

            grp.Controls.Add(_txtNoDataText);

            y += 36;



            _chkShowTrendCharts = new CheckEdit { Text = "Render Trend Charts Section", Location = new Point(20, y), Size = new Size(250, 22) };

            _chkShowTrendCharts.EditValueChanged += (_, _) => _isDirty = true;

            grp.Controls.Add(_chkShowTrendCharts);



            grp.Controls.Add(new LabelControl { Text = "Chart Height (report units):", Location = new Point(350, y + 4) });

            _spinTrendChartHeight = new SpinEdit { Location = new Point(520, y), Size = new Size(120, 24) };

            _spinTrendChartHeight.Properties.MinValue = 100; _spinTrendChartHeight.Properties.MaxValue = 1500;

            _spinTrendChartHeight.EditValueChanged += (_, _) => _isDirty = true;

            grp.Controls.Add(_spinTrendChartHeight);

            y += 36;



            _chkPageBreakAlarms = new CheckEdit { Text = "Page Break Before Batch Alarms", Location = new Point(20, y), Size = new Size(280, 22) };

            _chkPageBreakAlarms.EditValueChanged += (_, _) => _isDirty = true;

            grp.Controls.Add(_chkPageBreakAlarms);



            _chkPageBreakAudit = new CheckEdit { Text = "Page Break Before Audit Trail", Location = new Point(350, y), Size = new Size(280, 22) };

            _chkPageBreakAudit.EditValueChanged += (_, _) => _isDirty = true;

            grp.Controls.Add(_chkPageBreakAudit);

            y += 32;



            _chkPageBreakSetpoints = new CheckEdit { Text = "Page Break Before Setpoints", Location = new Point(20, y), Size = new Size(280, 22) };

            _chkPageBreakSetpoints.EditValueChanged += (_, _) => _isDirty = true;

            grp.Controls.Add(_chkPageBreakSetpoints);



            grp.Controls.Add(new LabelControl { Text = "Setpoint Columns Per Row:", Location = new Point(350, y + 4) });

            _spinSetpointColsPerRow = new SpinEdit { Location = new Point(520, y), Size = new Size(120, 24) };

            _spinSetpointColsPerRow.Properties.MinValue = 1; _spinSetpointColsPerRow.Properties.MaxValue = 10;

            _spinSetpointColsPerRow.EditValueChanged += (_, _) => _isDirty = true;

            grp.Controls.Add(_spinSetpointColsPerRow);

            y += 32;

            _chkPageBreakDataLog = new CheckEdit { Text = "Page Break Before DataLog", Location = new Point(20, y), Size = new Size(280, 22) };

            _chkPageBreakDataLog.EditValueChanged += (_, _) => _isDirty = true;

            grp.Controls.Add(_chkPageBreakDataLog);

            _chkPageBreakReason = new CheckEdit { Text = "Page Break Before Reason For Change", Location = new Point(350, y), Size = new Size(320, 22) };

            _chkPageBreakReason.EditValueChanged += (_, _) => _isDirty = true;

            grp.Controls.Add(_chkPageBreakReason);

            y += 36;



            _chkShowLogoInHeader = new CheckEdit { Text = "Show Company Logo in Repeating Page Header", Location = new Point(20, y), Size = new Size(350, 22) };

            _chkShowLogoInHeader.EditValueChanged += (_, _) => _isDirty = true;

            grp.Controls.Add(_chkShowLogoInHeader);

            y += 32;



            _chkShowBatchSize = new CheckEdit { Text = "Show Batch Size in Repeating Page Header", Location = new Point(20, y), Size = new Size(320, 22) };

            _chkShowBatchSize.EditValueChanged += (_, _) => _isDirty = true;

            grp.Controls.Add(_chkShowBatchSize);



            _chkShowLotNo = new CheckEdit { Text = "Show Lot No in Repeating Page Header", Location = new Point(350, y), Size = new Size(320, 22) };

            _chkShowLotNo.EditValueChanged += (_, _) => _isDirty = true;

            grp.Controls.Add(_chkShowLotNo);

            y += 32;



            grp.Controls.Add(new LabelControl { Text = "Logo Header Height:", Location = new Point(20, y + 4) });

            _spinLogoHeaderHeight = new SpinEdit { Location = new Point(190, y), Size = new Size(120, 24) };

            _spinLogoHeaderHeight.Properties.MinValue = 10; _spinLogoHeaderHeight.Properties.MaxValue = 200;

            _spinLogoHeaderHeight.EditValueChanged += (_, _) => _isDirty = true;

            grp.Controls.Add(_spinLogoHeaderHeight);



            grp.Controls.Add(new LabelControl { Text = "Logo Header Width:", Location = new Point(350, y + 4) });

            _spinLogoHeaderWidth = new SpinEdit { Location = new Point(520, y), Size = new Size(120, 24) };

            _spinLogoHeaderWidth.Properties.MinValue = 10; _spinLogoHeaderWidth.Properties.MaxValue = 500;

            _spinLogoHeaderWidth.EditValueChanged += (_, _) => _isDirty = true;

            grp.Controls.Add(_spinLogoHeaderWidth);

            y += 32;



            grp.Controls.Add(new LabelControl { Text = "Logo Cover Height:", Location = new Point(20, y + 4) });

            _spinLogoCoverHeight = new SpinEdit { Location = new Point(190, y), Size = new Size(120, 24) };

            _spinLogoCoverHeight.Properties.MinValue = 20; _spinLogoCoverHeight.Properties.MaxValue = 400;

            _spinLogoCoverHeight.EditValueChanged += (_, _) => _isDirty = true;

            grp.Controls.Add(_spinLogoCoverHeight);



            grp.Controls.Add(new LabelControl { Text = "Logo Cover Width:", Location = new Point(350, y + 4) });

            _spinLogoCoverWidth = new SpinEdit { Location = new Point(520, y), Size = new Size(120, 24) };

            _spinLogoCoverWidth.Properties.MinValue = 20; _spinLogoCoverWidth.Properties.MaxValue = 800;

            _spinLogoCoverWidth.EditValueChanged += (_, _) => _isDirty = true;

            grp.Controls.Add(_spinLogoCoverWidth);



            scroll.Controls.Add(grp);

            // [Sections] Group
            var grpSections = new GroupControl
            {
                Text = "Custom Report Section Titles ([Sections])",
                Location = new Point(14, 428),
                Size = new Size(990, 145),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            grpSections.Controls.Add(new LabelControl { Text = "Batch Summary Title:", Location = new Point(20, 32) });
            _txtSecBatchSummaryTitle = new TextEdit { Location = new Point(170, 28), Size = new Size(280, 24) };
            _txtSecBatchSummaryTitle.EditValueChanged += (_, _) => _isDirty = true;
            grpSections.Controls.Add(_txtSecBatchSummaryTitle);

            grpSections.Controls.Add(new LabelControl { Text = "Recipe Parameters Title:", Location = new Point(490, 32) });
            _txtSecRecipeParamsTitle = new TextEdit { Location = new Point(660, 28), Size = new Size(280, 24) };
            _txtSecRecipeParamsTitle.EditValueChanged += (_, _) => _isDirty = true;
            grpSections.Controls.Add(_txtSecRecipeParamsTitle);

            grpSections.Controls.Add(new LabelControl { Text = "DataLog Title:", Location = new Point(20, 68) });
            _txtSecDataLogTitle = new TextEdit { Location = new Point(170, 64), Size = new Size(280, 24) };
            _txtSecDataLogTitle.EditValueChanged += (_, _) => _isDirty = true;
            grpSections.Controls.Add(_txtSecDataLogTitle);

            grpSections.Controls.Add(new LabelControl { Text = "Alarms Title:", Location = new Point(490, 68) });
            _txtSecAlarmsTitle = new TextEdit { Location = new Point(660, 64), Size = new Size(280, 24) };
            _txtSecAlarmsTitle.EditValueChanged += (_, _) => _isDirty = true;
            grpSections.Controls.Add(_txtSecAlarmsTitle);

            grpSections.Controls.Add(new LabelControl { Text = "Reason For Change Title:", Location = new Point(20, 104) });
            _txtSecReasonTitle = new TextEdit { Location = new Point(170, 100), Size = new Size(280, 24) };
            _txtSecReasonTitle.EditValueChanged += (_, _) => _isDirty = true;
            grpSections.Controls.Add(_txtSecReasonTitle);

            grpSections.Controls.Add(new LabelControl { Text = "Audit Trail Title:", Location = new Point(490, 104) });
            _txtSecAuditTitle = new TextEdit { Location = new Point(660, 100), Size = new Size(280, 24) };
            _txtSecAuditTitle.EditValueChanged += (_, _) => _isDirty = true;
            grpSections.Controls.Add(_txtSecAuditTitle);
            scroll.Controls.Add(grpSections);

            // [SignOff], [UI], [Filter] Group
            var grpWorkspace = new GroupControl
            {
                Text = "Sign-Off Labels, Workspace UI & Batch Filter Defaults ([SignOff], [UI], [Filter])",
                Location = new Point(14, 584),
                Size = new Size(990, 145),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            grpWorkspace.Controls.Add(new LabelControl { Text = "Checked By Label:", Location = new Point(20, 32) });
            _txtSignOffCheckedLabel = new TextEdit { Location = new Point(170, 28), Size = new Size(220, 24) };
            _txtSignOffCheckedLabel.EditValueChanged += (_, _) => _isDirty = true;
            grpWorkspace.Controls.Add(_txtSignOffCheckedLabel);

            grpWorkspace.Controls.Add(new LabelControl { Text = "Approved By Label:", Location = new Point(440, 32) });
            _txtSignOffApprovedLabel = new TextEdit { Location = new Point(600, 28), Size = new Size(220, 24) };
            _txtSignOffApprovedLabel.EditValueChanged += (_, _) => _isDirty = true;
            grpWorkspace.Controls.Add(_txtSignOffApprovedLabel);

            grpWorkspace.Controls.Add(new LabelControl { Text = "Default Startup Tab:", Location = new Point(20, 68) });
            _comboUiDefaultTab = new ComboBoxEdit { Location = new Point(170, 64), Size = new Size(160, 24) };
            _comboUiDefaultTab.Properties.Items.AddRange(new[] { "Batches", "Alarms" });
            _comboUiDefaultTab.EditValueChanged += (_, _) => _isDirty = true;
            grpWorkspace.Controls.Add(_comboUiDefaultTab);

            _chkUiShowAlarmTab = new CheckEdit { Text = "Show Alarms Tab in Workspace ([UI] ShowAlarmTab)", Location = new Point(440, 66), Size = new Size(360, 22) };
            _chkUiShowAlarmTab.EditValueChanged += (_, _) => _isDirty = true;
            grpWorkspace.Controls.Add(_chkUiShowAlarmTab);

            grpWorkspace.Controls.Add(new LabelControl { Text = "Default Filter Days Back:", Location = new Point(20, 104) });
            _spinFilterDaysBack = new SpinEdit { Location = new Point(170, 100), Size = new Size(120, 24) };
            _spinFilterDaysBack.Properties.MinValue = 1; _spinFilterDaysBack.Properties.MaxValue = 3650;
            _spinFilterDaysBack.EditValueChanged += (_, _) => _isDirty = true;
            grpWorkspace.Controls.Add(_spinFilterDaysBack);

            grpWorkspace.Controls.Add(new LabelControl { Text = "Max Batch Rows:", Location = new Point(440, 104) });
            _spinFilterMaxBatchRows = new SpinEdit { Location = new Point(600, 100), Size = new Size(120, 24) };
            _spinFilterMaxBatchRows.Properties.MinValue = 10; _spinFilterMaxBatchRows.Properties.MaxValue = 100000;
            _spinFilterMaxBatchRows.EditValueChanged += (_, _) => _isDirty = true;
            grpWorkspace.Controls.Add(_spinFilterMaxBatchRows);
            scroll.Controls.Add(grpWorkspace);

            // [ReportHeader] Group
            var grpHeaderFields = new GroupControl
            {
                Text = "Report Header Metadata Visibility ([ReportHeader] — Applied Across All Reports)",
                Location = new Point(14, 740),
                Size = new Size(990, 190),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            grpHeaderFields.Controls.Add(new LabelControl
            {
                Text = "Toggle header fields shown across all report formats (Batch Size && Lot No stay synced with Repeating Header toggles above):",
                Location = new Point(20, 28),
                Appearance = { ForeColor = Color.DimGray, Font = new Font("Segoe UI", 8.2F, FontStyle.Italic) }
            });
            _headerFieldCheckboxes.Clear();
            const int hdrCols = 4;
            const int hdrColWidth = 235;
            for (int i = 0; i < ReportHeaderFieldDefinitions.Length; i++)
            {
                var (key, label) = ReportHeaderFieldDefinitions[i];
                int col = i % hdrCols;
                int row = i / hdrCols;
                var chk = new CheckEdit
                {
                    Text = label,
                    Checked = true,
                    Location = new Point(20 + col * hdrColWidth, 52 + row * 25),
                    Size = new Size(hdrColWidth - 10, 22)
                };
                chk.EditValueChanged += (_, _) => _isDirty = true;
                grpHeaderFields.Controls.Add(chk);
                _headerFieldCheckboxes[key] = chk;
            }
            if (_headerFieldCheckboxes.TryGetValue("ShowBatchSize", out var chkHdrBatchSize))
            {
                _chkShowBatchSize.CheckedChanged += (_, _) =>
                {
                    if (chkHdrBatchSize.Checked != _chkShowBatchSize.Checked)
                        chkHdrBatchSize.Checked = _chkShowBatchSize.Checked;
                };
                chkHdrBatchSize.CheckedChanged += (_, _) =>
                {
                    if (_chkShowBatchSize.Checked != chkHdrBatchSize.Checked)
                        _chkShowBatchSize.Checked = chkHdrBatchSize.Checked;
                };
            }
            if (_headerFieldCheckboxes.TryGetValue("ShowLotNo", out var chkHdrLotNo))
            {
                _chkShowLotNo.CheckedChanged += (_, _) =>
                {
                    if (chkHdrLotNo.Checked != _chkShowLotNo.Checked)
                        chkHdrLotNo.Checked = _chkShowLotNo.Checked;
                };
                chkHdrLotNo.CheckedChanged += (_, _) =>
                {
                    if (_chkShowLotNo.Checked != chkHdrLotNo.Checked)
                        _chkShowLotNo.Checked = chkHdrLotNo.Checked;
                };
            }
            scroll.Controls.Add(grpHeaderFields);

            page.Controls.Add(scroll);

        }



        private void BuildComplianceTab(XtraTabPage page)

        {

            var scroll = new XtraScrollableControl { Dock = DockStyle.Fill };



            // Security Group

            var grpSec = new GroupControl

            {

                Text = "Security & Report Designer Permissions ([Security])",

                Location = new Point(14, 12),

                Size = new Size(990, 110),

                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right

            };

            grpSec.Controls.Add(new LabelControl { Text = "Report Designer Unlock Password:", Location = new Point(20, 35) });

            _txtDesignerPassword = new TextEdit { Location = new Point(240, 32), Size = new Size(200, 24) };

            _txtDesignerPassword.Properties.PasswordChar = '●';

            _txtDesignerPassword.EditValueChanged += (_, _) => _isDirty = true;

            grpSec.Controls.Add(_txtDesignerPassword);



            _chkAllowDesign = new CheckEdit { Text = "Allow End-User Report Design at Panel", Location = new Point(480, 34), Size = new Size(300, 22) };

            _chkAllowDesign.EditValueChanged += (_, _) => _isDirty = true;

            grpSec.Controls.Add(_chkAllowDesign);



            _chkRequireSignOff = new CheckEdit { Text = "Require Electronic Sign-Off Before Print/Export (21 CFR Part 11)", Location = new Point(20, 70), Size = new Size(420, 22) };

            _chkRequireSignOff.EditValueChanged += (_, _) => _isDirty = true;

            grpSec.Controls.Add(_chkRequireSignOff);



            _chkDraftWatermark = new CheckEdit { Text = "Stamp 'DRAFT' Watermark Until Approved", Location = new Point(480, 70), Size = new Size(300, 22) };

            _chkDraftWatermark.EditValueChanged += (_, _) => _isDirty = true;

            grpSec.Controls.Add(_chkDraftWatermark);



            scroll.Controls.Add(grpSec);



            // Formats Group

            var grpFormats = new GroupControl

            {

                Text = "DateTime, Number & Unit Formats ([Report])",

                Location = new Point(14, 130),

                Size = new Size(990, 180),

                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right

            };



            int y = 30;

            grpFormats.Controls.Add(new LabelControl { Text = "Date Format:", Location = new Point(20, y + 4) });

            _txtDateFormat = new TextEdit { Location = new Point(120, y), Size = new Size(130, 24) };

            _txtDateFormat.EditValueChanged += (_, _) => _isDirty = true;

            grpFormats.Controls.Add(_txtDateFormat);



            grpFormats.Controls.Add(new LabelControl { Text = "Time Format:", Location = new Point(270, y + 4) });

            _txtTimeFormat = new TextEdit { Location = new Point(360, y), Size = new Size(130, 24) };

            _txtTimeFormat.EditValueChanged += (_, _) => _isDirty = true;

            grpFormats.Controls.Add(_txtTimeFormat);



            grpFormats.Controls.Add(new LabelControl { Text = "DateTime Format:", Location = new Point(510, y + 4) });

            _txtDateTimeFormat = new TextEdit { Location = new Point(620, y), Size = new Size(160, 24) };

            _txtDateTimeFormat.EditValueChanged += (_, _) => _isDirty = true;

            grpFormats.Controls.Add(_txtDateTimeFormat);



            grpFormats.Controls.Add(new LabelControl { Text = "Number Format:", Location = new Point(800, y + 4) });

            _txtNumberFormat = new TextEdit { Location = new Point(900, y), Size = new Size(70, 24) };

            _txtNumberFormat.EditValueChanged += (_, _) => _isDirty = true;

            grpFormats.Controls.Add(_txtNumberFormat);



            y += 36;

            grpFormats.Controls.Add(new LabelControl { Text = "Speed Units:", Location = new Point(20, y + 4) });

            _txtSpeedUnits = new TextEdit { Location = new Point(120, y), Size = new Size(90, 24) };

            _txtSpeedUnits.EditValueChanged += (_, _) => _isDirty = true;

            grpFormats.Controls.Add(_txtSpeedUnits);



            grpFormats.Controls.Add(new LabelControl { Text = "Current Units:", Location = new Point(230, y + 4) });

            _txtCurrentUnits = new TextEdit { Location = new Point(320, y), Size = new Size(90, 24) };

            _txtCurrentUnits.EditValueChanged += (_, _) => _isDirty = true;

            grpFormats.Controls.Add(_txtCurrentUnits);



            grpFormats.Controls.Add(new LabelControl { Text = "Force Units:", Location = new Point(430, y + 4) });

            _txtForceUnits = new TextEdit { Location = new Point(520, y), Size = new Size(90, 24) };

            _txtForceUnits.EditValueChanged += (_, _) => _isDirty = true;

            grpFormats.Controls.Add(_txtForceUnits);



            grpFormats.Controls.Add(new LabelControl { Text = "Gap Units:", Location = new Point(630, y + 4) });

            _txtGapUnits = new TextEdit { Location = new Point(710, y), Size = new Size(90, 24) };

            _txtGapUnits.EditValueChanged += (_, _) => _isDirty = true;

            grpFormats.Controls.Add(_txtGapUnits);



            grpFormats.Controls.Add(new LabelControl { Text = "Duration Units:", Location = new Point(820, y + 4) });

            _txtDurationUnits = new TextEdit { Location = new Point(910, y), Size = new Size(60, 24) };

            _txtDurationUnits.EditValueChanged += (_, _) => _isDirty = true;

            grpFormats.Controls.Add(_txtDurationUnits);



            y += 36;

            grpFormats.Controls.Add(new LabelControl { Text = "Temp Units:", Location = new Point(20, y + 4) });

            _txtTempUnits = new TextEdit { Location = new Point(120, y), Size = new Size(90, 24) };

            _txtTempUnits.EditValueChanged += (_, _) => _isDirty = true;

            grpFormats.Controls.Add(_txtTempUnits);



            grpFormats.Controls.Add(new LabelControl { Text = "Pressure Units:", Location = new Point(230, y + 4) });

            _txtPressureUnits = new TextEdit { Location = new Point(320, y), Size = new Size(90, 24) };

            _txtPressureUnits.EditValueChanged += (_, _) => _isDirty = true;

            grpFormats.Controls.Add(_txtPressureUnits);



            grpFormats.Controls.Add(new LabelControl { Text = "Flow Units:", Location = new Point(430, y + 4) });

            _txtFlowUnits = new TextEdit { Location = new Point(520, y), Size = new Size(90, 24) };

            _txtFlowUnits.EditValueChanged += (_, _) => _isDirty = true;

            grpFormats.Controls.Add(_txtFlowUnits);



            scroll.Controls.Add(grpFormats);



            // Paths & Environment

            var grpEnv = new GroupControl

            {

                Text = "Report Engine Paths & Artifacts ([Report])",

                Location = new Point(14, 320),

                Size = new Size(990, 150),

                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right

            };



            grpEnv.Controls.Add(new LabelControl { Text = "Skin:", Location = new Point(20, 35) });

            _comboSkin = new ComboBoxEdit { Location = new Point(80, 32), Size = new Size(150, 24) };

            _comboSkin.Properties.Items.AddRange(new[] { "The Bezier", "Basic", "Office 2019 Colorful", "WXI", "Visual Studio 2013 Blue" });

            _comboSkin.EditValueChanged += (_, _) => _isDirty = true;

            grpEnv.Controls.Add(_comboSkin);



            grpEnv.Controls.Add(new LabelControl { Text = "Page Size:", Location = new Point(250, 35) });

            _comboPageSize = new ComboBoxEdit { Location = new Point(320, 32), Size = new Size(100, 24) };

            _comboPageSize.Properties.Items.AddRange(new[] { "A4", "Letter", "Legal" });

            _comboPageSize.EditValueChanged += (_, _) => _isDirty = true;

            grpEnv.Controls.Add(_comboPageSize);



            grpEnv.Controls.Add(new LabelControl { Text = "Watermark Text:", Location = new Point(450, 35) });

            _txtWatermarkText = new TextEdit { Location = new Point(560, 32), Size = new Size(180, 24) };

            _txtWatermarkText.EditValueChanged += (_, _) => _isDirty = true;

            grpEnv.Controls.Add(_txtWatermarkText);



            grpEnv.Controls.Add(new LabelControl { Text = "Template Directory:", Location = new Point(20, 72) });

            _txtTemplateDir = new TextEdit { Location = new Point(150, 68), Size = new Size(300, 24) };

            _txtTemplateDir.EditValueChanged += (_, _) => _isDirty = true;

            grpEnv.Controls.Add(_txtTemplateDir);



            grpEnv.Controls.Add(new LabelControl { Text = "Export Directory:", Location = new Point(480, 72) });

            _txtExportDir = new TextEdit { Location = new Point(590, 68), Size = new Size(380, 24), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };

            _txtExportDir.EditValueChanged += (_, _) => _isDirty = true;

            grpEnv.Controls.Add(_txtExportDir);



            grpEnv.Controls.Add(new LabelControl { Text = "Dataset Directory:", Location = new Point(20, 108) });

            _txtDataSetDir = new TextEdit { Location = new Point(150, 104), Size = new Size(300, 24) };

            _txtDataSetDir.EditValueChanged += (_, _) => _isDirty = true;

            grpEnv.Controls.Add(_txtDataSetDir);



            _chkExportDataSetXml = new CheckEdit { Text = "Export DataSet XML on Report Generation (for Crystal Reports)", Location = new Point(480, 106), Size = new Size(400, 22) };

            _chkExportDataSetXml.EditValueChanged += (_, _) => _isDirty = true;

            grpEnv.Controls.Add(_chkExportDataSetXml);



            scroll.Controls.Add(grpEnv);

            page.Controls.Add(scroll);

        }



        private void BuildBatchDialogTab(XtraTabPage page)

        {

            var scroll = new XtraScrollableControl { Dock = DockStyle.Fill };

            var grp = new GroupControl

            {

                Text = "Interactive Band Selector & Default Section Checkboxes ([BatchReport])",

                Location = new Point(14, 12),

                Size = new Size(990, 380),

                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right

            };



            _chkAskPreview = new CheckEdit { Text = "Show Band Selector Before Preview", Location = new Point(20, 35), Size = new Size(260, 22) };

            _chkAskPreview.EditValueChanged += (_, _) => _isDirty = true;

            grp.Controls.Add(_chkAskPreview);



            _chkAskPrint = new CheckEdit { Text = "Show Band Selector Before Print", Location = new Point(320, 35), Size = new Size(260, 22) };

            _chkAskPrint.EditValueChanged += (_, _) => _isDirty = true;

            grp.Controls.Add(_chkAskPrint);



            _chkAskExport = new CheckEdit { Text = "Show Band Selector Before Export", Location = new Point(620, 35), Size = new Size(260, 22) };

            _chkAskExport.EditValueChanged += (_, _) => _isDirty = true;

            grp.Controls.Add(_chkAskExport);



            grp.Controls.Add(new LabelControl

            {

                Text = "Default Initial Checkbox States for Report Sections:",

                Font = new Font("Segoe UI", 9F, FontStyle.Bold),

                Location = new Point(20, 80)

            });



            int y = 110;

            _chkDefCover = new CheckEdit { Text = "Cover Page", Location = new Point(40, y), Size = new Size(200, 22) };

            _chkDefSummary = new CheckEdit { Text = "Batch Summary", Location = new Point(260, y), Size = new Size(200, 22) };

            _chkDefParams = new CheckEdit { Text = "Recipe Parameters", Location = new Point(480, y), Size = new Size(200, 22) };

            y += 32;

            _chkDefDataLog = new CheckEdit { Text = "Data Log", Location = new Point(40, y), Size = new Size(200, 22) };

            _chkDefAlarms = new CheckEdit { Text = "Batch Alarms", Location = new Point(260, y), Size = new Size(200, 22) };

            _chkDefReason = new CheckEdit { Text = "Reason For Change", Location = new Point(480, y), Size = new Size(200, 22) };

            y += 32;

            _chkDefAudit = new CheckEdit { Text = "Audit Trail", Location = new Point(40, y), Size = new Size(200, 22) };

            _chkDefTrends = new CheckEdit { Text = "Trend Charts", Location = new Point(260, y), Size = new Size(200, 22) };

            _chkDefSignatures = new CheckEdit { Text = "Electronic Signatures", Location = new Point(480, y), Size = new Size(200, 22) };



            foreach (var chk in new[] { _chkDefCover, _chkDefSummary, _chkDefParams, _chkDefDataLog, _chkDefAlarms, _chkDefReason, _chkDefAudit, _chkDefTrends, _chkDefSignatures })

            {

                chk.EditValueChanged += (_, _) => _isDirty = true;

                grp.Controls.Add(chk);

            }



            scroll.Controls.Add(grp);

            page.Controls.Add(scroll);

        }



        private void BuildThemeTab(XtraTabPage page)

        {

            var scroll = new XtraScrollableControl { Dock = DockStyle.Fill };

            var grp = new GroupControl

            {

                Text = "Corporate Visual Appearance & Palette Styling ([Theme])",

                Location = new Point(14, 12),

                Size = new Size(990, 480),

                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right

            };



            int y = 35;

            void AddColor(string label, ref ColorPickEdit cp)

            {

                grp.Controls.Add(new LabelControl { Text = label, Location = new Point(20, y + 4), Size = new Size(140, 20) });

                cp = new ColorPickEdit { Location = new Point(170, y), Size = new Size(160, 24) };

                cp.EditValueChanged += (_, _) => _isDirty = true;

                grp.Controls.Add(cp);

                y += 36;

            }



            AddColor("Primary Color:", ref _colorPickerPrimary);

            AddColor("Accent Color:", ref _colorPickerAccent);

            AddColor("Header Fill Color:", ref _colorPickerHeaderFill);

            AddColor("Zebra Row Color:", ref _colorPickerZebra);

            AddColor("Line / Border Color:", ref _colorPickerLine);

            AddColor("Alarm Color:", ref _colorPickerAlarm);



            grp.Controls.Add(new LabelControl { Text = "Font Family:", Location = new Point(400, 39) });

            _comboFont = new ComboBoxEdit { Location = new Point(520, 35), Size = new Size(180, 24) };

            _comboFont.Properties.Items.AddRange(new[] { "Segoe UI", "Arial", "Calibri", "Tahoma", "Times New Roman" });

            _comboFont.EditValueChanged += (_, _) => _isDirty = true;

            grp.Controls.Add(_comboFont);



            grp.Controls.Add(new LabelControl { Text = "Cover Title Font Size:", Location = new Point(400, 75) });

            _spinTitleFontSize = new SpinEdit { Location = new Point(560, 71), Size = new Size(100, 24) };

            _spinTitleFontSize.Properties.MinValue = 10; _spinTitleFontSize.Properties.MaxValue = 40;

            _spinTitleFontSize.EditValueChanged += (_, _) => _isDirty = true;

            grp.Controls.Add(_spinTitleFontSize);



            grp.Controls.Add(new LabelControl { Text = "Section Heading Font Size:", Location = new Point(400, 111) });

            _spinHeadingFontSize = new SpinEdit { Location = new Point(560, 107), Size = new Size(100, 24) };

            _spinHeadingFontSize.Properties.MinValue = 8; _spinHeadingFontSize.Properties.MaxValue = 24;

            _spinHeadingFontSize.EditValueChanged += (_, _) => _isDirty = true;

            grp.Controls.Add(_spinHeadingFontSize);



            grp.Controls.Add(new LabelControl { Text = "Body Font Size:", Location = new Point(400, 147) });

            _spinBodyFontSize = new SpinEdit { Location = new Point(560, 143), Size = new Size(100, 24) };

            _spinBodyFontSize.Properties.MinValue = 6; _spinBodyFontSize.Properties.MaxValue = 18;

            _spinBodyFontSize.EditValueChanged += (_, _) => _isDirty = true;

            grp.Controls.Add(_spinBodyFontSize);



            grp.Controls.Add(new LabelControl { Text = "Col Header Font Size:", Location = new Point(400, 183) });

            _spinColHeaderFontSize = new SpinEdit { Location = new Point(560, 179), Size = new Size(100, 24) };

            _spinColHeaderFontSize.Properties.MinValue = 6; _spinColHeaderFontSize.Properties.MaxValue = 18;

            _spinColHeaderFontSize.EditValueChanged += (_, _) => _isDirty = true;

            grp.Controls.Add(_spinColHeaderFontSize);



            // Margins

            grp.Controls.Add(new LabelControl { Text = "Margin Left:", Location = new Point(740, 39) });

            _spinMarginLeft = new SpinEdit { Location = new Point(830, 35), Size = new Size(90, 24) };

            _spinMarginLeft.Properties.MinValue = 0; _spinMarginLeft.Properties.MaxValue = 200;

            _spinMarginLeft.EditValueChanged += (_, _) => _isDirty = true;

            grp.Controls.Add(_spinMarginLeft);



            grp.Controls.Add(new LabelControl { Text = "Margin Right:", Location = new Point(740, 75) });

            _spinMarginRight = new SpinEdit { Location = new Point(830, 71), Size = new Size(90, 24) };

            _spinMarginRight.Properties.MinValue = 0; _spinMarginRight.Properties.MaxValue = 200;

            _spinMarginRight.EditValueChanged += (_, _) => _isDirty = true;

            grp.Controls.Add(_spinMarginRight);



            grp.Controls.Add(new LabelControl { Text = "Margin Top:", Location = new Point(740, 111) });

            _spinMarginTop = new SpinEdit { Location = new Point(830, 107), Size = new Size(90, 24) };

            _spinMarginTop.Properties.MinValue = 0; _spinMarginTop.Properties.MaxValue = 200;

            _spinMarginTop.EditValueChanged += (_, _) => _isDirty = true;

            grp.Controls.Add(_spinMarginTop);



            grp.Controls.Add(new LabelControl { Text = "Margin Bottom:", Location = new Point(740, 147) });

            _spinMarginBottom = new SpinEdit { Location = new Point(830, 143), Size = new Size(90, 24) };

            _spinMarginBottom.Properties.MinValue = 0; _spinMarginBottom.Properties.MaxValue = 200;

            _spinMarginBottom.EditValueChanged += (_, _) => _isDirty = true;

            grp.Controls.Add(_spinMarginBottom);



            scroll.Controls.Add(grp);

            page.Controls.Add(scroll);

        }



        private void BuildExportTab(XtraTabPage page)

        {

            var scroll = new XtraScrollableControl { Dock = DockStyle.Fill };

            var grp = new GroupControl

            {

                Text = "Automated File Naming & Export Targets ([Export])",

                Location = new Point(14, 12),

                Size = new Size(990, 250),

                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right

            };



            grp.Controls.Add(new LabelControl { Text = "File Name Pattern:", Location = new Point(20, 35) });

            _txtFileNamePattern = new TextEdit { Location = new Point(180, 32), Size = new Size(450, 24) };

            _txtFileNamePattern.EditValueChanged += (_, _) => _isDirty = true;

            grp.Controls.Add(_txtFileNamePattern);



            grp.Controls.Add(new LabelControl

            {

                Text = "Tokens: {RecipeType}, {BatchId}, {LotNo}, {Date}, {Time}, {DateTime}",

                Location = new Point(650, 36),

                Appearance = { ForeColor = Color.Gray, Font = new Font("Segoe UI", 8.5F, FontStyle.Italic) }

            });



            grp.Controls.Add(new LabelControl { Text = "Auto Export Directory:", Location = new Point(20, 75) });

            _txtAutoExportDir = new TextEdit { Location = new Point(180, 72), Size = new Size(600, 24) };

            _txtAutoExportDir.EditValueChanged += (_, _) => _isDirty = true;

            grp.Controls.Add(_txtAutoExportDir);



            _chkOpenFolderExport = new CheckEdit { Text = "Open Folder After Export Completes", Location = new Point(180, 115), Size = new Size(300, 22) };

            _chkOpenFolderExport.EditValueChanged += (_, _) => _isDirty = true;

            grp.Controls.Add(_chkOpenFolderExport);



            scroll.Controls.Add(grp);

            page.Controls.Add(scroll);

        }



        private void BuildTrendsAndGridsTab(XtraTabPage page)

        {

            var scroll = new XtraScrollableControl { Dock = DockStyle.Fill };



            // Group 1: Dynamic Multi-Trend Charts & Multi-Page Layout ([TrendCharts])

            var grpDynamicCharts = new GroupControl

            {

                Text = "Dynamic Trend Charts & Multi-Page Layout ([TrendCharts]) - Combine Multiple Trends Into 1 Chart, Multiple Pages",

                Location = new Point(14, 12),

                Size = new Size(990, 275),

                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right

            };



            var lblChartList = new LabelControl

            {

                Text = "Configured Trend Charts (Pages in Batch Report):",

                Location = new Point(15, 30),

                Font = new Font("Segoe UI", 9F, FontStyle.Bold)

            };

            grpDynamicCharts.Controls.Add(lblChartList);



            var lblGlobalSource = new LabelControl

            {

                Text = "Global Telemetry Source ([TrendCharts] TrendDataSource):",

                Location = new Point(415, 26),

                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),

                Anchor = AnchorStyles.Top | AnchorStyles.Right

            };

            grpDynamicCharts.Controls.Add(lblGlobalSource);



            _comboTrendDataSource = new ComboBoxEdit

            {

                Location = new Point(780, 22),

                Size = new Size(195, 24),

                Anchor = AnchorStyles.Top | AnchorStyles.Right

            };

            _comboTrendDataSource.Properties.Items.AddRange(new[] { "Auto", "DataLog", "WinCcArchive" });

            _comboTrendDataSource.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;

            _comboTrendDataSource.EditValueChanged += (_, _) => _isDirty = true;

            grpDynamicCharts.Controls.Add(_comboTrendDataSource);



            _lstTrendCharts = new ListBoxControl

            {

                Location = new Point(15, 52),

                Size = new Size(380, 172)

            };

            _lstTrendCharts.SelectedIndexChanged += (_, _) => OnChartListSelectionChanged();

            grpDynamicCharts.Controls.Add(_lstTrendCharts);



            _btnAddChart = new SimpleButton

            {

                Text = "+ Add",

                Location = new Point(15, 232),

                Size = new Size(70, 28)

            };

            _btnAddChart.Click += (_, _) => OnAddChartClicked();

            grpDynamicCharts.Controls.Add(_btnAddChart);



            _btnRemoveChart = new SimpleButton

            {

                Text = "- Remove",

                Location = new Point(90, 232),

                Size = new Size(75, 28)

            };

            _btnRemoveChart.Click += (_, _) => OnRemoveChartClicked();

            grpDynamicCharts.Controls.Add(_btnRemoveChart);



            _btnSampleCharts = new SimpleButton

            {

                Text = "WinCC Demo",

                Location = new Point(170, 232),

                Size = new Size(100, 28)

            };

            _btnSampleCharts.Click += (_, _) => OnLoadSampleChartsClicked();

            grpDynamicCharts.Controls.Add(_btnSampleCharts);



            _btnSampleDataLogCharts = new SimpleButton

            {

                Text = "DataLog Demo",

                Location = new Point(275, 232),

                Size = new Size(120, 28)

            };

            _btnSampleDataLogCharts.Click += (_, _) => OnLoadDataLogSampleChartsClicked();

            grpDynamicCharts.Controls.Add(_btnSampleDataLogCharts);



            // Right side: Selected Chart Details

            var grpChartDetails = new PanelControl

            {

                Location = new Point(415, 52),

                Size = new Size(560, 212),

                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right

            };



            grpChartDetails.Controls.Add(new LabelControl { Text = "Chart Title / Page Heading:", Location = new Point(12, 10), Font = new Font("Segoe UI", 8.5F, FontStyle.Bold) });

            _txtChartTitle = new TextEdit { Location = new Point(185, 6), Size = new Size(360, 24), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };

            _txtChartTitle.EditValueChanged += (_, _) => OnChartInputEdited();

            grpChartDetails.Controls.Add(_txtChartTitle);



            grpChartDetails.Controls.Add(new LabelControl { Text = "Chart Data Source:", Location = new Point(12, 38), Font = new Font("Segoe UI", 8.5F, FontStyle.Bold) });

            _comboChartSource = new ComboBoxEdit { Location = new Point(185, 34), Size = new Size(160, 24) };

            _comboChartSource.Properties.Items.AddRange(new[] { "Auto", "DataLog", "WinCcArchive" });

            _comboChartSource.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;

            _comboChartSource.EditValueChanged += (_, _) => OnChartInputEdited();

            grpChartDetails.Controls.Add(_comboChartSource);



            _btnInsertDataLogColumns = new SimpleButton

            {

                Text = "+ Pick DataLog Columns...",

                Location = new Point(355, 32),

                Size = new Size(190, 28),

                Anchor = AnchorStyles.Top | AnchorStyles.Right

            };

            _btnInsertDataLogColumns.Click += (_, _) => OnInsertDataLogColumnsClicked();

            grpChartDetails.Controls.Add(_btnInsertDataLogColumns);



            grpChartDetails.Controls.Add(new LabelControl { Text = "Tags / Columns in Chart:", Location = new Point(12, 68), Font = new Font("Segoe UI", 8.5F, FontStyle.Bold) });

            _txtChartTags = new TextEdit { Location = new Point(185, 64), Size = new Size(215, 24), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };

            _txtChartTags.Properties.NullValuePrompt = "e.g. ROLLS_FORCE, ROLLS_GAP or Tag 1, 3";

            _txtChartTags.Properties.ShowNullValuePromptWhenFocused = true;

            _txtChartTags.EditValueChanged += (_, _) => OnChartInputEdited();

            grpChartDetails.Controls.Add(_txtChartTags);



            _btnBrowseChartTags = new SimpleButton

            {

                Text = "Browse WinCC...",

                Location = new Point(408, 62),

                Size = new Size(137, 28),

                Anchor = AnchorStyles.Top | AnchorStyles.Right

            };

            _btnBrowseChartTags.Click += (_, _) => OnBrowseChartTagsClicked();

            grpChartDetails.Controls.Add(_btnBrowseChartTags);



            grpChartDetails.Controls.Add(new LabelControl { Text = "Y-Axis Title / Units:", Location = new Point(12, 98) });

            _txtChartYAxis = new TextEdit { Location = new Point(185, 94), Size = new Size(135, 24) };

            _txtChartYAxis.EditValueChanged += (_, _) => OnChartInputEdited();

            grpChartDetails.Controls.Add(_txtChartYAxis);



            var lblHeight = new LabelControl { Text = "Chart Height:", Location = new Point(332, 98), Anchor = AnchorStyles.Top | AnchorStyles.Right };

            grpChartDetails.Controls.Add(lblHeight);

            _spinChartHeight = new SpinEdit { Location = new Point(408, 94), Size = new Size(137, 24), Anchor = AnchorStyles.Top | AnchorStyles.Right };

            _spinChartHeight.Properties.MinValue = 200;

            _spinChartHeight.Properties.MaxValue = 1200;

            _spinChartHeight.Properties.IsFloatValue = false;

            _spinChartHeight.EditValueChanged += (_, _) => OnChartInputEdited();

            grpChartDetails.Controls.Add(_spinChartHeight);



            _chkChartPageBreak = new CheckEdit

            {

                Text = "Start this chart on a new page in the Batch Report (XRPageBreak)",

                Location = new Point(185, 126),

                Size = new Size(360, 22),

                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right

            };

            _chkChartPageBreak.EditValueChanged += (_, _) => OnChartInputEdited();

            grpChartDetails.Controls.Add(_chkChartPageBreak);



            var lblHint = new LabelControl

            {

                Text = "Note: Choose DataLog to plot telemetry columns (e.g. ROLLS_FORCE, ROLLS_GAP) or WinCcArchive for Siemens SCADA tag archives. Separate multiple tags with commas to plot multiple curves on one chart.",

                Location = new Point(12, 150),

                Size = new Size(530, 56),

                Font = new Font("Segoe UI", 8F, FontStyle.Italic),

                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right

            };

            lblHint.Appearance.ForeColor = ColorTranslator.FromHtml("#64748b");

            grpChartDetails.Controls.Add(lblHint);



            grpDynamicCharts.Controls.Add(grpChartDetails);

            scroll.Controls.Add(grpDynamicCharts);



            // Group 2: Trend Tag Print Order ([CCS] TrendTagOrder)

            var grpTrends = new GroupControl

            {

                Text = "Legacy Trend Tag Print Order ([CCS] TrendTagOrder)",

                Location = new Point(14, 295),

                Size = new Size(990, 80),

                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right

            };

            grpTrends.Controls.Add(new LabelControl { Text = "Comma-separated tag list (e.g. ROLLS_FORCE, ROLLS_GAP, HFS_SPEED):", Location = new Point(15, 26) });

            _txtTrendTagOrder = new TextEdit { Location = new Point(15, 48), Size = new Size(950, 24), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };

            _txtTrendTagOrder.EditValueChanged += (_, _) => _isDirty = true;

            grpTrends.Controls.Add(_txtTrendTagOrder);

            scroll.Controls.Add(grpTrends);



            // Group 3: Audit Columns

            var grpAuditCols = new GroupControl

            {

                Text = "Audit Trail Report Columns (Batch & Standalone) ([AuditColumns])",

                Location = new Point(14, 385),

                Size = new Size(990, 165),

                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right

            };

            _chkAuditColDate = new CheckEdit { Text = "Date", Location = new Point(20, 30), Size = new Size(70, 22) };

            _chkAuditColTime = new CheckEdit { Text = "Time", Location = new Point(100, 30), Size = new Size(70, 22) };

            _chkAuditColOldVal = new CheckEdit { Text = "Old Value", Location = new Point(180, 30), Size = new Size(95, 22) };

            _chkAuditColNewVal = new CheckEdit { Text = "New Value", Location = new Point(285, 30), Size = new Size(95, 22) };

            _chkAuditColComment = new CheckEdit { Text = "Comment / Reason", Location = new Point(390, 30), Size = new Size(145, 22) };

            _chkAuditColTags = new CheckEdit { Text = "Tags / Event", Location = new Point(545, 30), Size = new Size(115, 22) };

            _chkAuditColUser = new CheckEdit { Text = "User", Location = new Point(670, 30), Size = new Size(75, 22) };

            _chkAuditColEvent = new CheckEdit { Text = "Raw Event", Location = new Point(755, 30), Size = new Size(105, 22) };



            foreach (var c in new[] { _chkAuditColDate, _chkAuditColTime, _chkAuditColOldVal, _chkAuditColNewVal, _chkAuditColComment, _chkAuditColTags, _chkAuditColUser, _chkAuditColEvent })

            {

                c.EditValueChanged += (_, _) => _isDirty = true;

                grpAuditCols.Controls.Add(c);

            }

            _chkListExtendedAuditCols = new CheckedListBoxControl
            {
                Location = new Point(20, 58),
                Size = new Size(950, 95),
                MultiColumn = true,
                ColumnWidth = 185,
                CheckOnClick = true,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            foreach (var key in ExtendedAuditColumnKeys)
                _chkListExtendedAuditCols.Items.Add(key, false);
            _chkListExtendedAuditCols.ItemCheck += (_, _) => _isDirty = true;
            grpAuditCols.Controls.Add(_chkListExtendedAuditCols);

            scroll.Controls.Add(grpAuditCols);



            // Group 4: DataLog Columns (All CCS compactor drives: HFS, VFS, IFS, SB, ROLLS, MILL)

            var grpDl = new GroupControl

            {

                Text = "Process DataLog Column Visibility, Captions, Formats & Custom Columns ([DataLog])",

                Location = new Point(14, 560),

                Size = new Size(990, 370),

                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right

            };

            _chkDlDate = new CheckEdit { Text = "Date", Location = new Point(20, 28), Size = new Size(65, 22) };

            _chkDlTime = new CheckEdit { Text = "Time", Location = new Point(90, 28), Size = new Size(65, 22) };

            _chkDlHFSAmp = new CheckEdit { Text = "HFS Amp", Location = new Point(165, 28), Size = new Size(80, 22) };

            _chkDlHFSRpm = new CheckEdit { Text = "HFS RPM", Location = new Point(255, 28), Size = new Size(80, 22) };

            _chkDlVFSAmp = new CheckEdit { Text = "VFS Amp", Location = new Point(345, 28), Size = new Size(80, 22) };

            _chkDlVFSRpm = new CheckEdit { Text = "VFS RPM", Location = new Point(435, 28), Size = new Size(80, 22) };

            _chkDlIFSAmp = new CheckEdit { Text = "IFS Amp", Location = new Point(525, 28), Size = new Size(80, 22) };

            _chkDlIFSRpm = new CheckEdit { Text = "IFS RPM", Location = new Point(615, 28), Size = new Size(80, 22) };



            _chkDlSBAmp = new CheckEdit { Text = "SB Amp", Location = new Point(20, 56), Size = new Size(80, 22) };

            _chkDlSBRpm = new CheckEdit { Text = "SB RPM", Location = new Point(105, 56), Size = new Size(80, 22) };

            _chkDlRollsAmp = new CheckEdit { Text = "Rolls Amp", Location = new Point(195, 56), Size = new Size(80, 22) };

            _chkDlRollsRpm = new CheckEdit { Text = "Rolls RPM", Location = new Point(285, 56), Size = new Size(80, 22) };

            _chkDlMillAmp = new CheckEdit { Text = "Mill Amp", Location = new Point(375, 56), Size = new Size(80, 22) };

            _chkDlMillRpm = new CheckEdit { Text = "Mill RPM", Location = new Point(465, 56), Size = new Size(80, 22) };

            _chkDlRollForce = new CheckEdit { Text = "Roll Force", Location = new Point(555, 56), Size = new Size(85, 22) };

            _chkDlRollGap = new CheckEdit { Text = "Roll Gap", Location = new Point(645, 56), Size = new Size(80, 22) };

            _chkDlWaterInlet = new CheckEdit { Text = "Water Inlet", Location = new Point(730, 28), Size = new Size(90, 22) };

            _chkDlWaterOutlet = new CheckEdit { Text = "Water Outlet", Location = new Point(825, 28), Size = new Size(95, 22) };

            _chkDlVacuumDeaeration = new CheckEdit { Text = "Vacuum De-aeration", Location = new Point(730, 56), Size = new Size(140, 22) };



            foreach (var c in new[]

            {

                _chkDlDate, _chkDlTime, _chkDlHFSAmp, _chkDlHFSRpm, _chkDlVFSAmp, _chkDlVFSRpm,

                _chkDlIFSAmp, _chkDlIFSRpm, _chkDlSBAmp, _chkDlSBRpm,

                _chkDlRollsAmp, _chkDlRollsRpm, _chkDlMillAmp, _chkDlMillRpm, _chkDlRollForce, _chkDlRollGap,

                _chkDlWaterInlet, _chkDlWaterOutlet, _chkDlVacuumDeaeration

            })

            {

                c.EditValueChanged += (_, _) => _isDirty = true;

                grpDl.Controls.Add(c);

            }



            _chkDlShowCustomColumns = new CheckEdit

            {

                Text = "Enable Custom Dynamic Columns",

                Location = new Point(20, 86),

                Size = new Size(205, 22),

                Checked = true

            };

            _chkDlShowCustomColumns.CheckedChanged += (_, _) =>

            {

                _isDirty = true;

                bool en = _chkDlShowCustomColumns.Checked;

                _txtDlCustomColumns.Enabled = en;

                _chkListCustomColumns.Enabled = en;

                _btnCustomColsShowAll.Enabled = en;

                _btnCustomColsHideAll.Enabled = en;

            };



            var lblPrompt = new LabelControl

            {

                Text = "Format: ColName:Caption:Format:Width:Visible  (e.g. SENSOR_1:Temp 1 (°C):0.0:1.10:true)",

                Location = new Point(230, 88),

                Size = new Size(740, 20),

                AutoSizeMode = LabelAutoSizeMode.None,

                ForeColor = Color.DimGray

            };



            _txtDlCustomColumns = new TextEdit

            {

                Location = new Point(20, 112),

                Size = new Size(950, 24),

                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right

            };

            _txtDlCustomColumns.Properties.NullValuePrompt = "e.g. SENSOR_1:Temp 1 (°C):0.0:1.10:true, SENSOR_2:Pressure (bar):0.00:1.10:false";

            _txtDlCustomColumns.Properties.ShowNullValuePromptWhenFocused = true;

            _txtDlCustomColumns.EditValueChanged += (_, _) =>

            {

                _isDirty = true;

                RefreshCustomColumnsCheckList();

            };



            var lblVisibility = new LabelControl

            {

                Text = "Custom Column Visibility (Checked = Visible in Report, Unchecked = Invisible):",

                Location = new Point(20, 144),

                AutoSizeMode = LabelAutoSizeMode.None,

                Size = new Size(500, 20),

                Font = new Font(Font, FontStyle.Bold)

            };



            _btnCustomColsShowAll = new SimpleButton

            {

                Text = "Visible All",

                Location = new Point(770, 140),

                Size = new Size(95, 24),

                Anchor = AnchorStyles.Top | AnchorStyles.Right

            };

            _btnCustomColsShowAll.Click += (_, _) => OnCustomColsShowAllClicked();



            _btnCustomColsHideAll = new SimpleButton

            {

                Text = "Invisible All",

                Location = new Point(875, 140),

                Size = new Size(95, 24),

                Anchor = AnchorStyles.Top | AnchorStyles.Right

            };

            _btnCustomColsHideAll.Click += (_, _) => OnCustomColsHideAllClicked();



            _chkListCustomColumns = new CheckedListBoxControl

            {

                Location = new Point(20, 168),

                Size = new Size(950, 95),

                CheckOnClick = true,

                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right

            };

            _chkListCustomColumns.ItemCheck += OnCustomColItemCheck;



            grpDl.Controls.Add(_chkDlShowCustomColumns);

            grpDl.Controls.Add(lblPrompt);

            grpDl.Controls.Add(_txtDlCustomColumns);

            grpDl.Controls.Add(lblVisibility);

            grpDl.Controls.Add(_btnCustomColsShowAll);

            grpDl.Controls.Add(_btnCustomColsHideAll);

            grpDl.Controls.Add(_chkListCustomColumns);

            grpDl.Controls.Add(new LabelControl { Text = "Water Inlet Caption:", Location = new Point(20, 276) });
            _txtDlWaterInletCaption = new TextEdit { Location = new Point(145, 272), Size = new Size(155, 24) };
            _txtDlWaterInletCaption.EditValueChanged += (_, _) => _isDirty = true;
            grpDl.Controls.Add(_txtDlWaterInletCaption);

            grpDl.Controls.Add(new LabelControl { Text = "Water Outlet Caption:", Location = new Point(315, 276) });
            _txtDlWaterOutletCaption = new TextEdit { Location = new Point(450, 272), Size = new Size(155, 24) };
            _txtDlWaterOutletCaption.EditValueChanged += (_, _) => _isDirty = true;
            grpDl.Controls.Add(_txtDlWaterOutletCaption);

            grpDl.Controls.Add(new LabelControl { Text = "Vacuum Caption:", Location = new Point(620, 276) });
            _txtDlVacuumCaption = new TextEdit { Location = new Point(730, 272), Size = new Size(175, 24) };
            _txtDlVacuumCaption.EditValueChanged += (_, _) => _isDirty = true;
            grpDl.Controls.Add(_txtDlVacuumCaption);

            grpDl.Controls.Add(new LabelControl { Text = "Amp Fmt:", Location = new Point(20, 308) });
            _txtDlAmpFormat = new TextEdit { Location = new Point(80, 304), Size = new Size(55, 24) };
            _txtDlAmpFormat.EditValueChanged += (_, _) => _isDirty = true;
            grpDl.Controls.Add(_txtDlAmpFormat);

            grpDl.Controls.Add(new LabelControl { Text = "RPM Fmt:", Location = new Point(145, 308) });
            _txtDlRpmFormat = new TextEdit { Location = new Point(205, 304), Size = new Size(55, 24) };
            _txtDlRpmFormat.EditValueChanged += (_, _) => _isDirty = true;
            grpDl.Controls.Add(_txtDlRpmFormat);

            grpDl.Controls.Add(new LabelControl { Text = "Force Fmt:", Location = new Point(270, 308) });
            _txtDlRollForceFormat = new TextEdit { Location = new Point(335, 304), Size = new Size(55, 24) };
            _txtDlRollForceFormat.EditValueChanged += (_, _) => _isDirty = true;
            grpDl.Controls.Add(_txtDlRollForceFormat);

            grpDl.Controls.Add(new LabelControl { Text = "Gap Fmt:", Location = new Point(400, 308) });
            _txtDlRollGapFormat = new TextEdit { Location = new Point(458, 304), Size = new Size(55, 24) };
            _txtDlRollGapFormat.EditValueChanged += (_, _) => _isDirty = true;
            grpDl.Controls.Add(_txtDlRollGapFormat);

            grpDl.Controls.Add(new LabelControl { Text = "Water In Fmt:", Location = new Point(523, 308) });
            _txtDlWaterInletFormat = new TextEdit { Location = new Point(605, 304), Size = new Size(55, 24) };
            _txtDlWaterInletFormat.EditValueChanged += (_, _) => _isDirty = true;
            grpDl.Controls.Add(_txtDlWaterInletFormat);

            grpDl.Controls.Add(new LabelControl { Text = "Water Out Fmt:", Location = new Point(670, 308) });
            _txtDlWaterOutletFormat = new TextEdit { Location = new Point(760, 304), Size = new Size(55, 24) };
            _txtDlWaterOutletFormat.EditValueChanged += (_, _) => _isDirty = true;
            grpDl.Controls.Add(_txtDlWaterOutletFormat);

            grpDl.Controls.Add(new LabelControl { Text = "Vac Fmt:", Location = new Point(825, 308) });
            _txtDlVacuumFormat = new TextEdit { Location = new Point(880, 304), Size = new Size(55, 24) };
            _txtDlVacuumFormat.EditValueChanged += (_, _) => _isDirty = true;
            grpDl.Controls.Add(_txtDlVacuumFormat);

            scroll.Controls.Add(grpDl);

            // Group 4b: Machine Drive Profile ([MachineProfile])
            var grpProfile = new GroupControl
            {
                Text = "Machine Drive Profile Override ([MachineProfile])",
                Location = new Point(14, 940),
                Size = new Size(990, 96),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            grpProfile.Controls.Add(new LabelControl { Text = "Drives (comma-separated):", Location = new Point(20, 32) });
            _txtProfileDrives = new TextEdit { Location = new Point(195, 28), Size = new Size(460, 24) };
            _txtProfileDrives.EditValueChanged += (_, _) => _isDirty = true;
            grpProfile.Controls.Add(_txtProfileDrives);

            _chkProfileRollForce = new CheckEdit { Text = "Show Roll Force", Location = new Point(20, 62), Size = new Size(135, 22) };
            _chkProfileRollGap = new CheckEdit { Text = "Show Roll Gap", Location = new Point(165, 62), Size = new Size(130, 22) };
            _chkProfileRollGapControl = new CheckEdit { Text = "Show Roll Gap Control", Location = new Point(305, 62), Size = new Size(175, 22) };
            _chkProfileLoadTrend = new CheckEdit { Text = "Show Load Trend", Location = new Point(490, 62), Size = new Size(145, 22) };
            _chkProfileSpeedTrend = new CheckEdit { Text = "Show Speed Trend", Location = new Point(645, 62), Size = new Size(155, 22) };
            foreach (var c in new[] { _chkProfileRollForce, _chkProfileRollGap, _chkProfileRollGapControl, _chkProfileLoadTrend, _chkProfileSpeedTrend })
            {
                c.EditValueChanged += (_, _) => _isDirty = true;
                grpProfile.Controls.Add(c);
            }
            scroll.Controls.Add(grpProfile);

            // Group 4c: Alarm Report Columns (Batch & Standalone) ([AlarmReport])
            var grpAlarmRpt = new GroupControl
            {
                Text = "Alarm Report Columns (Batch & Standalone) ([AlarmReport])",
                Location = new Point(14, 1046),
                Size = new Size(990, 72),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            _chkArShowSr = new CheckEdit { Text = "Sr", Location = new Point(20, 32), Size = new Size(55, 22) };
            _chkArShowDate = new CheckEdit { Text = "Date", Location = new Point(85, 32), Size = new Size(65, 22) };
            _chkArShowTime = new CheckEdit { Text = "Time", Location = new Point(160, 32), Size = new Size(65, 22) };
            _chkArShowType = new CheckEdit { Text = "Type", Location = new Point(235, 32), Size = new Size(65, 22) };
            _chkArShowSource = new CheckEdit { Text = "Source", Location = new Point(310, 32), Size = new Size(78, 22) };
            _chkArShowMessage = new CheckEdit { Text = "Event / Message", Location = new Point(398, 32), Size = new Size(130, 22) };
            _chkArShowDuration = new CheckEdit { Text = "Duration", Location = new Point(538, 32), Size = new Size(85, 22) };
            _chkArShowPriority = new CheckEdit { Text = "Priority", Location = new Point(633, 32), Size = new Size(78, 22) };
            _chkArShowUser = new CheckEdit { Text = "User", Location = new Point(721, 32), Size = new Size(68, 22) };
            _chkArShowStatus = new CheckEdit { Text = "Status", Location = new Point(799, 32), Size = new Size(78, 22) };
            foreach (var c in new[] { _chkArShowSr, _chkArShowDate, _chkArShowTime, _chkArShowType, _chkArShowSource, _chkArShowMessage, _chkArShowDuration, _chkArShowPriority, _chkArShowUser, _chkArShowStatus })
            {
                c.EditValueChanged += (_, _) => _isDirty = true;
                grpAlarmRpt.Controls.Add(c);
            }
            scroll.Controls.Add(grpAlarmRpt);



            // Group 5: Drive & Trend Tag Descriptions

            var grpDesc = new GroupControl

            {

                Text = "Drive & Trend Tag Descriptions ([TagDescriptions]) - Format: Tag = Friendly Description",

                Location = new Point(14, 1128),

                Size = new Size(990, 220),

                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right

            };

            _memoTagDescriptions = new MemoEdit { Dock = DockStyle.Fill, Font = new Font("Consolas", 9.5F) };

            _memoTagDescriptions.EditValueChanged += (_, _) => _isDirty = true;

            grpDesc.Controls.Add(_memoTagDescriptions);

            scroll.Controls.Add(grpDesc);



            page.Controls.Add(scroll);

        }

        private void BuildGridsTab(XtraTabPage page)
        {
            var scroll = new XtraScrollableControl { Dock = DockStyle.Fill };

            DataGridView CreateGrid(int yPos, int height)
            {
                var g = new DataGridView
                {
                    Location = new Point(14, yPos),
                    Size = new Size(960, height),
                    AllowUserToAddRows = false,
                    AllowUserToDeleteRows = false,
                    RowHeadersVisible = false,
                    AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                    Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
                };
                g.Columns.Add(new DataGridViewTextBoxColumn { Name = "Key", HeaderText = "INI Key", ReadOnly = true, FillWeight = 25 });
                g.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Visible", HeaderText = "Show", FillWeight = 15 });
                g.Columns.Add(new DataGridViewTextBoxColumn { Name = "Caption", HeaderText = "Caption", FillWeight = 40 });
                g.Columns.Add(new DataGridViewTextBoxColumn { Name = "Width", HeaderText = "Width", FillWeight = 20 });
                g.CellValueChanged += (_, _) => _isDirty = true;
                g.CurrentCellDirtyStateChanged += (_, _) =>
                {
                    if (g.IsCurrentCellDirty) g.CommitEdit(DataGridViewDataErrorContexts.Commit);
                };
                return g;
            }

            var grpBatchGrid = new GroupControl
            {
                Text = "Batch Browser Grid Columns ([BatchGrid])",
                Location = new Point(14, 12),
                Size = new Size(990, 320),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            _gridBatchCols = CreateGrid(28, 280);
            grpBatchGrid.Controls.Add(_gridBatchCols);
            scroll.Controls.Add(grpBatchGrid);

            var grpAlarmGrid = new GroupControl
            {
                Text = "Alarm Workspace Grid Columns ([AlarmGrid])",
                Location = new Point(14, 342),
                Size = new Size(990, 260),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            _gridAlarmCols = CreateGrid(28, 220);
            grpAlarmGrid.Controls.Add(_gridAlarmCols);
            scroll.Controls.Add(grpAlarmGrid);

            page.Controls.Add(scroll);
        }



        #region Dynamic Custom Columns Helper Methods

        private void RefreshCustomColumnsCheckList()

        {

            if (_isUpdatingCustomColsUi) return;

            _isUpdatingCustomColsUi = true;

            try

            {

                _chkListCustomColumns.Items.Clear();

                var text = _txtDlCustomColumns?.Text;

                if (string.IsNullOrWhiteSpace(text)) return;



                var entries = text.Split(new[] { ',', ';', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

                foreach (var entry in entries)

                {

                    var parts = entry.Trim().Split(':');

                    if (parts.Length == 0 || string.IsNullOrWhiteSpace(parts[0])) continue;



                    var item = new CustomColumnItem

                    {

                        Name = parts[0].Trim(),

                        Caption = parts.Length > 1 && !string.IsNullOrWhiteSpace(parts[1]) ? parts[1].Trim() : parts[0].Trim(),

                        Format = parts.Length > 2 && !string.IsNullOrWhiteSpace(parts[2]) ? parts[2].Trim() : "0.0",

                        Width = parts.Length > 3 && !string.IsNullOrWhiteSpace(parts[3]) ? parts[3].Trim() : "1.10",

                        Visible = true

                    };



                    if (parts.Length > 4 && !string.IsNullOrWhiteSpace(parts[4]))

                    {

                        var vStr = parts[4].Trim();

                        if (bool.TryParse(vStr, out var vBool))

                            item.Visible = vBool;

                        else if (vStr == "0" || vStr.Equals("no", StringComparison.OrdinalIgnoreCase) || vStr.Equals("false", StringComparison.OrdinalIgnoreCase))

                            item.Visible = false;

                    }



                    _chkListCustomColumns.Items.Add(item, item.Visible);

                }

            }

            finally

            {

                _isUpdatingCustomColsUi = false;

            }

        }



        private void OnCustomColItemCheck(object sender, DevExpress.XtraEditors.Controls.ItemCheckEventArgs e)

        {

            if (_isUpdatingCustomColsUi) return;

            _isUpdatingCustomColsUi = true;

            try

            {

                var parts = new List<string>();

                for (int i = 0; i < _chkListCustomColumns.ItemCount; i++)

                {

                    if (_chkListCustomColumns.GetItem(i) is CustomColumnItem item)

                    {

                        bool isChecked = (i == e.Index) ? (e.State == CheckState.Checked) : _chkListCustomColumns.GetItemChecked(i);

                        item.Visible = isChecked;

                        string vStr = item.Visible ? "true" : "false";

                        parts.Add($"{item.Name}:{item.Caption}:{item.Format}:{item.Width}:{vStr}");

                    }

                }

                _txtDlCustomColumns.Text = string.Join(", ", parts);

                _isDirty = true;

            }

            finally

            {

                _isUpdatingCustomColsUi = false;

            }

        }



        private void OnCustomColsShowAllClicked()

        {

            _isUpdatingCustomColsUi = true;

            try

            {

                for (int i = 0; i < _chkListCustomColumns.ItemCount; i++)

                    _chkListCustomColumns.SetItemChecked(i, true);

            }

            finally

            {

                _isUpdatingCustomColsUi = false;

            }

            UpdateCustomColumnsTextFromList();

        }



        private void OnCustomColsHideAllClicked()

        {

            _isUpdatingCustomColsUi = true;

            try

            {

                for (int i = 0; i < _chkListCustomColumns.ItemCount; i++)

                    _chkListCustomColumns.SetItemChecked(i, false);

            }

            finally

            {

                _isUpdatingCustomColsUi = false;

            }

            UpdateCustomColumnsTextFromList();

        }



        private void UpdateCustomColumnsTextFromList()

        {

            _isUpdatingCustomColsUi = true;

            try

            {

                var parts = new List<string>();

                for (int i = 0; i < _chkListCustomColumns.ItemCount; i++)

                {

                    if (_chkListCustomColumns.GetItem(i) is CustomColumnItem item)

                    {

                        item.Visible = _chkListCustomColumns.GetItemChecked(i);

                        string vStr = item.Visible ? "true" : "false";

                        parts.Add($"{item.Name}:{item.Caption}:{item.Format}:{item.Width}:{vStr}");

                    }

                }

                _txtDlCustomColumns.Text = string.Join(", ", parts);

                _isDirty = true;

            }

            finally

            {

                _isUpdatingCustomColsUi = false;

            }

        }

        #endregion



        #region Dynamic Trend Charts Helper Methods

        private void RefreshChartListBox(int selectIndex = 0)

        {

            _isUpdatingChartUi = true;

            try

            {

                _lstTrendCharts.Items.Clear();

                for (int i = 0; i < _dynamicTrendCharts.Count; i++)

                {

                    var c = _dynamicTrendCharts[i];

                    string tagSummary = c.Tags.Count > 0 ? string.Join(", ", c.Tags) : "(No tags)";

                    string src = string.IsNullOrWhiteSpace(c.Source) || c.Source.Equals("Auto", StringComparison.OrdinalIgnoreCase) ? "" : $" [{c.Source}]";

                    _lstTrendCharts.Items.Add($"Page {i + 1}: {c.Title}{src} [{tagSummary}]");

                }



                if (_dynamicTrendCharts.Count > 0)

                {

                    int idx = Math.Max(0, Math.Min(selectIndex, _dynamicTrendCharts.Count - 1));

                    _lstTrendCharts.SelectedIndex = idx;

                    _currentChartIndex = idx;

                    LoadChartIntoInputs(_dynamicTrendCharts[idx]);

                    SetChartDetailsEnabled(true);

                }

                else

                {

                    _currentChartIndex = -1;

                    ClearChartInputs();

                    SetChartDetailsEnabled(false);

                }

            }

            finally

            {

                _isUpdatingChartUi = false;

            }

        }



        private void SetChartDetailsEnabled(bool enabled)

        {

            _txtChartTitle.Enabled = enabled;

            _comboChartSource.Enabled = enabled;

            _btnInsertDataLogColumns.Enabled = enabled;

            _txtChartTags.Enabled = enabled;

            _btnBrowseChartTags.Enabled = enabled;

            _txtChartYAxis.Enabled = enabled;

            _spinChartHeight.Enabled = enabled;

            _chkChartPageBreak.Enabled = enabled;

            _btnRemoveChart.Enabled = enabled;

        }



        private void ClearChartInputs()

        {

            _txtChartTitle.Text = "";

            _comboChartSource.Text = "Auto";

            _txtChartTags.Text = "";

            _txtChartYAxis.Text = "";

            _spinChartHeight.Value = 450;

            _chkChartPageBreak.Checked = true;

        }



        private void LoadChartIntoInputs(Data.TrendChartDefinition c)

        {

            _txtChartTitle.Text = c.Title;

            _comboChartSource.Text = string.IsNullOrWhiteSpace(c.Source) ? "Auto" : c.Source;

            _txtChartTags.Text = string.Join(", ", c.Tags);

            _txtChartYAxis.Text = c.YAxisTitle;

            _spinChartHeight.Value = (decimal)(c.Height <= 0 ? 450f : c.Height);

            _chkChartPageBreak.Checked = c.PageBreakBefore;

        }



        private void SaveActiveChartFromInputs()

        {

            if (_currentChartIndex >= 0 && _currentChartIndex < _dynamicTrendCharts.Count)

            {

                var c = _dynamicTrendCharts[_currentChartIndex];

                c.Title = _txtChartTitle.Text.Trim();

                c.Source = string.IsNullOrWhiteSpace(_comboChartSource.Text) ? "Auto" : _comboChartSource.Text.Trim();

                c.Tags = _txtChartTags.Text

                    .Split(new[] { ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries)

                    .Select(t => t.Trim())

                    .Where(t => !string.IsNullOrWhiteSpace(t))

                    .ToList();

                c.YAxisTitle = _txtChartYAxis.Text.Trim();

                c.Height = (float)_spinChartHeight.Value;

                c.PageBreakBefore = _chkChartPageBreak.Checked;

            }

        }



        private void OnChartListSelectionChanged()

        {

            if (_isUpdatingChartUi) return;

            SaveActiveChartFromInputs();



            int newIdx = _lstTrendCharts.SelectedIndex;

            if (newIdx >= 0 && newIdx < _dynamicTrendCharts.Count)

            {

                _currentChartIndex = newIdx;

                _isUpdatingChartUi = true;

                try

                {

                    LoadChartIntoInputs(_dynamicTrendCharts[newIdx]);

                    SetChartDetailsEnabled(true);

                }

                finally

                {

                    _isUpdatingChartUi = false;

                }

            }

        }



        private void OnChartInputEdited()

        {

            if (_isUpdatingChartUi) return;

            _isDirty = true;

            SaveActiveChartFromInputs();



            if (_currentChartIndex >= 0 && _currentChartIndex < _dynamicTrendCharts.Count && _currentChartIndex < _lstTrendCharts.Items.Count)

            {

                var c = _dynamicTrendCharts[_currentChartIndex];

                string tagSummary = c.Tags.Count > 0 ? string.Join(", ", c.Tags) : "(No tags)";

                string src = string.IsNullOrWhiteSpace(c.Source) || c.Source.Equals("Auto", StringComparison.OrdinalIgnoreCase) ? "" : $" [{c.Source}]";

                _lstTrendCharts.Items[_currentChartIndex] = $"Page {_currentChartIndex + 1}: {c.Title}{src} [{tagSummary}]";

            }

        }



        private void OnAddChartClicked()

        {

            SaveActiveChartFromInputs();

            int newNum = _dynamicTrendCharts.Count + 1;

            string defaultSrc = !string.IsNullOrWhiteSpace(_comboTrendDataSource?.Text) ? _comboTrendDataSource.Text.Trim() : "Auto";

            var newChart = new Data.TrendChartDefinition

            {

                Title = $"Dynamic Trend Chart {newNum}",

                Source = defaultSrc,

                Tags = defaultSrc.Equals("DataLog", StringComparison.OrdinalIgnoreCase)

                    ? new List<string> { "ROLLS_FORCE", "ROLLS_GAP" }

                    : new List<string> { "1", "3" },

                YAxisTitle = "Process Values",

                Height = 450f,

                PageBreakBefore = true

            };

            _dynamicTrendCharts.Add(newChart);

            _isDirty = true;

            RefreshChartListBox(_dynamicTrendCharts.Count - 1);

        }



        private void OnRemoveChartClicked()

        {

            if (_currentChartIndex >= 0 && _currentChartIndex < _dynamicTrendCharts.Count)

            {

                _dynamicTrendCharts.RemoveAt(_currentChartIndex);

                _isDirty = true;

                int nextIdx = Math.Min(_currentChartIndex, _dynamicTrendCharts.Count - 1);

                RefreshChartListBox(nextIdx);

            }

        }



        private void OnLoadSampleChartsClicked()

        {

            _dynamicTrendCharts.Clear();



            _dynamicTrendCharts.Add(new Data.TrendChartDefinition

            {

                Title = "WinCC Process Archive - Flow & Level Trends (Page 1)",

                Source = "WinCcArchive",

                Tags = new List<string> { "1", "3" },

                YAxisTitle = "Process Values",

                Height = 450f,

                PageBreakBefore = true

            });



            _dynamicTrendCharts.Add(new Data.TrendChartDefinition

            {

                Title = "WinCC Process Archive - Temperature & Pressure Trends (Page 2)",

                Source = "WinCcArchive",

                Tags = new List<string> { "2", "4" },

                YAxisTitle = "Process Values",

                Height = 450f,

                PageBreakBefore = true

            });



            _comboTrendDataSource.Text = "WinCcArchive";

            _isDirty = true;

            RefreshChartListBox(0);

        }



        private void OnLoadDataLogSampleChartsClicked()

        {

            _dynamicTrendCharts.Clear();



            _dynamicTrendCharts.Add(new Data.TrendChartDefinition

            {

                Title = "MOTOR LOAD TRENDS (Page 1)",

                Source = "DataLog",

                Tags = new List<string> { "HFS_CURRENT", "VFS_CURRENT", "ROLLS_CURRENT", "MILL_CURENT" },

                YAxisTitle = "Current (A)",

                Height = 450f,

                PageBreakBefore = true

            });



            _dynamicTrendCharts.Add(new Data.TrendChartDefinition

            {

                Title = "DRIVE SPEED TRENDS (Page 2)",

                Source = "DataLog",

                Tags = new List<string> { "HFS_SPEED", "VFS_SPEED", "ROLLS_SPEED", "MILL_SPEED" },

                YAxisTitle = "Speed (RPM)",

                Height = 450f,

                PageBreakBefore = true

            });



            _dynamicTrendCharts.Add(new Data.TrendChartDefinition

            {

                Title = "ROLL GAP & FORCE TRENDS (Page 3)",

                Source = "DataLog",

                Tags = new List<string> { "ROLLS_FORCE", "ROLLS_GAP" },

                YAxisTitle = "Force / Gap",

                Height = 450f,

                PageBreakBefore = true

            });



            _comboTrendDataSource.Text = "DataLog";

            _isDirty = true;

            RefreshChartListBox(0);

        }



        private void OnInsertDataLogColumnsClicked()

        {

            var menu = new ContextMenuStrip();



            var itemCurrents = new ToolStripMenuItem("Motor Currents (HFS_CURRENT, VFS_CURRENT, ROLLS_CURRENT, MILL_CURENT)", null, (_, _) =>

            {

                AppendOrSetTags("HFS_CURRENT, VFS_CURRENT, ROLLS_CURRENT, MILL_CURENT");

                if (string.IsNullOrWhiteSpace(_txtChartYAxis.Text)) _txtChartYAxis.Text = "Current (A)";

            });



            var itemSpeeds = new ToolStripMenuItem("Motor Speeds (HFS_SPEED, VFS_SPEED, ROLLS_SPEED, MILL_SPEED)", null, (_, _) =>

            {

                AppendOrSetTags("HFS_SPEED, VFS_SPEED, ROLLS_SPEED, MILL_SPEED");

                if (string.IsNullOrWhiteSpace(_txtChartYAxis.Text)) _txtChartYAxis.Text = "Speed (RPM)";

            });



            var itemRoll = new ToolStripMenuItem("Roll Compactor (ROLLS_FORCE, ROLLS_GAP)", null, (_, _) =>

            {

                AppendOrSetTags("ROLLS_FORCE, ROLLS_GAP");

                if (string.IsNullOrWhiteSpace(_txtChartYAxis.Text)) _txtChartYAxis.Text = "Force / Gap";

            });



            var itemAux = new ToolStripMenuItem("Auxiliary & Utilities (WATER_INLET, WATER_OUTLET, VACUUM_DE_AERATION)", null, (_, _) =>

            {

                AppendOrSetTags("WATER_INLET, WATER_OUTLET, VACUUM_DE_AERATION");

                if (string.IsNullOrWhiteSpace(_txtChartYAxis.Text)) _txtChartYAxis.Text = "Process Values";

            });



            menu.Items.Add(new ToolStripLabel("── Common Compactor Presets ──") { ForeColor = Color.Navy, Font = new Font(Font, FontStyle.Bold) });

            menu.Items.Add(itemCurrents);

            menu.Items.Add(itemSpeeds);

            menu.Items.Add(itemRoll);

            menu.Items.Add(itemAux);

            menu.Items.Add(new ToolStripSeparator());



            menu.Items.Add(new ToolStripLabel("── Individual Columns ──") { ForeColor = Color.Gray, Font = new Font(Font, FontStyle.Italic) });

            var columns = new[]

            {

                "ROLLS_FORCE", "ROLLS_GAP", "ROLLS_CURRENT", "ROLLS_SPEED",

                "HFS_CURRENT", "HFS_SPEED", "VFS_CURRENT", "VFS_SPEED",

                "IFS_CURRENT", "IFS_SPEED", "SB_CURRENT", "SB_SPEED",

                "MILL_CURENT", "MILL_SPEED",

                "WATER_INLET", "WATER_OUTLET", "VACUUM_DE_AERATION"

            };



            foreach (var col in columns)

            {

                var colItem = new ToolStripMenuItem(col, null, (s, _) =>

                {

                    AppendOrSetTags(((ToolStripMenuItem)s!).Text);

                });

                menu.Items.Add(colItem);

            }



            // Append any user-defined custom columns from the DataLog tab

            var customCols = _txtDlCustomColumns?.Text?.Split(',')

                .Select(c => c.Trim())

                .Where(c => !string.IsNullOrEmpty(c))

                .Select(c => c.Split(':')[0].Trim())

                .Where(c => !string.IsNullOrEmpty(c))

                .ToList();

            if (customCols != null && customCols.Count > 0)

            {

                menu.Items.Add(new ToolStripSeparator());

                menu.Items.Add(new ToolStripLabel("── Dynamic Custom Columns ──") { ForeColor = Color.DarkGreen, Font = new Font(Font, FontStyle.Italic) });

                foreach (var cc in customCols)

                {

                    var ccItem = new ToolStripMenuItem(cc, null, (s, _) =>

                    {

                        AppendOrSetTags(((ToolStripMenuItem)s!).Text);

                    });

                    menu.Items.Add(ccItem);

                }

            }



            menu.Show(_btnInsertDataLogColumns, new Point(0, _btnInsertDataLogColumns.Height));

        }



        private void AppendOrSetTags(string tagsToAdd)

        {

            var existing = _txtChartTags.Text.Trim();

            if (string.IsNullOrWhiteSpace(existing))

            {

                _txtChartTags.Text = tagsToAdd;

            }

            else

            {

                var list = existing.Split(new[] { ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries)

                                   .Select(t => t.Trim())

                                   .Where(t => !string.IsNullOrWhiteSpace(t))

                                   .ToList();



                var toAdd = tagsToAdd.Split(new[] { ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries)

                                     .Select(t => t.Trim())

                                     .Where(t => !string.IsNullOrWhiteSpace(t));



                foreach (var t in toAdd)

                {

                    if (!list.Contains(t, StringComparer.OrdinalIgnoreCase))

                        list.Add(t);

                }

                _txtChartTags.Text = string.Join(", ", list);

            }

            _comboChartSource.Text = "DataLog";

            OnChartInputEdited();

        }



        private void OnBrowseChartTagsClicked()

        {

            try

            {

                string conn = !string.IsNullOrWhiteSpace(_txtWinCcArchiveConn.Text)

                    ? _txtWinCcArchiveConn.Text.Trim()

                    : _txtCcsConn.Text.Trim();



                using (var dlg = new WinCcArchiveTagSelectorForm(conn, _txtChartTags.Text.Trim()))

                {

                    if (dlg.ShowDialog(this) == DialogResult.OK)

                    {

                        var picked = dlg.SelectedTagIds;

                        if (!string.IsNullOrWhiteSpace(picked))

                        {

                            _txtChartTags.Text = picked;

                            _comboChartSource.Text = "WinCcArchive";

                            foreach (var kv in dlg.DiscoveredValueIdToName)

                            {

                                _discoveredWinCcTags[kv.Key] = kv.Value;

                            }

                            OnChartInputEdited();

                        }

                    }

                }

            }

            catch (Exception ex)

            {

                XtraMessageBox.Show(this, "Failed to browse tags: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);

            }

        }

        #endregion



        private void BuildWinCcArchiveTab(XtraTabPage page)

        {

            var scroll = new XtraScrollableControl { Dock = DockStyle.Fill };



            // Group 1: Siemens WinCC Process Archive Settings

            var grpWinCcSettings = new GroupControl

            {

                Text = "Siemens WinCC Process Archive Configuration ([WinCcArchive])",

                Location = new Point(14, 12),

                Size = new Size(990, 115),

                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right

            };



            grpWinCcSettings.Controls.Add(new LabelControl { Text = "Trend Source Mode:", Location = new Point(15, 32) });

            _comboTrendSourceMode = new ComboBoxEdit { Location = new Point(150, 29), Size = new Size(160, 24) };

            _comboTrendSourceMode.Properties.Items.AddRange(new[] { "Sql", "WinCcArchive" });

            _comboTrendSourceMode.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;

            _comboTrendSourceMode.SelectedIndexChanged += (_, _) => _isDirty = true;

            grpWinCcSettings.Controls.Add(_comboTrendSourceMode);



            grpWinCcSettings.Controls.Add(new LabelControl { Text = "Linked Server Name:", Location = new Point(330, 32) });

            _txtWinCcLinkedServer = new TextEdit { Location = new Point(460, 29), Size = new Size(180, 24) };

            _txtWinCcLinkedServer.EditValueChanged += (_, _) => _isDirty = true;

            grpWinCcSettings.Controls.Add(_txtWinCcLinkedServer);



            grpWinCcSettings.Controls.Add(new LabelControl { Text = "Interval (sec):", Location = new Point(660, 32) });

            _spinWinCcInterval = new SpinEdit { Location = new Point(745, 29), Size = new Size(75, 24) };

            _spinWinCcInterval.Properties.MinValue = 1;

            _spinWinCcInterval.Properties.MaxValue = 86400;

            _spinWinCcInterval.Properties.IsFloatValue = false;

            _spinWinCcInterval.EditValueChanged += (_, _) =>

            {

                _isDirty = true;

                if (string.IsNullOrWhiteSpace(_txtWinCcTimestep.Text) || _txtWinCcTimestep.Text.StartsWith("TIMESTEP="))

                {

                    _txtWinCcTimestep.Text = $"TIMESTEP={_spinWinCcInterval.Value},2";

                }

            };

            grpWinCcSettings.Controls.Add(_spinWinCcInterval);



            grpWinCcSettings.Controls.Add(new LabelControl { Text = "Agg Mode:", Location = new Point(840, 32) });

            _spinWinCcAggMode = new SpinEdit { Location = new Point(910, 29), Size = new Size(60, 24) };

            _spinWinCcAggMode.Properties.MinValue = 0;

            _spinWinCcAggMode.Properties.MaxValue = 10;

            _spinWinCcAggMode.Properties.IsFloatValue = false;

            _spinWinCcAggMode.EditValueChanged += (_, _) => _isDirty = true;

            grpWinCcSettings.Controls.Add(_spinWinCcAggMode);



            grpWinCcSettings.Controls.Add(new LabelControl { Text = "Runtime DB ConnStr:", Location = new Point(15, 72) });

            _txtWinCcArchiveConn = new TextEdit { Location = new Point(150, 69), Size = new Size(500, 24) };

            _txtWinCcArchiveConn.EditValueChanged += (_, _) => _isDirty = true;

            grpWinCcSettings.Controls.Add(_txtWinCcArchiveConn);



            grpWinCcSettings.Controls.Add(new LabelControl { Text = "Timestep Clause:", Location = new Point(670, 72) });

            _txtWinCcTimestep = new TextEdit { Location = new Point(775, 69), Size = new Size(195, 24) };

            _txtWinCcTimestep.EditValueChanged += (_, _) => _isDirty = true;

            grpWinCcSettings.Controls.Add(_txtWinCcTimestep);



            scroll.Controls.Add(grpWinCcSettings);



            // Group 2: Process Archive Tag Selection (CCS Unified Tag List)

            var grpProcessTags = new GroupControl

            {

                Text = "Process Archive Tag Configuration ([WinCcArchive] TagIDs)",

                Location = new Point(14, 137),

                Size = new Size(980, 115)

            };



            var lblRecipeValIds = new LabelControl

            {

                Text = "Process Archive Tag ValueIDs from dbo.Archive (semicolon-separated, e.g. 1;3;4;5):",

                Location = new Point(15, 32),

                Font = new Font("Segoe UI", 9F, FontStyle.Bold)

            };

            grpProcessTags.Controls.Add(lblRecipeValIds);



            grpProcessTags.Controls.Add(new LabelControl { Text = "Archive Tag IDs:", Location = new Point(15, 68) });

            _txtWinCcTagIds = new TextEdit

            {

                Location = new Point(130, 65),

                Size = new Size(520, 28)

            };

            _txtWinCcTagIds.Properties.NullValuePrompt = "e.g. 1;2;3;4 (Click 'Browse && Select Tags' to pick from database)";

            _txtWinCcTagIds.Properties.ShowNullValuePromptWhenFocused = true;

            _txtWinCcTagIds.EditValueChanged += (_, _) => _isDirty = true;

            grpProcessTags.Controls.Add(_txtWinCcTagIds);



            _btnBrowseWinCcTags = new SimpleButton

            {

                Text = "Browse && Select Tags from dbo.Archive...",

                Location = new Point(665, 64),

                Size = new Size(300, 30),

                Appearance = { Font = new Font("Segoe UI", 9F, FontStyle.Bold) }

            };

            _btnBrowseWinCcTags.Click += (_, _) => BrowseWinCcArchiveTags();

            grpProcessTags.Controls.Add(_btnBrowseWinCcTags);



            scroll.Controls.Add(grpProcessTags);



            // Group 3: Live Data Fetch Verification

            var grpVerification = new GroupControl

            {

                Text = "Live Data Fetch Verification (WinCC dbo.CC_SP_ReadTags Execution)",

                Location = new Point(14, 262),

                Size = new Size(980, 150)

            };



            grpVerification.Controls.Add(new LabelControl { Text = "Test From (Local):", Location = new Point(15, 33) });

            _dtWinCcTestFrom = new DateEdit { Location = new Point(125, 30), Size = new Size(180, 24) };

            ConfigureDateEdit(_dtWinCcTestFrom);

            _dtWinCcTestFrom.EditValueChanged += (_, _) => _isDirty = true;

            grpVerification.Controls.Add(_dtWinCcTestFrom);



            grpVerification.Controls.Add(new LabelControl { Text = "Test To (Local):", Location = new Point(325, 33) });

            _dtWinCcTestTo = new DateEdit { Location = new Point(415, 30), Size = new Size(180, 24) };

            ConfigureDateEdit(_dtWinCcTestTo);

            _dtWinCcTestTo.EditValueChanged += (_, _) => _isDirty = true;

            grpVerification.Controls.Add(_dtWinCcTestTo);



            _btnTestWinCcFetch = new SimpleButton

            {

                Text = "Test Fetch Selected Data from DB...",

                Location = new Point(665, 27),

                Size = new Size(300, 30),

                Appearance = { Font = new Font("Segoe UI", 9F, FontStyle.Bold) }

            };

            _btnTestWinCcFetch.Click += async (_, _) => await TestWinCcDataFetchAsync();

            grpVerification.Controls.Add(_btnTestWinCcFetch);



            _lblTestWinCcStatus = new LabelControl

            {

                Text = "Click 'Test Fetch Selected Data from DB' to run dbo.CC_SP_ReadTags with the configured time range and preview live points.",

                Location = new Point(15, 75),

                Size = new Size(950, 18),

                Font = new Font("Segoe UI", 8.5F, FontStyle.Italic)

            };

            _lblTestWinCcStatus.Appearance.ForeColor = ColorTranslator.FromHtml("#475569");

            grpVerification.Controls.Add(_lblTestWinCcStatus);



            var lblWinCcHint = new LabelControl

            {

                Text = "Note: If Mode = WinCcArchive, trends are read via stored proc dbo.CC_SP_ReadTags with linked server LnkRtDb_WinCCOLEDB. If Mode = Sql, trends are read from standard dbo.TagHistory using [Queries] Trends.",

                Location = new Point(15, 105),

                Size = new Size(950, 35),

                Font = new Font("Segoe UI", 8F, FontStyle.Italic)

            };

            lblWinCcHint.Appearance.ForeColor = ColorTranslator.FromHtml("#64748b");

            grpVerification.Controls.Add(lblWinCcHint);



            scroll.Controls.Add(grpVerification);



            page.Controls.Add(scroll);

        }



        private void BuildQueriesTab(XtraTabPage page)

        {

            var scroll = new XtraScrollableControl { Dock = DockStyle.Fill };



            var grpNotice = new GroupControl

            {

                Text = "SQL Query Overrides ([Queries]) — Runtime parameters: @BatchId, @LotNo, @OffsetMinutes",

                Location = new Point(14, 12),

                Size = new Size(990, 55),

                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right

            };

            grpNotice.Controls.Add(new LabelControl

            {

                Text = "Override the SQL queries executed by Maximus.Reporting.BlenderWinCC without rebuilding code.",

                Location = new Point(15, 26),

                Font = new Font("Segoe UI", 9F, FontStyle.Italic)

            });

            scroll.Controls.Add(grpNotice);



            int y = 75;

            void AddQueryBox(string title, ref MemoEdit memo)

            {

                var grp = new GroupControl

                {

                    Text = title,

                    Location = new Point(14, y),

                    Size = new Size(990, 110),

                    Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right

                };

                memo = new MemoEdit { Dock = DockStyle.Fill, Font = new Font("Consolas", 9F) };

                memo.EditValueChanged += (_, _) => _isDirty = true;

                grp.Controls.Add(memo);

                scroll.Controls.Add(grp);

                y += 118;

            }



            AddQueryBox("Batch List Query ([Queries] BatchList)", ref _memoQueryBatchList);

            AddQueryBox("Batch Header Query ([Queries] BatchHeader)", ref _memoQueryBatchHeader);

            AddQueryBox("Data Log Query ([Queries] DataLog)", ref _memoQueryDataLog);

            AddQueryBox("Recipe Parameters Query ([Queries] RecipeParameters)", ref _memoQueryRecipeParams);

            AddQueryBox("Blender Stages Query ([Queries] BlenderStages)", ref _memoQueryBlenderStages);

            AddQueryBox("CCS Alarms Query ([Queries] CcsAlarms)", ref _memoQueryCcsAlarms);

            AddQueryBox("Trends Query ([Queries] Trends)", ref _memoQueryTrends);

            AddQueryBox("Audit Trail Query ([Queries] Audit)", ref _memoQueryAudit);

            AddQueryBox("WinCC Alarms Query ([Queries] WinCcAlarms)", ref _memoQueryWinCcAlarms);

            AddQueryBox("Reason For Change Query ([Queries] ReasonForChange)", ref _memoQueryReason);



            page.Controls.Add(scroll);

        }



        private void BuildRawIniTab(XtraTabPage page)

        {

            _memoRawIni = new MemoEdit

            {

                Dock = DockStyle.Fill,

                Font = new Font("Consolas", 10F, FontStyle.Regular)

            };

            _memoRawIni.Properties.WordWrap = false;

            _memoRawIni.Properties.ScrollBars = ScrollBars.Both;

            _memoRawIni.EditValueChanged += (_, _) => _isDirty = true;

            page.Controls.Add(_memoRawIni);

        }



        private void TabControl_SelectedPageChanging(object? sender, TabPageChangingEventArgs e)

        {

            if (e.PrevPage?.Text == "Raw INI")

            {

                _rawTabActive = false;

            }

            else if (e.Page?.Text == "Raw INI")

            {

                _rawTabActive = true;

                _memoRawIni.Text = GenerateUpdatedIniText(File.Exists(CurrentIniPath) ? File.ReadAllText(CurrentIniPath) : "");

            }

        }



        private void LoadFromIni()

        {

            if (!File.Exists(CurrentIniPath))

            {

                _lblStatus.Text = "INI file not found. Ready to create new configuration.";

                return;

            }



            try

            {

                var doc = new Configuration.IniFile(CurrentIniPath);



                // Tab 1: Database Connections

                _txtCcsProvider.Text = doc.Get("CCS", "Provider", "SqlServer");

                _txtCcsMachine.Text = doc.Get("CCS", "Machine", "CCS720");

                _txtCcsConn.Text = doc.Get("CCS", "ConnectionString", "");

                _spinCcsTimeout.Value = doc.GetInt("CCS", "CommandTimeoutSeconds", 60);

                _spinCcsAlarmOffset.Value = doc.GetInt("CCS", "AlarmOffsetMinutes", -330);

                _spinCcsTrendOffset.Value = doc.GetInt("CCS", "TrendOffsetMinutes", -330);

                _spinCcsMaxParamId.Value = doc.GetInt("CCS", "MaxRecipeParameterId", 100);

                _spinCcsMaxTrendRows.Value = doc.GetInt("CCS", "MaxTrendRows", 5000);

                _spinCcsMaxTrendSeries.Value = doc.GetInt("CCS", "MaxTrendSeries", 12);



                _chkAuditEnabled.Checked = doc.GetBool("Audit", "Enabled", true);

                _txtAuditProvider.Text = doc.Get("Audit", "Provider", "SqlServer");

                _txtAuditConn.Text = doc.Get("Audit", "ConnectionString", "");

                _spinAuditOffset.Value = doc.GetInt("Audit", "UtcOffsetMinutes", -330);



                _chkAlarmEnabled.Checked = doc.GetBool("Alarm", "Enabled", true);

                _txtAlarmProvider.Text = doc.Get("Alarm", "Provider", "SqlServer");

                _txtAlarmTable.Text = doc.Get("Alarm", "AlarmTable", "MsArcLong");

                _txtAlarmConn.Text = doc.Get("Alarm", "ConnectionString", "");

                _txtAlarmPattern.Text = doc.Get("Alarm", "DatabasePattern", "CCS320_CCS320_ALG%");

                _spinAlarmOffset.Value = doc.GetInt("Alarm", "UtcOffsetMinutes", -330);



                // Tab 2: Machine Details

                _txtMachine.Text = doc.Get("Report", "Machine", "CCS720");

                _txtSiteName.Text = doc.Get("Report", "SiteName", "Granules India Limited");

                _txtSerialNumber.Text = doc.Get("Report", "SerialNumber", "CCS720-0101");

                _txtEquipmentId.Text = doc.Get("Report", "EquipmentId") ?? doc.Get("Report", "Equipment_Id") ?? "GMB/MF/320";

                _txtModelCaption.Text = doc.Get("Report", "ModelCaption", "Machine Model");

                _txtCompanyName.Text = doc.Get("Report", "CompanyName", "Granules India Limited");

                _txtSystemName.Text = doc.Get("Report", "SystemName", "Maximus Data Service");

                _txtEquipmentName.Text = doc.Get("Report", "EquipmentName") ?? doc.Get("Report", "Equipment") ?? "Roller Compactor";

                _txtFooterText.Text = doc.Get("Report", "FooterText", "A Unit of IDEX Corporation");

                var blendFmt = doc.Get("Report", "BlenderReportFormat", doc.Get("Report", "ReportFormat", "ProductionReport"));
                _comboBlenderReportFormat.SelectedItem = blendFmt;
                if (_comboBlenderReportFormat.SelectedIndex < 0) _comboBlenderReportFormat.Text = blendFmt;

                _txtReportTitle.Text = doc.Get("Report", "ReportTitle", "");

                _txtProductCode.Text = doc.Get("Report", "ProductCode", "");

                _txtPrintIntervalMin.Text = doc.Get("Report", "PrintIntervalMin", "1");

                _txtLogoPath.Text = doc.Get("Report", "LogoPath", "");

                _txtCustomerLogoPath.Text = doc.Get("Report", "CustomerLogoPath", doc.Get("Report", "SecondaryLogoPath", ""));

                _txtLeftLogoPath.Text = doc.Get("Report", "LeftLogoPath", "");

                _txtRightLogoPath.Text = doc.Get("Report", "RightLogoPath", "");



                // Tab 3: Layout

                _chkPrintCoverPage.Checked = doc.GetBool("Report", "PrintCoverPage", true);

                _chkShowEmptySections.Checked = doc.GetBool("Report", "ShowEmptySections", true);

                _chkEnableDynamicReporting.Checked = doc.GetBool("Report", "EnableDynamicReporting", false);

                _txtNoDataText.Text = doc.Get("Report", "NoDataText", "No data available");

                _chkShowTrendCharts.Checked = doc.GetBool("Report", "ShowTrendCharts", true);

                _spinTrendChartHeight.Value = doc.GetDecimal("Report", "TrendChartHeight", 700m);

                _chkPageBreakAlarms.Checked = doc.GetBool("Report", "PageBreakBeforeAlarms", true);

                _chkPageBreakAudit.Checked = doc.GetBool("Report", "PageBreakBeforeAudit", true);

                _chkPageBreakSetpoints.Checked = doc.GetBool("Report", "PageBreakBeforeSetpoints", true);

                _chkPageBreakDataLog.Checked = doc.GetBool("Report", "PageBreakBeforeDataLog", true);

                _chkPageBreakReason.Checked = doc.GetBool("Report", "PageBreakBeforeReasonForChange", true);

                _spinSetpointColsPerRow.Value = doc.GetInt("Report", "SetpointColumnsPerRow", 5);

                _chkShowLogoInHeader.Checked = doc.GetBool("Report", "ShowLogoInPageHeader", true);

                _chkShowBatchSize.Checked = doc.Get("ReportHeader", "ShowBatchSize") != null
                    ? doc.GetBool("ReportHeader", "ShowBatchSize", true)
                    : doc.GetBool("Report", "ShowBatchSize", true);

                _chkShowLotNo.Checked = doc.Get("ReportHeader", "ShowLotNo") != null
                    ? doc.GetBool("ReportHeader", "ShowLotNo", true)
                    : doc.GetBool("Report", "ShowLotNo", true);

                foreach (var kv in _headerFieldCheckboxes)
                {
                    if (kv.Key.Equals("ShowBatchSize", StringComparison.OrdinalIgnoreCase))
                        kv.Value.Checked = _chkShowBatchSize.Checked;
                    else if (kv.Key.Equals("ShowLotNo", StringComparison.OrdinalIgnoreCase))
                        kv.Value.Checked = _chkShowLotNo.Checked;
                    else
                        kv.Value.Checked = doc.GetBool("ReportHeader", kv.Key, true);
                }

                _spinLogoHeaderHeight.Value = doc.GetDecimal("Report", "LogoHeaderHeight", 28m);

                _spinLogoHeaderWidth.Value = doc.GetDecimal("Report", "LogoHeaderWidth", 110m);

                _spinLogoCoverHeight.Value = doc.GetDecimal("Report", "LogoCoverHeight", 70m);

                _spinLogoCoverWidth.Value = doc.GetDecimal("Report", "LogoCoverWidth", 260m);

                // [Sections], [SignOff], [UI], [Filter]
                _txtSecBatchSummaryTitle.Text = doc.Get("Sections", "BatchSummaryTitle", "Batch Summary");
                _txtSecRecipeParamsTitle.Text = doc.Get("Sections", "RecipeParametersTitle", "Recipe Parameters");
                _txtSecDataLogTitle.Text = doc.Get("Sections", "DataLogTitle", "Batch DataLog");
                _txtSecAlarmsTitle.Text = doc.Get("Sections", "AlarmsTitle", "Batch Alarms");
                _txtSecReasonTitle.Text = doc.Get("Sections", "ReasonForChangeTitle", "Reason For Change");
                _txtSecAuditTitle.Text = doc.Get("Sections", "AuditTitle", "Audit Logs");

                _txtSignOffCheckedLabel.Text = doc.Get("SignOff", "CheckedByLabel", "Checked By");
                _txtSignOffApprovedLabel.Text = doc.Get("SignOff", "ApprovedByLabel", "Approved By");

                var defTab = doc.Get("UI", "DefaultTab", "Batches");
                _comboUiDefaultTab.SelectedItem = defTab;
                if (_comboUiDefaultTab.SelectedIndex < 0) _comboUiDefaultTab.Text = defTab;
                _chkUiShowAlarmTab.Checked = doc.GetBool("UI", "ShowAlarmTab", true);

                _spinFilterDaysBack.Value = doc.GetInt("Filter", "DefaultDaysBack", 30);
                _spinFilterMaxBatchRows.Value = doc.GetInt("Filter", "MaxBatchRows", 1000);



                // Tab 4: Compliance & Security

                _txtDesignerPassword.Text = doc.Get("Security", "DesignerPassword", "Velox@123");

                _chkAllowDesign.Checked = doc.GetBool("Security", "AllowReportDesign", true);

                _chkRequireSignOff.Checked = doc.GetBool("Report", "RequireSignOff", false);

                _chkDraftWatermark.Checked = doc.GetBool("Report", "DraftWatermarkUntilApproved", false);

                _txtWatermarkText.Text = doc.Get("Watermark", "Text", "DRAFT");



                _txtDateFormat.Text = doc.Get("Report", "DateFormat", "dd.MM.yyyy");

                _txtTimeFormat.Text = doc.Get("Report", "TimeFormat", "HH:mm:ss");

                _txtDateTimeFormat.Text = doc.Get("Report", "DateTimeFormat", "dd.MM.yyyy HH:mm:ss");

                _txtNumberFormat.Text = doc.Get("Report", "NumberFormat", "0.0");



                _txtSpeedUnits.Text = doc.Get("Report", "SpeedUnits", "RPM");

                _txtCurrentUnits.Text = doc.Get("Report", "CurrentUnits", "A");

                _txtForceUnits.Text = doc.Get("Report", "ForceUnits", "kN/cm");

                _txtGapUnits.Text = doc.Get("Report", "GapUnits", "mm");

                _txtDurationUnits.Text = doc.Get("Report", "DurationUnits", "HH:MM:SS");

                _txtTempUnits.Text = doc.Get("Report", "TemperatureUnits", "°C");

                _txtPressureUnits.Text = doc.Get("Report", "PressureUnits", "kN/cm");

                _txtFlowUnits.Text = doc.Get("Report", "FlowUnits", "RPM");



                var skin = doc.Get("Report", "Skin", "The Bezier");

                _comboSkin.SelectedItem = skin;

                if (_comboSkin.SelectedIndex < 0) _comboSkin.Text = skin;



                var pageSize = doc.Get("Report", "PageSize", "A4");

                _comboPageSize.SelectedItem = pageSize;

                if (_comboPageSize.SelectedIndex < 0) _comboPageSize.Text = pageSize;



                _txtTemplateDir.Text = doc.Get("Report", "TemplateDirectory", "Templates");

                _txtExportDir.Text = doc.Get("Report", "ExportDirectory", "Reports");

                _txtDataSetDir.Text = doc.Get("Report", "DataSetDirectory", "Datasets");

                _chkExportDataSetXml.Checked = doc.GetBool("Report", "ExportDataSetOnGenerate", false);



                // Tab 5: Batch Dialog

                _chkAskPreview.Checked = doc.GetBool("BatchReport", "AskPopupPreview", false);

                _chkAskPrint.Checked = doc.GetBool("BatchReport", "AskPopupPrint", false);

                _chkAskExport.Checked = doc.GetBool("BatchReport", "AskPopupExport", false);

                _chkDefCover.Checked = doc.GetBool("BatchReport", "DefaultCoverPage", true);

                _chkDefSummary.Checked = doc.GetBool("BatchReport", "DefaultBatchSummary", true);

                _chkDefParams.Checked = doc.GetBool("BatchReport", "DefaultRecipeParameters", true);

                _chkDefDataLog.Checked = doc.GetBool("BatchReport", "DefaultDataLog", true);

                _chkDefAlarms.Checked = doc.GetBool("BatchReport", "DefaultAlarms", true);

                _chkDefReason.Checked = doc.GetBool("BatchReport", "DefaultReasonForChange", true);

                _chkDefAudit.Checked = doc.GetBool("BatchReport", "DefaultAuditTrail", true);

                _chkDefTrends.Checked = doc.GetBool("BatchReport", "DefaultTrendCharts", true);

                _chkDefSignatures.Checked = doc.GetBool("BatchReport", "DefaultElectronicSignatures", true);



                // Tab 6: Themes

                _colorPickerPrimary.Color = ParseColor(doc.Get("Theme", "PrimaryColor", "#1e293b"));

                _colorPickerAccent.Color = ParseColor(doc.Get("Theme", "AccentColor", "#2563eb"));

                _colorPickerHeaderFill.Color = ParseColor(doc.Get("Theme", "HeaderFillColor", "#f1f5f9"));

                _colorPickerZebra.Color = ParseColor(doc.Get("Theme", "ZebraRowColor", "#f8fafc"));

                _colorPickerLine.Color = ParseColor(doc.Get("Theme", "LineColor", "#e2e8f0"));

                _colorPickerAlarm.Color = ParseColor(doc.Get("Theme", "AlarmColor", "#dc2626"));



                var font = doc.Get("Theme", "FontFamily", "Segoe UI");

                _comboFont.SelectedItem = font;

                if (_comboFont.SelectedIndex < 0) _comboFont.Text = font;



                _spinTitleFontSize.Value = doc.GetDecimal("Theme", "CoverTitleFontSize", 20.0m);

                _spinHeadingFontSize.Value = doc.GetDecimal("Theme", "SectionHeadingFontSize", 10.5m);

                _spinBodyFontSize.Value = doc.GetDecimal("Theme", "BodyFontSize", 8.5m);

                _spinColHeaderFontSize.Value = doc.GetDecimal("Theme", "ColumnHeaderFontSize", 8.0m);



                _spinMarginLeft.Value = doc.GetInt("Theme", "MarginLeft", 40);

                _spinMarginRight.Value = doc.GetInt("Theme", "MarginRight", 40);

                _spinMarginTop.Value = doc.GetInt("Theme", "MarginTop", 40);

                _spinMarginBottom.Value = doc.GetInt("Theme", "MarginBottom", 40);



                // Tab 7: Export

                _txtFileNamePattern.Text = doc.Get("Export", "FileNamePattern", "{BatchId}_{LotNo}_{DateTime}");

                _txtAutoExportDir.Text = doc.Get("Export", "AutoExportDirectory", "");

                _chkOpenFolderExport.Checked = doc.GetBool("Export", "OpenFolderAfterExport", true);



                // Tab 8: Trends & Grids

                _txtTrendTagOrder.Text = doc.Get("CCS", "TrendTagOrder", "ROLLS_FORCE, ROLLS_GAP, HFS_SPEED");



                // Dynamic [TrendCharts]

                _dynamicTrendCharts.Clear();

                _comboTrendDataSource.Text = doc.Get("TrendCharts", "TrendDataSource", doc.Get("Report", "TrendDataSource", "Auto"));

                int chartCount = doc.GetInt("TrendCharts", "ChartCount", 0);

                var trendChartsSec = doc.GetSection("TrendCharts");

                if (chartCount <= 0 && trendChartsSec != null)

                {

                    for (int i = 1; i <= 50; i++)

                    {

                        if (trendChartsSec.ContainsKey($"Chart{i}_Tags") || trendChartsSec.ContainsKey($"Chart{i}_Title"))

                            chartCount = i;

                    }

                }



                for (int i = 1; i <= chartCount; i++)

                {

                    string pfx = $"Chart{i}_";

                    string title = doc.Get("TrendCharts", pfx + "Title", $"Trend Chart {i}");

                    string source = doc.Get("TrendCharts", pfx + "Source", "Auto");

                    string tags = doc.Get("TrendCharts", pfx + "Tags", "");

                    string yAxis = doc.Get("TrendCharts", pfx + "YAxisTitle", "");

                    float height = (float)doc.GetInt("TrendCharts", pfx + "Height", 450);

                    bool pageBreak = doc.GetBool("TrendCharts", pfx + "PageBreak", true);



                    var tagList = tags.Split(new[] { ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries)

                                      .Select(t => t.Trim())

                                      .Where(t => !string.IsNullOrWhiteSpace(t))

                                      .ToList();



                    _dynamicTrendCharts.Add(new Data.TrendChartDefinition

                    {

                        Title = title,

                        Source = source,

                        Tags = tagList,

                        YAxisTitle = yAxis,

                        Height = height <= 0 ? 450f : height,

                        PageBreakBefore = pageBreak

                    });

                }



                if (_dynamicTrendCharts.Count == 0)

                {

                    var tagIds = doc.Get("WinCcArchive", "TagIDs", "1;2;3;4")

                        .Split(new[] { ';', ',', '|' }, StringSplitOptions.RemoveEmptyEntries)

                        .Select(t => t.Trim())

                        .ToList();



                    if (tagIds.Count >= 2)

                    {

                        _dynamicTrendCharts.Add(new Data.TrendChartDefinition

                        {

                            Title = "WinCC Process Archive - Flow & Level (Page 1)",

                            Tags = tagIds.Take(2).ToList(),

                            YAxisTitle = "Process Values",

                            Height = 450f,

                            PageBreakBefore = true

                        });

                        _dynamicTrendCharts.Add(new Data.TrendChartDefinition

                        {

                            Title = "WinCC Process Archive - Temperature & Pressure (Page 2)",

                            Tags = tagIds.Skip(2).ToList(),

                            YAxisTitle = "Process Values",

                            Height = 450f,

                            PageBreakBefore = true

                        });

                    }

                }



                RefreshChartListBox(0);





                _chkAuditColDate.Checked = doc.GetBool("AuditColumns", "Date", true);

                _chkAuditColTime.Checked = doc.GetBool("AuditColumns", "Time", true);

                _chkAuditColOldVal.Checked = doc.GetBool("AuditColumns", "OldValue", true);

                _chkAuditColNewVal.Checked = doc.GetBool("AuditColumns", "NewValue", true);

                _chkAuditColComment.Checked = doc.GetBool("AuditColumns", "Comment", true);

                _chkAuditColTags.Checked = doc.GetBool("AuditColumns", "Tags", true);

                _chkAuditColEvent.Checked = doc.GetBool("AuditColumns", "Event", false);

                _chkAuditColUser.Checked = doc.GetBool("AuditColumns", "User", true);

                for (int i = 0; i < ExtendedAuditColumnKeys.Length; i++)
                {
                    _chkListExtendedAuditCols.SetItemChecked(i, doc.GetBool("AuditColumns", ExtendedAuditColumnKeys[i], false));
                }



                _chkDlDate.Checked = doc.GetBool("DataLog", "ShowDate", true);

                _chkDlTime.Checked = doc.GetBool("DataLog", "ShowTime", true);

                _chkDlHFSAmp.Checked = doc.GetBool("DataLog", "ShowHFSAmp", true);

                _chkDlHFSRpm.Checked = doc.GetBool("DataLog", "ShowHFSRpm", true);

                _chkDlVFSAmp.Checked = doc.GetBool("DataLog", "ShowVFSAmp", true);

                _chkDlVFSRpm.Checked = doc.GetBool("DataLog", "ShowVFSRpm", true);

                _chkDlIFSAmp.Checked = doc.GetBool("DataLog", "ShowIFSAmp", true);

                _chkDlIFSRpm.Checked = doc.GetBool("DataLog", "ShowIFSRpm", true);

                _chkDlSBAmp.Checked = doc.GetBool("DataLog", "ShowSBAmp", true);

                _chkDlSBRpm.Checked = doc.GetBool("DataLog", "ShowSBRpm", true);

                _chkDlRollsAmp.Checked = doc.GetBool("DataLog", "ShowRollsAmp", true);

                _chkDlRollsRpm.Checked = doc.GetBool("DataLog", "ShowRollsRpm", true);

                _chkDlMillAmp.Checked = doc.GetBool("DataLog", "ShowMillAmp", true);

                _chkDlMillRpm.Checked = doc.GetBool("DataLog", "ShowMillRpm", true);

                _chkDlRollForce.Checked = doc.GetBool("DataLog", "ShowRollForce", true);

                _chkDlRollGap.Checked = doc.GetBool("DataLog", "ShowRollGap", true);

                _chkDlWaterInlet.Checked = doc.GetBool("DataLog", "ShowWaterInlet", true);

                _chkDlWaterOutlet.Checked = doc.GetBool("DataLog", "ShowWaterOutlet", true);

                _chkDlVacuumDeaeration.Checked = doc.GetBool("DataLog", "ShowVacuumDeaeration", true);

                _chkDlShowCustomColumns.Checked = doc.GetBool("DataLog", "ShowCustomColumns", true);

                _txtDlCustomColumns.Text = doc.Get("DataLog", "CustomColumns", "");

                _txtDlWaterInletCaption.Text = doc.Get("DataLog", "WaterInletCaption", "Water Inlet");
                _txtDlWaterOutletCaption.Text = doc.Get("DataLog", "WaterOutletCaption", "Water Outlet");
                _txtDlVacuumCaption.Text = doc.Get("DataLog", "VacuumDeaerationCaption", "Vacuum De-aeration");

                _txtDlAmpFormat.Text = doc.Get("DataLog", "AmpFormat", "0");
                _txtDlRpmFormat.Text = doc.Get("DataLog", "RpmFormat", "0");
                _txtDlRollForceFormat.Text = doc.Get("DataLog", "RollForceFormat", "0.0");
                _txtDlRollGapFormat.Text = doc.Get("DataLog", "RollGapFormat", "0.0");
                _txtDlWaterInletFormat.Text = doc.Get("DataLog", "WaterInletFormat", doc.Get("DataLog", "WaterInletTempFormat", "0.0"));
                _txtDlWaterOutletFormat.Text = doc.Get("DataLog", "WaterOutletFormat", doc.Get("DataLog", "WaterOutletTempFormat", "0.0"));
                _txtDlVacuumFormat.Text = doc.Get("DataLog", "VacuumDeaerationFormat", doc.Get("DataLog", "VacuumFormat", "0.0"));

                // [MachineProfile]
                _txtProfileDrives.Text = doc.Get("MachineProfile", "Drives", "HFS, VFS, ROLLS, MILL");
                _chkProfileRollForce.Checked = doc.GetBool("MachineProfile", "ShowRollForce", true);
                _chkProfileRollGap.Checked = doc.GetBool("MachineProfile", "ShowRollGap", true);
                _chkProfileRollGapControl.Checked = doc.GetBool("MachineProfile", "ShowRollGapControl", true);
                _chkProfileLoadTrend.Checked = doc.GetBool("MachineProfile", "ShowLoadTrend", true);
                _chkProfileSpeedTrend.Checked = doc.GetBool("MachineProfile", "ShowSpeedTrend", true);

                // [AlarmReport]
                _chkArShowSr.Checked = doc.GetBool("AlarmReport", "ShowSr", false);
                _chkArShowDate.Checked = doc.GetBool("AlarmReport", "ShowDate", true);
                _chkArShowTime.Checked = doc.GetBool("AlarmReport", "ShowTime", true);
                _chkArShowType.Checked = doc.GetBool("AlarmReport", "ShowType", false);
                _chkArShowSource.Checked = doc.GetBool("AlarmReport", "ShowSource", true);
                _chkArShowMessage.Checked = doc.GetBool("AlarmReport", "ShowMessage", true);
                _chkArShowDuration.Checked = doc.GetBool("AlarmReport", "ShowDuration", true);
                _chkArShowPriority.Checked = doc.GetBool("AlarmReport", "ShowPriority", false);
                _chkArShowUser.Checked = doc.GetBool("AlarmReport", "ShowUser", true);
                _chkArShowStatus.Checked = doc.GetBool("AlarmReport", "ShowStatus", true);

                // [BatchGrid] & [AlarmGrid]
                _gridBatchCols.Rows.Clear();
                var batchDefaults = new (string Key, bool Vis, string Cap, int Width)[]
                {
                    ("BatchNumber", true, "Batch ID", 140),
                    ("RecipeName", true, "Recipe Name", 180),
                    ("ProductName", true, "Product Name", 180),
                    ("StartUser", true, "Started By", 120),
                    ("BatchStart", true, "Batch Start", 170),
                    ("EndUser", true, "Ended By", 120),
                    ("BatchEnd", true, "Batch End", 170),
                    ("CheckedBy", true, "Checked By", 120),
                    ("ApprovedBy", true, "Approved By", 120),
                    ("CheckedDate", true, "Checked Date", 160),
                    ("ApprovedDate", true, "Approved Date", 160)
                };
                foreach (var bd in batchDefaults)
                {
                    _gridBatchCols.Rows.Add(
                        bd.Key,
                        doc.GetBool("BatchGrid", "Show" + bd.Key, bd.Vis),
                        doc.Get("BatchGrid", bd.Key + "Caption", bd.Cap),
                        doc.GetInt("BatchGrid", bd.Key + "Width", bd.Width).ToString());
                }

                _gridAlarmCols.Rows.Clear();
                var alarmDefaults = new (string Key, bool Vis, string Cap, int Width)[]
                {
                    ("Date", true, "Date", 100),
                    ("Time", true, "Time", 90),
                    ("Type", true, "Type", 90),
                    ("Status", true, "Status", 70),
                    ("Message", true, "Message text", 420),
                    ("Source", true, "Source", 140),
                    ("Priority", true, "Priority", 80),
                    ("User", true, "User", 120)
                };
                foreach (var ad in alarmDefaults)
                {
                    _gridAlarmCols.Rows.Add(
                        ad.Key,
                        doc.GetBool("AlarmGrid", "Show" + ad.Key, ad.Vis),
                        doc.Get("AlarmGrid", ad.Key + "Caption", ad.Cap),
                        doc.GetInt("AlarmGrid", ad.Key + "Width", ad.Width).ToString());
                }

                RefreshCustomColumnsCheckList();



                // WinCC Archive

                var modeStr = doc.Get("WinCcArchive", "Mode", "Sql");

                _comboTrendSourceMode.SelectedItem = modeStr.Equals("WinCcArchive", StringComparison.OrdinalIgnoreCase) ? "WinCcArchive" : "Sql";

                _txtWinCcArchiveConn.Text = doc.Get("WinCcArchive", "ConnectionString", "");

                _txtWinCcLinkedServer.Text = doc.Get("WinCcArchive", "LinkedServerName", "LnkRtDb_WinCCOLEDB");

                _spinWinCcInterval.Value = doc.GetInt("WinCcArchive", "IntervalSeconds", 60);

                _spinWinCcAggMode.Value = doc.GetInt("WinCcArchive", "AggregationMode", 1);

                _txtWinCcTimestep.Text = doc.Get("WinCcArchive", "Timestep", "TIMESTEP=60,2");

                var testBeginStr = doc.Get("WinCcArchive", "TestTimeBegin", "2026-09-01 00:00:00");

                var testEndStr = doc.Get("WinCcArchive", "TestTimeEnd", "2026-09-01 01:00:00");

                if (DateTime.TryParse(testBeginStr, out var parsedBegin))

                    _dtWinCcTestFrom.DateTime = parsedBegin;

                else

                    _dtWinCcTestFrom.DateTime = new DateTime(2026, 9, 1, 0, 0, 0);



                if (DateTime.TryParse(testEndStr, out var parsedEnd))

                    _dtWinCcTestTo.DateTime = parsedEnd;

                else

                    _dtWinCcTestTo.DateTime = new DateTime(2026, 9, 1, 1, 0, 0);



                var tagIdStr = doc.Get("WinCcArchive", "TagIDs", doc.Get("WinCcArchive", "ValueIDs", doc.Get("WinCcArchiveTags", "ValueIDs", "")));

                if (string.IsNullOrWhiteSpace(tagIdStr))

                {

                    tagIdStr = doc.Get("WinCcArchiveRecipeTags", "Production", doc.Get("WinCcArchiveRecipeTags", "Default", "1;2;3;4"));

                }

                _txtWinCcTagIds.Text = tagIdStr;



                _discoveredWinCcTags.Clear();

                var archiveTagsSec = doc.GetSection("WinCcArchiveTags");

                if (archiveTagsSec != null)

                {

                    foreach (var kv in archiveTagsSec)

                    {

                        if (int.TryParse(kv.Key.Trim(), out var vid))

                        {

                            _discoveredWinCcTags[vid] = kv.Value.Trim();

                        }

                    }

                }



                var tagDescSection = doc.GetSection("TagDescriptions");

                if (tagDescSection != null && tagDescSection.Count > 0)

                {

                    _memoTagDescriptions.Text = string.Join(Environment.NewLine, tagDescSection.Select(kv => $"{kv.Key} = {kv.Value}"));

                }



                // Tab 9: Queries

                _memoQueryBatchList.Text = doc.Get("Queries", "BatchList", "");

                _memoQueryBatchHeader.Text = doc.Get("Queries", "BatchHeader", "");

                _memoQueryDataLog.Text = doc.Get("Queries", "DataLog", "");

                _memoQueryRecipeParams.Text = doc.Get("Queries", "RecipeParameters", "");

                _memoQueryBlenderStages.Text = doc.Get("Queries", "BlenderStages", "");

                _memoQueryCcsAlarms.Text = doc.Get("Queries", "CcsAlarms", "");

                _memoQueryTrends.Text = doc.Get("Queries", "Trends", "");

                _memoQueryAudit.Text = doc.Get("Queries", "Audit", "");

                _memoQueryWinCcAlarms.Text = doc.Get("Queries", "WinCcAlarms", "");

                _memoQueryReason.Text = doc.Get("Queries", "ReasonForChange", "");



                // Tab 10: Raw INI

                _memoRawIni.Text = File.ReadAllText(CurrentIniPath);



                _isDirty = false;

                _lblStatus.Text = $"Loaded configuration from {Path.GetFileName(CurrentIniPath)}";

            }

            catch (Exception ex)

            {

                XtraMessageBox.Show($"Error loading INI file:\r\n\r\n{ex.Message}", "Configuration Error", MessageBoxButtons.OK, MessageBoxIcon.Error);

            }

        }



        protected override void OnFormClosing(FormClosingEventArgs e)

        {

            base.OnFormClosing(e);

            if (_isDirty)

            {

                var res = XtraMessageBox.Show(

                    this,

                    "You have unsaved changes. Would you like to save them before closing?",

                    "Unsaved Changes",

                    MessageBoxButtons.YesNoCancel,

                    MessageBoxIcon.Question);



                if (res == DialogResult.Yes)

                {

                    if (!SaveToDisk()) e.Cancel = true;

                    else DialogResult = DialogResult.OK;

                }

                else if (res == DialogResult.Cancel)

                {

                    e.Cancel = true;

                }

            }

        }



        private bool SaveToDisk()

        {

            try

            {

                if (string.IsNullOrWhiteSpace(CurrentIniPath))

                    return false;



                var dir = Path.GetDirectoryName(CurrentIniPath);

                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))

                    Directory.CreateDirectory(dir);



                string textToSave;

                if (_rawTabActive)

                {

                    textToSave = _memoRawIni.Text;

                }

                else

                {

                    var baseText = File.Exists(CurrentIniPath) ? File.ReadAllText(CurrentIniPath) : "";

                    textToSave = GenerateUpdatedIniText(baseText);

                }



                // Automatic safety backup

                if (File.Exists(CurrentIniPath))

                {

                    try { File.Copy(CurrentIniPath, CurrentIniPath + ".bak", overwrite: true); }

                    catch { /* ignore backup failure */ }

                }



                File.WriteAllText(CurrentIniPath, textToSave, System.Text.Encoding.UTF8);

                _isDirty = false;

                _lblStatus.Text = $"Saved successfully at {DateTime.Now:HH:mm:ss} · {new FileInfo(CurrentIniPath).Length:N0} bytes (backup created)";

                return true;

            }

            catch (Exception ex)

            {

                XtraMessageBox.Show(this, "Failed to save configuration:\r\n\r\n" + ex.Message, "Save Error", MessageBoxButtons.OK, MessageBoxIcon.Error);

                return false;

            }

        }



        private string GenerateUpdatedIniText(string baseText)

        {

            SaveActiveChartFromInputs();

            var updates = new List<(string Section, string Key, string Value)>

            {

                // [CCS]

                ("CCS", "Provider", _txtCcsProvider.Text.Trim()),

                ("CCS", "Machine", _txtCcsMachine.Text.Trim()),

                ("CCS", "ConnectionString", _txtCcsConn.Text.Trim()),

                ("CCS", "CommandTimeoutSeconds", _spinCcsTimeout.Value.ToString()),

                ("CCS", "AlarmOffsetMinutes", _spinCcsAlarmOffset.Value.ToString()),

                ("CCS", "TrendOffsetMinutes", _spinCcsTrendOffset.Value.ToString()),

                ("CCS", "MaxRecipeParameterId", _spinCcsMaxParamId.Value.ToString()),

                ("CCS", "MaxTrendRows", _spinCcsMaxTrendRows.Value.ToString()),

                ("CCS", "MaxTrendSeries", _spinCcsMaxTrendSeries.Value.ToString()),

                ("CCS", "TrendTagOrder", _txtTrendTagOrder.Text.Trim()),









                // [Audit]

                ("Audit", "Provider", _txtAuditProvider.Text.Trim()),

                ("Audit", "Enabled", _chkAuditEnabled.Checked ? "true" : "false"),

                ("Audit", "ConnectionString", _txtAuditConn.Text.Trim()),

                ("Audit", "UtcOffsetMinutes", _spinAuditOffset.Value.ToString()),



                // [Alarm]

                ("Alarm", "Provider", _txtAlarmProvider.Text.Trim()),

                ("Alarm", "AlarmTable", _txtAlarmTable.Text.Trim()),

                ("Alarm", "Enabled", _chkAlarmEnabled.Checked ? "true" : "false"),

                ("Alarm", "ConnectionString", _txtAlarmConn.Text.Trim()),

                ("Alarm", "DatabasePattern", _txtAlarmPattern.Text.Trim()),

                ("Alarm", "UtcOffsetMinutes", _spinAlarmOffset.Value.ToString()),



                // [Report]

                ("Report", "Machine", _txtMachine.Text.Trim()),

                ("Report", "SiteName", _txtSiteName.Text.Trim()),

                ("Report", "SerialNumber", _txtSerialNumber.Text.Trim()),

                ("Report", "EquipmentId", _txtEquipmentId.Text.Trim()),

                ("Report", "ModelCaption", _txtModelCaption.Text.Trim()),

                ("Report", "CompanyName", _txtCompanyName.Text.Trim()),

                ("Report", "SystemName", _txtSystemName.Text.Trim()),

                ("Report", "EquipmentName", _txtEquipmentName.Text.Trim()),

                ("Report", "FooterText", _txtFooterText.Text.Trim()),

                ("Report", "BlenderReportFormat", _comboBlenderReportFormat.Text.Trim()),

                ("Report", "ReportTitle", _txtReportTitle.Text.Trim()),

                ("Report", "ProductCode", _txtProductCode.Text.Trim()),

                ("Report", "PrintIntervalMin", _txtPrintIntervalMin.Text.Trim()),

                ("Report", "LogoPath", _txtLogoPath.Text.Trim()),

                ("Report", "CustomerLogoPath", _txtCustomerLogoPath.Text.Trim()),

                ("Report", "LeftLogoPath", _txtLeftLogoPath.Text.Trim()),

                ("Report", "RightLogoPath", _txtRightLogoPath.Text.Trim()),



                ("Report", "PrintCoverPage", _chkPrintCoverPage.Checked ? "true" : "false"),

                ("Report", "ShowEmptySections", _chkShowEmptySections.Checked ? "true" : "false"),

                ("Report", "EnableDynamicReporting", _chkEnableDynamicReporting.Checked ? "true" : "false"),

                ("Report", "NoDataText", _txtNoDataText.Text.Trim()),

                ("Report", "ShowTrendCharts", _chkShowTrendCharts.Checked ? "true" : "false"),

                ("Report", "TrendChartHeight", _spinTrendChartHeight.Value.ToString()),

                ("Report", "PageBreakBeforeAlarms", _chkPageBreakAlarms.Checked ? "true" : "false"),

                ("Report", "PageBreakBeforeAudit", _chkPageBreakAudit.Checked ? "true" : "false"),

                ("Report", "PageBreakBeforeSetpoints", _chkPageBreakSetpoints.Checked ? "true" : "false"),

                ("Report", "PageBreakBeforeDataLog", _chkPageBreakDataLog.Checked ? "true" : "false"),

                ("Report", "PageBreakBeforeReasonForChange", _chkPageBreakReason.Checked ? "true" : "false"),

                ("Report", "SetpointColumnsPerRow", _spinSetpointColsPerRow.Value.ToString()),

                ("Report", "ShowLogoInPageHeader", _chkShowLogoInHeader.Checked ? "true" : "false"),

                ("Report", "ShowBatchSize", _chkShowBatchSize.Checked ? "true" : "false"),

                ("Report", "ShowLotNo", _chkShowLotNo.Checked ? "true" : "false"),

                ("Report", "LogoHeaderHeight", _spinLogoHeaderHeight.Value.ToString()),

                ("Report", "LogoHeaderWidth", _spinLogoHeaderWidth.Value.ToString()),

                ("Report", "LogoCoverHeight", _spinLogoCoverHeight.Value.ToString()),

                ("Report", "LogoCoverWidth", _spinLogoCoverWidth.Value.ToString()),



                ("Report", "DateFormat", _txtDateFormat.Text.Trim()),

                ("Report", "TimeFormat", _txtTimeFormat.Text.Trim()),

                ("Report", "DateTimeFormat", _txtDateTimeFormat.Text.Trim()),

                ("Report", "NumberFormat", _txtNumberFormat.Text.Trim()),



                ("Report", "SpeedUnits", _txtSpeedUnits.Text.Trim()),

                ("Report", "CurrentUnits", _txtCurrentUnits.Text.Trim()),

                ("Report", "ForceUnits", _txtForceUnits.Text.Trim()),

                ("Report", "GapUnits", _txtGapUnits.Text.Trim()),

                ("Report", "DurationUnits", _txtDurationUnits.Text.Trim()),

                ("Report", "TemperatureUnits", _txtTempUnits.Text.Trim()),

                ("Report", "PressureUnits", _txtPressureUnits.Text.Trim()),

                ("Report", "FlowUnits", _txtFlowUnits.Text.Trim()),



                ("Report", "Skin", _comboSkin.Text.Trim()),

                ("Report", "PageSize", _comboPageSize.Text.Trim()),

                ("Report", "TemplateDirectory", _txtTemplateDir.Text.Trim()),

                ("Report", "ExportDirectory", _txtExportDir.Text.Trim()),

                ("Report", "DataSetDirectory", _txtDataSetDir.Text.Trim()),

                ("Report", "ExportDataSetOnGenerate", _chkExportDataSetXml.Checked ? "true" : "false"),

                ("Report", "RequireSignOff", _chkRequireSignOff.Checked ? "true" : "false"),

                ("Report", "DraftWatermarkUntilApproved", _chkDraftWatermark.Checked ? "true" : "false"),



                // [Security]

                ("Security", "DesignerPassword", _txtDesignerPassword.Text.Trim()),

                ("Security", "AllowReportDesign", _chkAllowDesign.Checked ? "true" : "false"),



                // [Watermark]

                ("Watermark", "Text", _txtWatermarkText.Text.Trim()),

                // [Sections]
                ("Sections", "BatchSummaryTitle", _txtSecBatchSummaryTitle.Text.Trim()),
                ("Sections", "RecipeParametersTitle", _txtSecRecipeParamsTitle.Text.Trim()),
                ("Sections", "DataLogTitle", _txtSecDataLogTitle.Text.Trim()),
                ("Sections", "AlarmsTitle", _txtSecAlarmsTitle.Text.Trim()),
                ("Sections", "ReasonForChangeTitle", _txtSecReasonTitle.Text.Trim()),
                ("Sections", "AuditTitle", _txtSecAuditTitle.Text.Trim()),

                // [SignOff]
                ("SignOff", "CheckedByLabel", _txtSignOffCheckedLabel.Text.Trim()),
                ("SignOff", "ApprovedByLabel", _txtSignOffApprovedLabel.Text.Trim()),

                // [UI]
                ("UI", "DefaultTab", _comboUiDefaultTab.Text.Trim()),
                ("UI", "ShowAlarmTab", _chkUiShowAlarmTab.Checked ? "true" : "false"),

                // [Filter]
                ("Filter", "DefaultDaysBack", _spinFilterDaysBack.Value.ToString()),
                ("Filter", "MaxBatchRows", _spinFilterMaxBatchRows.Value.ToString()),



                // [BatchReport]

                ("BatchReport", "AskPopupPreview", _chkAskPreview.Checked ? "true" : "false"),

                ("BatchReport", "AskPopupPrint", _chkAskPrint.Checked ? "true" : "false"),

                ("BatchReport", "AskPopupExport", _chkAskExport.Checked ? "true" : "false"),

                ("BatchReport", "DefaultCoverPage", _chkDefCover.Checked ? "true" : "false"),

                ("BatchReport", "DefaultBatchSummary", _chkDefSummary.Checked ? "true" : "false"),

                ("BatchReport", "DefaultRecipeParameters", _chkDefParams.Checked ? "true" : "false"),

                ("BatchReport", "DefaultDataLog", _chkDefDataLog.Checked ? "true" : "false"),

                ("BatchReport", "DefaultAlarms", _chkDefAlarms.Checked ? "true" : "false"),

                ("BatchReport", "DefaultReasonForChange", _chkDefReason.Checked ? "true" : "false"),

                ("BatchReport", "DefaultAuditTrail", _chkDefAudit.Checked ? "true" : "false"),

                ("BatchReport", "DefaultTrendCharts", _chkDefTrends.Checked ? "true" : "false"),

                ("BatchReport", "DefaultElectronicSignatures", _chkDefSignatures.Checked ? "true" : "false"),



                // [Theme]

                ("Theme", "PrimaryColor", ColorToHex(_colorPickerPrimary.Color)),

                ("Theme", "AccentColor", ColorToHex(_colorPickerAccent.Color)),

                ("Theme", "HeaderFillColor", ColorToHex(_colorPickerHeaderFill.Color)),

                ("Theme", "ZebraRowColor", ColorToHex(_colorPickerZebra.Color)),

                ("Theme", "LineColor", ColorToHex(_colorPickerLine.Color)),

                ("Theme", "AlarmColor", ColorToHex(_colorPickerAlarm.Color)),

                ("Theme", "FontFamily", _comboFont.Text.Trim()),

                ("Theme", "CoverTitleFontSize", _spinTitleFontSize.Value.ToString()),

                ("Theme", "SectionHeadingFontSize", _spinHeadingFontSize.Value.ToString()),

                ("Theme", "BodyFontSize", _spinBodyFontSize.Value.ToString()),

                ("Theme", "ColumnHeaderFontSize", _spinColHeaderFontSize.Value.ToString()),

                ("Theme", "MarginLeft", _spinMarginLeft.Value.ToString()),

                ("Theme", "MarginRight", _spinMarginRight.Value.ToString()),

                ("Theme", "MarginTop", _spinMarginTop.Value.ToString()),

                ("Theme", "MarginBottom", _spinMarginBottom.Value.ToString()),



                // [Export]

                ("Export", "FileNamePattern", _txtFileNamePattern.Text.Trim()),

                ("Export", "AutoExportDirectory", _txtAutoExportDir.Text.Trim()),

                ("Export", "OpenFolderAfterExport", _chkOpenFolderExport.Checked ? "true" : "false"),



                // [AuditColumns]

                ("AuditColumns", "Date", _chkAuditColDate.Checked ? "true" : "false"),

                ("AuditColumns", "Time", _chkAuditColTime.Checked ? "true" : "false"),

                ("AuditColumns", "OldValue", _chkAuditColOldVal.Checked ? "true" : "false"),

                ("AuditColumns", "NewValue", _chkAuditColNewVal.Checked ? "true" : "false"),

                ("AuditColumns", "Comment", _chkAuditColComment.Checked ? "true" : "false"),

                ("AuditColumns", "Tags", _chkAuditColTags.Checked ? "true" : "false"),

                ("AuditColumns", "Event", _chkAuditColEvent.Checked ? "true" : "false"),

                ("AuditColumns", "User", _chkAuditColUser.Checked ? "true" : "false"),



                // [DataLog]

                ("DataLog", "ShowDate", _chkDlDate.Checked ? "true" : "false"),

                ("DataLog", "ShowTime", _chkDlTime.Checked ? "true" : "false"),

                ("DataLog", "ShowHFSAmp", _chkDlHFSAmp.Checked ? "true" : "false"),

                ("DataLog", "ShowHFSRpm", _chkDlHFSRpm.Checked ? "true" : "false"),

                ("DataLog", "ShowVFSAmp", _chkDlVFSAmp.Checked ? "true" : "false"),

                ("DataLog", "ShowVFSRpm", _chkDlVFSRpm.Checked ? "true" : "false"),

                ("DataLog", "ShowIFSAmp", _chkDlIFSAmp.Checked ? "true" : "false"),

                ("DataLog", "ShowIFSRpm", _chkDlIFSRpm.Checked ? "true" : "false"),

                ("DataLog", "ShowSBAmp", _chkDlSBAmp.Checked ? "true" : "false"),

                ("DataLog", "ShowSBRpm", _chkDlSBRpm.Checked ? "true" : "false"),

                ("DataLog", "ShowRollsAmp", _chkDlRollsAmp.Checked ? "true" : "false"),

                ("DataLog", "ShowRollsRpm", _chkDlRollsRpm.Checked ? "true" : "false"),

                ("DataLog", "ShowMillAmp", _chkDlMillAmp.Checked ? "true" : "false"),

                ("DataLog", "ShowMillRpm", _chkDlMillRpm.Checked ? "true" : "false"),

                ("DataLog", "ShowRollForce", _chkDlRollForce.Checked ? "true" : "false"),

                ("DataLog", "ShowRollGap", _chkDlRollGap.Checked ? "true" : "false"),

                ("DataLog", "ShowWaterInlet", _chkDlWaterInlet.Checked ? "true" : "false"),

                ("DataLog", "ShowWaterOutlet", _chkDlWaterOutlet.Checked ? "true" : "false"),

                ("DataLog", "ShowVacuumDeaeration", _chkDlVacuumDeaeration.Checked ? "true" : "false"),

                ("DataLog", "ShowCustomColumns", _chkDlShowCustomColumns.Checked ? "true" : "false"),

                ("DataLog", "CustomColumns", _txtDlCustomColumns.Text.Trim()),

                ("DataLog", "WaterInletCaption", _txtDlWaterInletCaption.Text.Trim()),
                ("DataLog", "WaterOutletCaption", _txtDlWaterOutletCaption.Text.Trim()),
                ("DataLog", "VacuumDeaerationCaption", _txtDlVacuumCaption.Text.Trim()),
                ("DataLog", "AmpFormat", _txtDlAmpFormat.Text.Trim()),
                ("DataLog", "RpmFormat", _txtDlRpmFormat.Text.Trim()),
                ("DataLog", "RollForceFormat", _txtDlRollForceFormat.Text.Trim()),
                ("DataLog", "RollGapFormat", _txtDlRollGapFormat.Text.Trim()),
                ("DataLog", "WaterInletFormat", _txtDlWaterInletFormat.Text.Trim()),
                ("DataLog", "WaterOutletFormat", _txtDlWaterOutletFormat.Text.Trim()),
                ("DataLog", "VacuumDeaerationFormat", _txtDlVacuumFormat.Text.Trim()),

                // [MachineProfile]
                ("MachineProfile", "Drives", _txtProfileDrives.Text.Trim()),
                ("MachineProfile", "ShowRollForce", _chkProfileRollForce.Checked ? "true" : "false"),
                ("MachineProfile", "ShowRollGap", _chkProfileRollGap.Checked ? "true" : "false"),
                ("MachineProfile", "ShowRollGapControl", _chkProfileRollGapControl.Checked ? "true" : "false"),
                ("MachineProfile", "ShowLoadTrend", _chkProfileLoadTrend.Checked ? "true" : "false"),
                ("MachineProfile", "ShowSpeedTrend", _chkProfileSpeedTrend.Checked ? "true" : "false"),

                // [AlarmReport]
                ("AlarmReport", "ShowSr", _chkArShowSr.Checked ? "true" : "false"),
                ("AlarmReport", "ShowDate", _chkArShowDate.Checked ? "true" : "false"),
                ("AlarmReport", "ShowTime", _chkArShowTime.Checked ? "true" : "false"),
                ("AlarmReport", "ShowType", _chkArShowType.Checked ? "true" : "false"),
                ("AlarmReport", "ShowSource", _chkArShowSource.Checked ? "true" : "false"),
                ("AlarmReport", "ShowMessage", _chkArShowMessage.Checked ? "true" : "false"),
                ("AlarmReport", "ShowDuration", _chkArShowDuration.Checked ? "true" : "false"),
                ("AlarmReport", "ShowPriority", _chkArShowPriority.Checked ? "true" : "false"),
                ("AlarmReport", "ShowUser", _chkArShowUser.Checked ? "true" : "false"),
                ("AlarmReport", "ShowStatus", _chkArShowStatus.Checked ? "true" : "false"),



                // [WinCcArchive]

                ("WinCcArchive", "Mode", _comboTrendSourceMode.Text.Trim()),

                ("WinCcArchive", "ConnectionString", _txtWinCcArchiveConn.Text.Trim()),

                ("WinCcArchive", "LinkedServerName", _txtWinCcLinkedServer.Text.Trim()),

                ("WinCcArchive", "IntervalSeconds", _spinWinCcInterval.Value.ToString()),

                ("WinCcArchive", "AggregationMode", _spinWinCcAggMode.Value.ToString()),

                ("WinCcArchive", "Timestep", _txtWinCcTimestep.Text.Trim()),

                ("WinCcArchive", "TestTimeBegin", _dtWinCcTestFrom.DateTime.ToString("yyyy-MM-dd HH:mm:ss")),

                ("WinCcArchive", "TestTimeEnd", _dtWinCcTestTo.DateTime.ToString("yyyy-MM-dd HH:mm:ss")),



                // [WinCcArchive] TagIDs (CCS Unified Tag List - No Recipe Types)

                ("WinCcArchive", "TagIDs", _txtWinCcTagIds.Text.Trim()),



                // [Queries]

                ("Queries", "BatchList", FormatMultiLineQuery(_memoQueryBatchList.Text)),

                ("Queries", "BatchHeader", FormatMultiLineQuery(_memoQueryBatchHeader.Text)),

                ("Queries", "DataLog", FormatMultiLineQuery(_memoQueryDataLog.Text)),

                ("Queries", "RecipeParameters", FormatMultiLineQuery(_memoQueryRecipeParams.Text)),

                ("Queries", "BlenderStages", FormatMultiLineQuery(_memoQueryBlenderStages.Text)),

                ("Queries", "CcsAlarms", FormatMultiLineQuery(_memoQueryCcsAlarms.Text)),

                ("Queries", "Trends", FormatMultiLineQuery(_memoQueryTrends.Text)),

                ("Queries", "Audit", FormatMultiLineQuery(_memoQueryAudit.Text)),

                ("Queries", "WinCcAlarms", FormatMultiLineQuery(_memoQueryWinCcAlarms.Text)),

                ("Queries", "ReasonForChange", FormatMultiLineQuery(_memoQueryReason.Text))

            };



            // Extended [AuditColumns]
            for (int i = 0; i < ExtendedAuditColumnKeys.Length; i++)
            {
                bool isChecked = _chkListExtendedAuditCols.GetItemChecked(i);
                updates.Add(("AuditColumns", ExtendedAuditColumnKeys[i], isChecked ? "true" : "false"));
            }

            // [ReportHeader]
            foreach (var kv in _headerFieldCheckboxes)
            {
                if (kv.Key.Equals("ShowBatchSize", StringComparison.OrdinalIgnoreCase) ||
                    kv.Key.Equals("ShowLotNo", StringComparison.OrdinalIgnoreCase))
                    continue;
                updates.Add(("ReportHeader", kv.Key, kv.Value.Checked ? "true" : "false"));
            }

            // [BatchGrid] & [AlarmGrid]
            foreach (DataGridViewRow row in _gridBatchCols.Rows)
            {
                if (row.IsNewRow) continue;
                var key = Convert.ToString(row.Cells["Key"].Value)?.Trim();
                if (string.IsNullOrEmpty(key)) continue;
                bool vis = row.Cells["Visible"].Value is bool b && b;
                string cap = Convert.ToString(row.Cells["Caption"].Value)?.Trim() ?? "";
                string wid = Convert.ToString(row.Cells["Width"].Value)?.Trim() ?? "120";
                updates.Add(("BatchGrid", "Show" + key, vis ? "true" : "false"));
                updates.Add(("BatchGrid", key + "Caption", cap));
                updates.Add(("BatchGrid", key + "Width", wid));
            }

            foreach (DataGridViewRow row in _gridAlarmCols.Rows)
            {
                if (row.IsNewRow) continue;
                var key = Convert.ToString(row.Cells["Key"].Value)?.Trim();
                if (string.IsNullOrEmpty(key)) continue;
                bool vis = row.Cells["Visible"].Value is bool b && b;
                string cap = Convert.ToString(row.Cells["Caption"].Value)?.Trim() ?? "";
                string wid = Convert.ToString(row.Cells["Width"].Value)?.Trim() ?? "100";
                updates.Add(("AlarmGrid", "Show" + key, vis ? "true" : "false"));
                updates.Add(("AlarmGrid", key + "Caption", cap));
                updates.Add(("AlarmGrid", key + "Width", wid));
            }

            // Dynamic [TrendCharts]

            string globalTrendSource = string.IsNullOrWhiteSpace(_comboTrendDataSource?.Text) ? "Auto" : _comboTrendDataSource.Text.Trim();

            updates.Add(("Report", "TrendDataSource", globalTrendSource));

            updates.Add(("TrendCharts", "TrendDataSource", globalTrendSource));

            updates.Add(("TrendCharts", "ChartCount", _dynamicTrendCharts.Count.ToString()));

            for (int i = 0; i < _dynamicTrendCharts.Count; i++)

            {

                int num = i + 1;

                var c = _dynamicTrendCharts[i];

                updates.Add(("TrendCharts", $"Chart{num}_Title", c.Title));

                updates.Add(("TrendCharts", $"Chart{num}_Source", string.IsNullOrWhiteSpace(c.Source) ? "Auto" : c.Source));

                updates.Add(("TrendCharts", $"Chart{num}_Tags", string.Join(", ", c.Tags)));

                updates.Add(("TrendCharts", $"Chart{num}_YAxisTitle", c.YAxisTitle));

                updates.Add(("TrendCharts", $"Chart{num}_Height", ((int)c.Height).ToString()));

                updates.Add(("TrendCharts", $"Chart{num}_PageBreak", c.PageBreakBefore ? "true" : "false"));

            }



            // Parse TagDescriptions

            var tagDescLines = _memoTagDescriptions.Text.Replace("\r\n", "\n").Split('\n');

            foreach (var td in tagDescLines)

            {

                var eq = td.IndexOf('=');

                if (eq > 0)

                {

                    var k = td.Substring(0, eq).Trim();

                    var v = td.Substring(eq + 1).Trim();

                    if (!string.IsNullOrEmpty(k))

                        updates.Add(("TagDescriptions", k, v));

                }

            }



                        foreach (var kv in _discoveredWinCcTags)

            {

                updates.Add(("WinCcArchiveTags", kv.Key.ToString(), kv.Value));

            }



            return UpdateIniContent(baseText, updates);

        }



        private static string FormatMultiLineQuery(string rawQuery)

        {

            if (string.IsNullOrWhiteSpace(rawQuery)) return string.Empty;

            var lines = rawQuery.Replace("\r\n", "\n").Split('\n')

                .Select(l => l.Trim())

                .Where(l => l.Length > 0)

                .ToList();



            if (lines.Count <= 1) return lines.FirstOrDefault() ?? string.Empty;

            return string.Join(" \\r\\n         ", lines);

        }



        private static string UpdateIniContent(string content, List<(string Section, string Key, string Value)> updates)

        {

            var lines = new List<string>(content.Replace("\r\n", "\n").Split('\n'));

            var grouped = updates.GroupBy(u => u.Section, StringComparer.OrdinalIgnoreCase);



            foreach (var grp in grouped)

            {

                var sectionName = grp.Key;

                int sectionHeaderIndex = -1;

                int nextSectionIndex = -1;



                for (int i = 0; i < lines.Count; i++)

                {

                    var trimmed = lines[i].Trim();

                    if (trimmed.StartsWith("[") && trimmed.EndsWith("]"))

                    {

                        var sec = trimmed.Substring(1, trimmed.Length - 2).Trim();

                        if (sec.Equals(sectionName, StringComparison.OrdinalIgnoreCase))

                        {

                            sectionHeaderIndex = i;

                        }

                        else if (sectionHeaderIndex != -1)

                        {

                            nextSectionIndex = i;

                            break;

                        }

                    }

                }



                if (sectionHeaderIndex == -1)

                {

                    lines.Add("");

                    lines.Add($"[{sectionName}]");

                    foreach (var item in grp)

                    {

                        lines.Add($"{item.Key} = {item.Value}");

                    }

                }

                else

                {

                    int scanEnd = nextSectionIndex != -1 ? nextSectionIndex : lines.Count;

                    foreach (var item in grp)

                    {

                        bool found = false;

                        for (int i = sectionHeaderIndex + 1; i < scanEnd; i++)

                        {

                            var line = lines[i].Trim();

                            if (line.StartsWith(";") || line.StartsWith("#")) continue;



                            var eq = line.IndexOf('=');

                            if (eq > 0)

                            {

                                var key = line.Substring(0, eq).Trim();

                                if (key.Equals(item.Key, StringComparison.OrdinalIgnoreCase))

                                {

                                    while (i + 1 < scanEnd && lines[i].TrimEnd().EndsWith("\\"))

                                    {

                                        lines.RemoveAt(i + 1);

                                        scanEnd--;

                                        if (nextSectionIndex != -1) nextSectionIndex--;

                                    }



                                    lines[i] = $"{item.Key} = {item.Value}";

                                    found = true;

                                    break;

                                }

                            }

                        }



                        if (!found)

                        {

                            lines.Insert(scanEnd, $"{item.Key} = {item.Value}");

                            scanEnd++;

                            if (nextSectionIndex != -1) nextSectionIndex++;

                        }

                    }

                }

            }



            return string.Join("\r\n", lines);

        }



        private void ConfigureDateEdit(DateEdit edit)

        {

            string fmt = _txtDateTimeFormat.Text?.Trim();

            if (string.IsNullOrWhiteSpace(fmt)) fmt = "dd.MM.yyyy HH:mm:ss";

            edit.Properties.DisplayFormat.FormatType = FormatType.DateTime;

            edit.Properties.DisplayFormat.FormatString = fmt;

            edit.Properties.EditFormat.FormatType = FormatType.DateTime;

            edit.Properties.EditFormat.FormatString = fmt;

            edit.Properties.EditMask = fmt;

            edit.Properties.UseMaskAsDisplayFormat = true;

            edit.Properties.CalendarTimeEditing = DefaultBoolean.True;

            edit.Properties.CalendarView = DevExpress.XtraEditors.Repository.CalendarView.Classic;

        }



        private void BrowseWinCcArchiveTags()

        {

            var conn = !string.IsNullOrWhiteSpace(_txtWinCcArchiveConn.Text)

                ? _txtWinCcArchiveConn.Text.Trim()

                : _txtCcsConn.Text.Trim();



            string currentTagIds = _txtWinCcTagIds.Text.Trim();



            string testFromStr = _dtWinCcTestFrom.DateTime != DateTime.MinValue

                ? _dtWinCcTestFrom.DateTime.ToString("yyyy-MM-dd HH:mm:ss")

                : "2026-09-01 00:00:00";

            string testToStr = _dtWinCcTestTo.DateTime != DateTime.MinValue

                ? _dtWinCcTestTo.DateTime.ToString("yyyy-MM-dd HH:mm:ss")

                : "2026-09-01 01:00:00";

            string lsName = !string.IsNullOrWhiteSpace(_txtWinCcLinkedServer.Text)

                ? _txtWinCcLinkedServer.Text.Trim()

                : "LnkRtDb_WinCCOLEDB";

            string timestep = !string.IsNullOrWhiteSpace(_txtWinCcTimestep.Text)

                ? _txtWinCcTimestep.Text.Trim()

                : "TIMESTEP=60,2";

            int aggMode = Convert.ToInt32(_spinWinCcAggMode.Value);

            string dtFmt = _txtDateTimeFormat.Text?.Trim();

            if (string.IsNullOrWhiteSpace(dtFmt)) dtFmt = "dd.MM.yyyy HH:mm:ss";

            using (var dlg = new WinCcArchiveTagSelectorForm(

                conn, currentTagIds, _discoveredWinCcTags,

                testFromStr, testToStr, lsName, timestep, aggMode, dtFmt))

            {

                if (dlg.ShowDialog(this) == DialogResult.OK)

                {

                    // DIRECTLY SAVE SELECTED TAG IDS INTO TEXTBOX AND INI STATE

                    string selectedTagIds = dlg.SelectedTagIds;

                    _txtWinCcTagIds.Text = selectedTagIds;



                    if (!string.IsNullOrWhiteSpace(dlg.CurrentConnectionString))

                    {

                        _txtWinCcArchiveConn.Text = dlg.CurrentConnectionString;

                    }



                    if (!string.IsNullOrWhiteSpace(dlg.SelectedTestTimeBegin) &&

                        DateTime.TryParse(dlg.SelectedTestTimeBegin, out var parsedFrom))

                    {

                        _dtWinCcTestFrom.DateTime = parsedFrom;

                    }



                    if (!string.IsNullOrWhiteSpace(dlg.SelectedTestTimeEnd) &&

                        DateTime.TryParse(dlg.SelectedTestTimeEnd, out var parsedTo))

                    {

                        _dtWinCcTestTo.DateTime = parsedTo;

                    }



                    foreach (var kv in dlg.DiscoveredValueIdToName)

                    {

                        _discoveredWinCcTags[kv.Key] = kv.Value;

                    }



                    int count = selectedTagIds.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries).Length;

                    _lblTestWinCcStatus.Text = $"Selected {count} tag(s): {selectedTagIds}. Click 'Save && Apply' or 'Save' to commit to INI.";

                    _isDirty = true;

                }

            }

        }



        private async Task TestWinCcDataFetchAsync()

        {

            var connStr = !string.IsNullOrWhiteSpace(_txtWinCcArchiveConn.Text)

                ? _txtWinCcArchiveConn.Text.Trim()

                : _txtCcsConn.Text.Trim();



            if (string.IsNullOrWhiteSpace(connStr))

            {

                XtraMessageBox.Show("Please specify a valid SQL connection string before testing data fetch.", "Connection String Required", MessageBoxButtons.OK, MessageBoxIcon.Warning);

                return;

            }



            string tagList = _txtWinCcTagIds?.Text?.Trim() ?? string.Empty;



            if (string.IsNullOrWhiteSpace(tagList))

            {

                XtraMessageBox.Show("No Tag ValueIDs configured. Please enter or browse tag IDs first.", "No Tags Selected", MessageBoxButtons.OK, MessageBoxIcon.Information);

                return;

            }



            DateTime fromLocal = _dtWinCcTestFrom.DateTime != DateTime.MinValue ? _dtWinCcTestFrom.DateTime : DateTime.Now.AddHours(-1);

            DateTime toLocal = _dtWinCcTestTo.DateTime != DateTime.MinValue ? _dtWinCcTestTo.DateTime : DateTime.Now;



            if (fromLocal > toLocal)

            {

                var tmp = fromLocal;

                fromLocal = toLocal;

                toLocal = tmp;

            }



            var fromUtc = fromLocal.Kind == DateTimeKind.Utc ? fromLocal : fromLocal.ToUniversalTime();

            var toUtc = toLocal.Kind == DateTimeKind.Utc ? toLocal : toLocal.ToUniversalTime();

            string timeBeginStr = fromUtc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

            string timeEndStr = toUtc.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);



            string timestep = !string.IsNullOrWhiteSpace(_txtWinCcTimestep.Text)

                ? _txtWinCcTimestep.Text.Trim()

                : $"TIMESTEP={(_spinWinCcInterval.Value > 0 ? _spinWinCcInterval.Value : 60)},2";

            int aggMode = Convert.ToInt32(_spinWinCcAggMode.Value);

            string lsName = !string.IsNullOrWhiteSpace(_txtWinCcLinkedServer.Text)

                ? _txtWinCcLinkedServer.Text.Trim()

                : "LnkRtDb_WinCCOLEDB";



            _btnTestWinCcFetch.Enabled = false;

            _lblTestWinCcStatus.Text = $"Fetching data for tags '{tagList}' ({fromLocal:yyyy-MM-dd HH:mm:ss} to {toLocal:yyyy-MM-dd HH:mm:ss} Local)...";

            Cursor = Cursors.WaitCursor;



            var sw = Stopwatch.StartNew();



            try

            {

                var rows = await Task.Run(() =>

                {

                    var result = new List<WinCcArchiveDataPreviewForm.ArchivePreviewRow>();

                    const string sql = @"

EXEC [dbo].[CC_SP_ReadTags]

      @List = @pList,

      @TimeBegin = @pTimeBegin,

      @TimeEnd = @pTimeEnd,

      @WHEREClause = DEFAULT,

      @ORDERBYClause = N'TimeStamp ASC',

      @Timestep = @pTimestep,

      @Aggregationmode = @pAggMode,

      @SymDataSource = DEFAULT,

      @SymCatalog = DEFAULT,

      @LS_Name = @pLsName;";



                    using (var conn = new SqlConnection(connStr))

                    {

                        conn.Open();



                        // Auto-resolve missing tag names from dbo.Archive

                        var missingIds = new List<int>();

                        foreach (var part in tagList.Split(new[] { ';', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries))

                        {

                            if (int.TryParse(part.Trim(), out var vid) &&

                                (!_discoveredWinCcTags.ContainsKey(vid) || string.IsNullOrWhiteSpace(_discoveredWinCcTags[vid])))

                            {

                                missingIds.Add(vid);

                            }

                        }



                        if (missingIds.Count > 0)

                        {

                            try

                            {

                                var idListStr = string.Join(",", missingIds);

                                using (var nameCmd = new SqlCommand($"SELECT ValueID, ValueName FROM dbo.Archive WHERE ValueID IN ({idListStr})", conn))

                                {

                                    nameCmd.CommandTimeout = 15;

                                    using (var nameReader = nameCmd.ExecuteReader())

                                    {

                                        while (nameReader.Read())

                                        {

                                            if (int.TryParse(nameReader["ValueID"]?.ToString(), out var foundId))

                                            {

                                                var vName = nameReader["ValueName"]?.ToString();

                                                if (!string.IsNullOrWhiteSpace(vName))

                                                {

                                                    _discoveredWinCcTags[foundId] = vName.Trim();

                                                }

                                            }

                                        }

                                    }

                                }

                            }

                            catch

                            {

                                // Graceful fallback

                            }

                        }



                        using (var cmd = new SqlCommand(sql, conn))

                        {

                            cmd.CommandTimeout = 45;

                            cmd.Parameters.Add(new SqlParameter("@pList", SqlDbType.NVarChar) { Value = tagList });

                            cmd.Parameters.Add(new SqlParameter("@pTimeBegin", SqlDbType.NVarChar) { Value = timeBeginStr });

                            cmd.Parameters.Add(new SqlParameter("@pTimeEnd", SqlDbType.NVarChar) { Value = timeEndStr });

                            cmd.Parameters.Add(new SqlParameter("@pTimestep", SqlDbType.NVarChar) { Value = timestep });

                            cmd.Parameters.Add(new SqlParameter("@pAggMode", SqlDbType.Int) { Value = aggMode });

                            cmd.Parameters.Add(new SqlParameter("@pLsName", SqlDbType.NVarChar) { Value = lsName });



                            using (var r = cmd.ExecuteReader())

                            {

                                while (r.Read())

                                {

                                    int valId = 0;

                                    var vidObj = r["ValueID"];

                                    if (vidObj != null && vidObj != DBNull.Value)

                                        int.TryParse(vidObj.ToString(), out valId);



                                    string tagName = $"Tag_{valId}";

                                    if (_discoveredWinCcTags.TryGetValue(valId, out var mappedName) && !string.IsNullOrWhiteSpace(mappedName))

                                        tagName = mappedName;



                                    string timeLocalStr = string.Empty;

                                    string timeUtcStr = string.Empty;

                                    var tsObj = r["Timestamp"];

                                    string dtFmt = _txtDateTimeFormat.Text?.Trim();

                                    if (string.IsNullOrWhiteSpace(dtFmt)) dtFmt = "dd.MM.yyyy HH:mm:ss";

                                    if (tsObj is DateTime dt)

                                    {

                                        var local = dt.Kind == DateTimeKind.Utc ? dt.ToLocalTime() : DateTime.SpecifyKind(dt, DateTimeKind.Utc).ToLocalTime();

                                        timeLocalStr = local.ToString(dtFmt, CultureInfo.InvariantCulture);

                                        timeUtcStr = dt.ToString(dtFmt, CultureInfo.InvariantCulture);

                                    }

                                    else if (tsObj != null && tsObj != DBNull.Value)

                                    {

                                        if (DateTime.TryParse(tsObj.ToString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var pDt))

                                        {

                                            timeLocalStr = pDt.ToLocalTime().ToString(dtFmt, CultureInfo.InvariantCulture);

                                            timeUtcStr = pDt.ToString(dtFmt, CultureInfo.InvariantCulture);

                                        }

                                        else

                                        {

                                            timeLocalStr = tsObj.ToString() ?? "";

                                        }

                                    }



                                    double val = 0.0;

                                    var rvObj = r["RealValue"];

                                    if (rvObj != null && rvObj != DBNull.Value)

                                    {

                                        double.TryParse(rvObj.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out val);

                                    }



                                    int quality = 0;

                                    var qObj = r["Quality"];

                                    if (qObj != null && qObj != DBNull.Value) int.TryParse(qObj.ToString(), out quality);



                                    int flags = 0;

                                    var fObj = r["Flags"];

                                    if (fObj != null && fObj != DBNull.Value) int.TryParse(fObj.ToString(), out flags);



                                    result.Add(new WinCcArchiveDataPreviewForm.ArchivePreviewRow

                                    {

                                        TimeLocal = timeLocalStr,

                                        TimeUtc = timeUtcStr,

                                        ValueID = valId,

                                        TagName = tagName,

                                        Value = val,

                                        Quality = quality,

                                        Flags = flags

                                    });

                                }

                            }

                        }

                    }

                    return result;

                });



                sw.Stop();



                _lblTestWinCcStatus.Text = $"Done! Retrieved {rows.Count} record(s) in {sw.ElapsedMilliseconds}ms. Window: {fromLocal:yyyy-MM-dd HH:mm} - {toLocal:yyyy-MM-dd HH:mm}";



                string header = $"Data Fetch Result: {rows.Count} Sample(s) Retrieved in {sw.ElapsedMilliseconds}ms";

                string details = $"Tags: {tagList} | Window (Local): {fromLocal:yyyy-MM-dd HH:mm:ss} to {toLocal:yyyy-MM-dd HH:mm:ss} | (UTC): {timeBeginStr} to {timeEndStr}";



                using (var dlg = new WinCcArchiveDataPreviewForm("WinCC Archive Data Fetch Preview", header, details, rows))

                {

                    dlg.ShowDialog(this);

                }

            }

            catch (Exception ex)

            {

                sw.Stop();

                _lblTestWinCcStatus.Text = $"Fetch failed ({sw.ElapsedMilliseconds}ms): {ex.Message}";

                XtraMessageBox.Show(

                    $"Error executing dbo.CC_SP_ReadTags:\r\n\r\n{ex.Message}\r\n\r\n" +

                    "Please check:\r\n" +

                    "1. Is the runtime database active and accessible?\r\n" +

                    "2. Is Linked Server 'LnkRtDb_WinCCOLEDB' configured on this SQL Server?\r\n" +

                    "3. Are the requested ValueIDs valid in dbo.Archive?",

                    "Data Fetch Error",

                    MessageBoxButtons.OK,

                    MessageBoxIcon.Error);

            }

            finally

            {

                _btnTestWinCcFetch.Enabled = true;

                Cursor = Cursors.Default;

            }

        }





        private static Color ParseColor(string hex)

        {

            try

            {

                if (string.IsNullOrWhiteSpace(hex)) return Color.Black;

                if (!hex.StartsWith("#")) hex = "#" + hex;

                return ColorTranslator.FromHtml(hex);

            }

            catch { return Color.Black; }

        }



        private static string ColorToHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    }

}

