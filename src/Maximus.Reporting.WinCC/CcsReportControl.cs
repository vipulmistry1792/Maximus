using System;

using System.Globalization;



using System.Collections.Generic;



using System.ComponentModel;



using System.Drawing;



using System.IO;



using System.Linq;



using System.Runtime.InteropServices;



using System.Threading;



using System.Threading.Tasks;



using System.Windows.Forms;



using Maximus.Reporting.WinCC.Configuration;



using Maximus.Reporting.WinCC.Data;



using Maximus.Reporting.WinCC.Reports;



using Maximus.Reporting.WinCC.Security;



using Maximus.Reporting.WinCC.Services;



using Maximus.Reporting.WinCC.UI;



using DevExpress.XtraBars;



using DevExpress.XtraBars.Ribbon;



using DevExpress.XtraEditors;



using DevExpress.XtraEditors.Controls;



using DevExpress.XtraGrid;



using DevExpress.XtraGrid.Views.Grid;



using DevExpress.XtraPrinting;



using DevExpress.XtraReports.UI;



using DevExpress.XtraReports.UserDesigner;



using Maximus.Reporting.WinCC.UI;



namespace Maximus.Reporting.WinCC



{



    /// <summary>



    /// WinCC-embeddable UserControl that mirrors the Maximus.Reporting.Desktop application



    /// shell: DevExpress Ribbon with three pages (Batch Reports, Alarms, Audit), a



    /// tabbed workspace (Batches grid, Alarms grid), a filter panel over the batches



    /// grid, and a status bar. All actions match the desktop reporter one-for-one, so



    /// operators trained on the desktop tool need no retraining when they use this



    /// inside WinCC.



    ///



    /// <para>Configuration lives in <c>Maximus.Reporting.WinCC.ini</c>. Nothing on the



    /// WinCC property page.</para>



    /// </summary>



    [ComVisible(true)]



    [Guid("4C53524E-0002-0002-0001-436353526570")]



    [ClassInterface(ClassInterfaceType.AutoDual)]



    [ToolboxItem(true)]



    [Description("CCS Batch/Alarm/Audit report shell for WinCC embedding — Ribbon UI, DevExpress-backed.")]



    public sealed class CcsReportControl : UserControl



    {



        private readonly CancellationTokenSource _cts = new CancellationTokenSource();



        private readonly WinCcUserContext _user = new WinCcUserContext();







        // ── state ──────────────────────────────────────────────────────────────



        private WinCcConfig? _config;



        private WinCcReportServices? _services;



        private string _configPath = string.Empty;



        private AlarmReportModel? _alarmModel;



        private AuditReportModel? _auditModel;







        // ── UI ─────────────────────────────────────────────────────────────────



        private RibbonControl _ribbon = null!;



        private RibbonStatusBar _statusBar = null!;



        private BarStaticItem _status = null!;



        private RibbonPage _batchPage = null!;



        private RibbonPage _alarmPage = null!;



        private RibbonPage _auditPage = null!;



        private RibbonPage _designerPage = null!;



        private BarButtonItem _designerUnlockBtn = null!;



        private BarButtonItem _hiddenConfigBtn = null!;



        private RibbonPageGroup _designGroup = null!;



        private RibbonPageGroup _crystalGroup = null!;







        private BarButtonItem _checkedByButton = null!;



        private BarButtonItem _approvedByButton = null!;



        // ─────────────────────────────────────────────────────────────



        // Report permission buttons



        // ─────────────────────────────────────────────────────────────







        // Batch



        private BarButtonItem _batchPreviewButton = null!;



        private BarButtonItem _batchPrintButton = null!;



        private BarButtonItem _batchExportButton = null!;







        // Alarm



        private BarButtonItem _alarmPreviewButton = null!;



        private BarButtonItem _alarmPrintButton = null!;



        private BarButtonItem _alarmExportButton = null!;



        private PanelControl _workspace = null!;



        // Audit



        private BarButtonItem _auditPreviewButton = null!;



        private BarButtonItem _auditPrintButton = null!;



        private BarButtonItem _auditExportButton = null!;



        private GridControl _auditGrid = null!;



        private GridView _auditView = null!;



        private ComboBoxEdit _recipeCombo = null!;



        private DateEdit _fromDate = null!;



        private DateEdit _toDate = null!;



        private TextEdit _search = null!;







        private GridControl _grid = null!;



        private GridView _view = null!;



        private GridControl _alarmGrid = null!;



        private GridView _alarmView = null!;







        public CcsReportControl()



        {



            BuildUi();



            HandleCreated += async (_, _) =>



            {



                //if (LoadConfig())



                //{



                //    ApplyFilterDefaults();



                //    ApplySignOffLabels();



                //    ApplyUiOptions();



                //    SetStatus($"Ready \u00B7 INI {_configPath}");



                //    await LoadBatchesAsync().ConfigureAwait(true);



                //}



                if (LoadConfig())



                {



                    ApplyFilterDefaults();



                    ApplySignOffLabels();



                    ApplyUiOptions();







                    ApplyReportPermissions();







                    SetStatus($"Ready · INI {_configPath}");







                    if (IsBatchTabVisible)



                    {



                        await LoadBatchesAsync().ConfigureAwait(true);



                    }



                }



            };



        }







        // ═══════════════════════════════════════════════════════════════════════



        //  Optional COM API



        // ═══════════════════════════════════════════════════════════════════════







        [Category("CCS · Config")]



        [Description("Optional override for the INI path. Leave blank for the standard search order.")]



        [DefaultValue("")]



        public string IniPath { get; set; } = string.Empty;







        // ─── WinCC user integration ────────────────────────────────────────────



        // Bind these properties in the WinCC picture to the built-in tags



        // @CurrentUser and @CurrentUserName, plus a small VBScript that pushes



        // the current user's group id (from HMIRuntime.Tags) into these props.



        // No credentials cross the boundary: WinCC has already authenticated.







        [Category("CCS · WinCC user")]



        [Description("The current WinCC operator name — bind to @CurrentUser in the picture.")]



        [DefaultValue("")]



        public string CurrentUser



        {



            get => _user.UserName;



            set



            {



                _user.UserName = value ?? string.Empty;



                UpdateSignOffButtons();



                UpdateReportPermissionButtons();



            }



        }







        [Category("CCS · WinCC user")]



        [Description("Master switch for the electronic-signature workflow. Bind to a WinCC internal tag or set true from the property page.")]



        [DefaultValue(false)]



        public bool ESignatureEnabled



        {



            get => _user.ESignatureEnabled;



            set



            {



                _user.ESignatureEnabled = value;



                UpdateSignOffButtons();



            }



        }







        [Category("CCS · WinCC user")]



        [Description("WinCC group id of the current operator. Bind via a VBScript action that reads the operator's group.")]



        [DefaultValue(0)]



        public int CurrentUserGroupId



        {



            get => _user.CurrentUserGroupId;



            set



            {



                _user.CurrentUserGroupId = value;



                UpdateSignOffButtons();



            }



        }







        [Category("CCS · WinCC user")]



        [Description("WinCC group id allowed to sign 'Checked By'.")]



        [DefaultValue(0)]



        public int CheckedByGroupId



        {



            get => _user.CheckedByGroupId;



            set



            {



                _user.CheckedByGroupId = value;



                UpdateSignOffButtons();



            }



        }







        [Category("CCS · WinCC user")]



        [Description("WinCC group id allowed to sign 'Approved By'. Must differ from CheckedByGroupId.")]



        [DefaultValue(0)]



        public int ApprovedByGroupId



        {



            get => _user.ApprovedByGroupId;



            set



            {



                _user.ApprovedByGroupId = value;



                UpdateSignOffButtons();



            }



        }



        // ============================================================



        // WinCC Report Permissions



        // ============================================================







        // -------------------------



        // Batch



        // -------------------------







        [Category("CCS · WinCC rights")]



        [Description("WinCC right: access to Batch Reports.")]



        [DefaultValue(false)]



        public bool BatchEnabled



        {



            get => _user.BatchEnabled;



            set



            {



                _user.BatchEnabled = value;



                UpdateReportPermissionButtons();



            }



        }







        [Category("CCS · WinCC rights")]



        [Description("WinCC right: Batch Report Preview.")]



        [DefaultValue(false)]



        public bool BatchPreviewRight



        {



            get => _user.BatchPreviewRight;



            set



            {



                _user.BatchPreviewRight = value;



                UpdateReportPermissionButtons();



            }



        }







        [Category("CCS · WinCC rights")]



        [Description("WinCC right: Batch Report Print.")]



        [DefaultValue(false)]



        public bool BatchPrintRight



        {



            get => _user.BatchPrintRight;



            set



            {



                _user.BatchPrintRight = value;



                UpdateReportPermissionButtons();



            }



        }







        [Category("CCS · WinCC rights")]



        [Description("WinCC right: Batch Report Export.")]



        [DefaultValue(false)]



        public bool BatchExportRight



        {



            get => _user.BatchExportRight;



            set



            {



                _user.BatchExportRight = value;



                UpdateReportPermissionButtons();



            }



        }











        // -------------------------



        // Alarm



        // -------------------------







        [Category("CCS · WinCC rights")]



        [Description("WinCC right: access to Alarm Reports.")]



        [DefaultValue(false)]



        public bool AlarmEnabled



        {



            get => _user.AlarmEnabled;



            set



            {



                _user.AlarmEnabled = value;



                UpdateReportPermissionButtons();



            }



        }







        [Category("CCS · WinCC rights")]



        [Description("WinCC right: Alarm Report Preview.")]



        [DefaultValue(false)]



        public bool AlarmPreviewRight



        {



            get => _user.AlarmPreviewRight;



            set



            {



                _user.AlarmPreviewRight = value;



                UpdateReportPermissionButtons();



            }



        }







        [Category("CCS · WinCC rights")]



        [Description("WinCC right: Alarm Report Print.")]



        [DefaultValue(false)]



        public bool AlarmPrintRight



        {



            get => _user.AlarmPrintRight;



            set



            {



                _user.AlarmPrintRight = value;



                UpdateReportPermissionButtons();



            }



        }







        [Category("CCS · WinCC rights")]



        [Description("WinCC right: Alarm Report Export.")]



        [DefaultValue(false)]



        public bool AlarmExportRight



        {



            get => _user.AlarmExportRight;



            set



            {



                _user.AlarmExportRight = value;



                UpdateReportPermissionButtons();



            }



        }











        // -------------------------



        // Audit



        // -------------------------







        [Category("CCS · WinCC rights")]



        [Description("WinCC right: access to Audit Reports.")]



        [DefaultValue(false)]



        public bool AuditEnabled



        {



            get => _user.AuditEnabled;



            set



            {



                _user.AuditEnabled = value;



                UpdateReportPermissionButtons();



            }



        }







        [Category("CCS · WinCC rights")]



        [Description("WinCC right: Audit Report Preview.")]



        [DefaultValue(false)]



        public bool AuditPreviewRight



        {



            get => _user.AuditPreviewRight;



            set



            {



                _user.AuditPreviewRight = value;



                UpdateReportPermissionButtons();



            }



        }







        [Category("CCS · WinCC rights")]



        [Description("WinCC right: Audit Report Print.")]



        [DefaultValue(false)]



        public bool AuditPrintRight



        {



            get => _user.AuditPrintRight;



            set



            {



                _user.AuditPrintRight = value;



                UpdateReportPermissionButtons();



            }



        }







        [Category("CCS · WinCC rights")]



        [Description("WinCC right: Audit Report Export.")]



        [DefaultValue(false)]



        public bool AuditExportRight



        {



            get => _user.AuditExportRight;



            set



            {



                _user.AuditExportRight = value;



                UpdateReportPermissionButtons();



            }



        }



        public void ReloadConfig()



        {



            _config = null;



            _services = null;



            LoadConfig();



        }







        // ═══════════════════════════════════════════════════════════════════════



        //  UI construction — matches MainForm.BuildUi()



        // ═══════════════════════════════════════════════════════════════════════







        private void BuildUi()



        {



            SuspendLayout();



            BackColor = Color.White;



            Dock = DockStyle.Fill;

            AutoScaleMode = AutoScaleMode.Dpi;

            MinimumSize = new Size(400, 250);







            _ribbon = new RibbonControl



            {



                RibbonStyle = RibbonControlStyle.Office2019,



                // Big-touch mode. Every RibbonItemStyles.Large button paints as a



                // 96 px+ tile with a full-size caption underneath — same effect as



                // WinCC native push buttons, no cluttered "Simplified" ribbon row.



                CommandLayout = CommandLayout.Classic,



                ShowApplicationButton = DevExpress.Utils.DefaultBoolean.False,



                ShowExpandCollapseButton = DevExpress.Utils.DefaultBoolean.False,



                ShowQatLocationSelector = false,



                ToolbarLocation = RibbonQuickAccessToolbarLocation.Hidden,



                RibbonCaptionAlignment = RibbonCaptionAlignment.Center,



            };







            // Enlarge the ribbon fonts globally — buttons and page tabs both



            // pick these up.



            //_ribbon.Appearance.ItemsFont = new Font("Segoe UI", 12F, FontStyle.Bold);



            //_ribbon.Appearance.ItemsHoverFont = new Font("Segoe UI", 12F, FontStyle.Bold);



            //_ribbon.Appearance.Options.UseFont = true;



            _ribbon.PageHeaderItemLinks.GetType(); // touch to avoid CS0219 in stripped builds







            BuildBatchPage(_ribbon);



            BuildAlarmPage(_ribbon);



            BuildAuditPage(_ribbon);



            BuildDesignerPage(_ribbon);



            _ribbon.SelectedPageChanged += Ribbon_SelectedPageChanged;



            _statusBar = new RibbonStatusBar { Ribbon = _ribbon };



            _status = new BarStaticItem { Caption = "Ready" };



            _status.Appearance.Font = new Font("Segoe UI", 10F, FontStyle.Regular);



            _status.Appearance.Options.UseFont = true;



            _ribbon.Items.Add(_status);



            _statusBar.ItemLinks.Add(_status);



            // Right-side bottom designer & administrative tools unlock button (password protected)

            _designerUnlockBtn = new BarButtonItem

            {

                Caption = "\u270E",

                Hint = "Unlock Report Designer & Tools (Password Protected)",

                Alignment = BarItemLinkAlignment.Left

            };

            _designerUnlockBtn.ItemAppearance.Normal.Font = new Font("Segoe UI Symbol", 10F, FontStyle.Regular);

            _designerUnlockBtn.ItemAppearance.Normal.Options.UseFont = true;

            _designerUnlockBtn.ItemClick += (_, __) => PromptToggleDesignerUnlock();

            _ribbon.Items.Add(_designerUnlockBtn);

            _statusBar.ItemLinks.Add(_designerUnlockBtn);



            // Right-side bottom hidden configuration button (password protected)

            _hiddenConfigBtn = new BarButtonItem

            {

                Caption = "\u2699",

                Hint = "System Configuration (Password Protected)",

                Alignment = BarItemLinkAlignment.Left

            };

            _hiddenConfigBtn.ItemAppearance.Normal.Font = new Font("Segoe UI Symbol", 10F, FontStyle.Regular);

            _hiddenConfigBtn.ItemAppearance.Normal.Options.UseFont = true;

            _hiddenConfigBtn.ItemClick += (_, __) => PromptEditIniConfig();

            _ribbon.Items.Add(_hiddenConfigBtn);

            _statusBar.ItemLinks.Add(_hiddenConfigBtn);



            _statusBar.MouseDoubleClick += (s, e) =>

            {

                if (e.X >= _statusBar.Width - 90)

                {

                    PromptEditIniConfig();

                }

            };



            UpdateDesignerUnlockButton();







            //BuildWorkspace();







            //Controls.Add(_statusBar);



            //Controls.Add(_ribbon);







            //_ribbon.SelectedPage = _batchPage;







            //ResumeLayout();



            BuildWorkspace();







            Controls.Add(_statusBar);



            Controls.Add(_ribbon);







            _ribbon.SelectedPage = _batchPage;







            // Build initial workspace



            BuildBatchWorkspace();







            ResumeLayout();



        }



        private void BuildInitialWorkspace()



        {



            if (IsBatchTabVisible)



            {



                _ribbon.SelectedPage = _batchPage;



                BuildBatchWorkspace();



            }



            else if (IsAlarmTabVisible)



            {



                _ribbon.SelectedPage = _alarmPage;



                BuildAlarmWorkspace();



            }



            else if (IsAuditTabVisible)



            {



                _ribbon.SelectedPage = _auditPage;



                BuildAuditWorkspace();



            }



            else



            {



                ClearWorkspace();



            }



        }



        private void Ribbon_SelectedPageChanged(object sender, EventArgs e)



        {



            if (_designerPage is not null && _ribbon.SelectedPage == _designerPage)



            {



                if (_grid is null)



                {



                    BuildBatchWorkspace();



                }



                return;



            }



            if (_ribbon.SelectedPage == _batchPage)



            {



                if (!IsBatchTabVisible)



                    return;







                BuildBatchWorkspace();



            }



            else if (_ribbon.SelectedPage == _alarmPage)



            {



                if (!IsAlarmTabVisible)



                    return;







                BuildAlarmWorkspace();



            }



            else if (_ribbon.SelectedPage == _auditPage)



            {



                if (!IsAuditTabVisible)



                    return;







                BuildAuditWorkspace();



            }



        }



        private bool IsBatchTabVisible => _user.BatchEnabled && (_config?.Report?.UI?.ShowBatchTab ?? true);
        private bool IsAlarmTabVisible => _user.AlarmEnabled && (_config?.Report?.UI?.ShowAlarmTab ?? true);
        private bool IsAuditTabVisible => _user.AuditEnabled && (_config?.Report?.UI?.ShowAuditTab ?? true);

        private void ApplyReportPermissions()



        {



            _batchPage.Visible = IsBatchTabVisible;



            _alarmPage.Visible = IsAlarmTabVisible;



            _auditPage.Visible = IsAuditTabVisible;







            UpdateReportPermissionButtons();



        }



        // ─── Batch page ────────────────────────────────────────────────────────







        private void BuildBatchPage(RibbonControl ribbon)



        {



            _batchPage = new RibbonPage("Batch Reports");



            ribbon.Pages.Add(_batchPage);







            var dataGroup = new RibbonPageGroup("Data");



            var reportGroup = new RibbonPageGroup("Report");



            var complianceGroup = new RibbonPageGroup("Compliance");



            _batchPage.Groups.AddRange(new[] { dataGroup, reportGroup, complianceGroup });







            dataGroup.ItemLinks.Add(AsyncButton(ribbon, "Refresh", LoadBatchesAsync));



            dataGroup.ItemLinks.Add(Button(ribbon, "Clear", ClearBatchSelection));







            //reportGroup.ItemLinks.Add(AsyncButton(ribbon, "Preview", PreviewAsync));



            //reportGroup.ItemLinks.Add(AsyncButton(ribbon, "Print", PrintAsync));



            //reportGroup.ItemLinks.Add(AsyncButton(ribbon, "Export PDF", () => ExportAsync(true)));



            _batchPreviewButton =



                AsyncButton(ribbon, "Preview", PreviewAsync);







            _batchPrintButton =



                AsyncButton(ribbon, "Print", PrintAsync);







            _batchExportButton =



                AsyncButton(ribbon, "Export PDF", () => ExportAsync(true));







            reportGroup.ItemLinks.Add(_batchPreviewButton);



            reportGroup.ItemLinks.Add(_batchPrintButton);



            reportGroup.ItemLinks.Add(_batchExportButton);



            _checkedByButton = Button(ribbon, "Checked By", () => _ = CheckSelectedBatchAsync());



            _approvedByButton = Button(ribbon, "Approved By", () => _ = ApproveSelectedBatchAsync());



            complianceGroup.ItemLinks.Add(_checkedByButton);



            complianceGroup.ItemLinks.Add(_approvedByButton);







            _designGroup = new RibbonPageGroup("Design") { Visible = false };



            _designGroup.ItemLinks.Add(Button(ribbon, "Report Designer", () =>



            {



                _designerPage.Visible = true;



                _ribbon.SelectedPage = _designerPage;



            }));



            _batchPage.Groups.Add(_designGroup);







            _crystalGroup = new RibbonPageGroup("Crystal Reports") { Visible = false };



            _crystalGroup.ItemLinks.Add(AsyncButton(ribbon, "Crystal Report", () => ExportAsync(true)));



            _crystalGroup.ItemLinks.Add(Button(ribbon, "Export Schema XSD", ExportSchemaOnly));



            _batchPage.Groups.Add(_crystalGroup);



        }



        private static void HidePreviewCommands(ReportPrintTool tool)
        {
            if (tool == null) return;
            try
            {
                var ps = tool.PrintingSystem;
                if (ps != null)
                {
                    ps.SetCommandVisibility(new[]
                    {
                        PrintingSystemCommand.Open,
                        PrintingSystemCommand.Save,
                        PrintingSystemCommand.Print,
                        PrintingSystemCommand.ExportFile
                    }, DevExpress.XtraPrinting.CommandVisibility.None);
                }
            }
            catch { }

            try
            {
                if (tool.PreviewRibbonForm is Form pf)
                {
                    pf.WindowState = FormWindowState.Maximized;
                    pf.StartPosition = FormStartPosition.CenterScreen;
                }
            }
            catch { }
        }

        private void ShowReportPreview(ReportPrintTool tool)
        {
            if (tool == null) return;
            HidePreviewCommands(tool);
            var lf = DevExpress.LookAndFeel.UserLookAndFeel.Default;
            try
            {
                tool.ShowRibbonPreviewDialog(this, lf);
            }
            catch
            {
                try
                {
                    tool.ShowRibbonPreviewDialog();
                }
                catch
                {
                    try
                    {
                        tool.ShowPreviewDialog(this, lf);
                    }
                    catch
                    {
                        tool.ShowPreviewDialog();
                    }
                }
            }
        }

        private void ShowReportPrint(ReportPrintTool tool)
        {
            if (tool == null) return;
            try
            {
                tool.PrintDialog(this);
            }
            catch
            {
                tool.PrintDialog();
            }
        }



        // ─── Alarm page ────────────────────────────────────────────────────────







        private DateTime? _alarmFrom;



        private DateTime? _alarmTo;







        private void BuildAlarmPage(RibbonControl ribbon)



        {



            _alarmPage = new RibbonPage("Alarms");



            ribbon.Pages.Add(_alarmPage);







            var scopeGroup = new RibbonPageGroup("Scope");



            var viewGroup = new RibbonPageGroup("View");



            var reportGroup = new RibbonPageGroup("Alarm Report");



            _alarmPage.Groups.AddRange(new[] { scopeGroup, viewGroup, reportGroup });







            scopeGroup.ItemLinks.Add(AsyncButton(ribbon, "Selected Batch", LoadAlarmsForBatchAsync));



            scopeGroup.ItemLinks.Add(AsyncButton(ribbon, "Date Range\u2026", LoadAlarmsForRangeAsync));







            viewGroup.ItemLinks.Add(AsyncButton(ribbon, "Refresh", RefreshAlarmsAsync));



            viewGroup.ItemLinks.Add(Button(ribbon, "Clear", ClearAlarms));







            //reportGroup.ItemLinks.Add(AsyncButton(ribbon, "Preview", AlarmReportPreviewAsync));



            //reportGroup.ItemLinks.Add(AsyncButton(ribbon, "Export PDF", () => ExportAlarmsAsync(true)));



            _alarmPreviewButton =



                AsyncButton(ribbon, "Preview", AlarmReportPreviewAsync);







            _alarmPrintButton =



                AsyncButton(ribbon, "Print", PrintAlarmAsync);







            _alarmExportButton =



                AsyncButton(ribbon, "Export PDF", () => ExportAlarmsAsync(true));







            reportGroup.ItemLinks.Add(_alarmPreviewButton);



            reportGroup.ItemLinks.Add(_alarmPrintButton);



            reportGroup.ItemLinks.Add(_alarmExportButton);



        }



        private async Task PrintAlarmAsync()



        {



            if (!_user.AlarmEnabled || !_user.AlarmPrintRight)



                return;







            try



            {



                var svc = EnsureServices();



                if (svc == null) return;







                if (!EnsureAlarms())



                    return;







                var report = svc.Factory.CreateAlarmReport(



                    _alarmModel!,



                    svc.AlarmReader.AlarmSourceDescription);







                using (var tool = new ReportPrintTool(report))
                {
                    ShowReportPrint(tool);
                }



            }



            catch (Exception ex)



            {



                ShowError("Alarm print failed", ex);



            }







            await Task.CompletedTask;



        }



        // ─── Audit page ────────────────────────────────────────────────────────







        private DateTime? _auditFrom;



        private DateTime? _auditTo;







        private void BuildAuditPage(RibbonControl ribbon)



        {



            _auditPage = new RibbonPage("Audit");



            ribbon.Pages.Add(_auditPage);







            var scopeGroup = new RibbonPageGroup("Scope");



            var viewGroup = new RibbonPageGroup("View");



            var reportGroup = new RibbonPageGroup("Audit Report");



            _auditPage.Groups.AddRange(new[] { scopeGroup, viewGroup, reportGroup });







            // Scope: opens the picker and REMEMBERS the range so the Preview /



            // Print / Export PDF buttons don't have to re-prompt every time.



            scopeGroup.ItemLinks.Add(AsyncButton(ribbon, "Date Range\u2026", PickAuditRangeAsync));







            viewGroup.ItemLinks.Add(AsyncButton(ribbon, "Refresh", RefreshAuditAsync));



            viewGroup.ItemLinks.Add(Button(ribbon, "Clear", ClearAudit));







            _auditPreviewButton =



                AsyncButton(ribbon, "Preview", AuditReportPreviewAsync);







            _auditPrintButton =



                AsyncButton(ribbon, "Print", PrintAuditAsync);







            _auditExportButton =



                AsyncButton(ribbon, "Export PDF", () => ExportAuditAsync(true));







            reportGroup.ItemLinks.Add(_auditPreviewButton);



            reportGroup.ItemLinks.Add(_auditPrintButton);



            reportGroup.ItemLinks.Add(_auditExportButton);



        }







        private async Task PickAuditRangeAsync()



        {



            using (var dlg = new AuditRangeForm(_config?.Report?.DateTimeFormat))



            {



                if (_auditFrom.HasValue && _auditTo.HasValue)



                    dlg.Preset(_auditFrom.Value, _auditTo.Value);



                if (dlg.ShowDialog(this) != DialogResult.OK) return;



                _auditFrom = dlg.FromLocal;



                _auditTo = dlg.ToLocal;



                var dtFmt = _config?.Report?.DateTimeFormat ?? "dd.MM.yyyy HH:mm:ss";

                SetStatus($"Audit range set \u00B7 {_auditFrom?.ToString(dtFmt)} \u2013 {_auditTo?.ToString(dtFmt)}");



            }



            await BuildAuditModelAsync().ConfigureAwait(true);



        }







        private async Task RefreshAuditAsync()



        {



            if (!_user.AuditEnabled) return;



            await BuildAuditModelAsync().ConfigureAwait(true);



        }







        private void ClearAudit()



        {



            _auditFrom = null;



            _auditTo = null;



            _auditModel = null;



            if (_auditGrid != null)



                _auditGrid.DataSource = new List<AuditRow>();



            SetStatus("Audit selection cleared.");



        }







        // ─── Workspace (tabs + grids + filter) ─────────────────────────────────







        //private void BuildWorkspace()



        //{



        //    _tabs = new XtraTabControl { Dock = DockStyle.Fill };



        //    //_tabs.Appearance.HeaderActive.Font = new Font("Segoe UI", 12F, FontStyle.Bold);



        //    //_tabs.Appearance.HeaderActive.Options.UseFont = true;



        //    //_tabs.Appearance.Header.Font = new Font("Segoe UI", 12F, FontStyle.Regular);



        //    //_tabs.Appearance.Header.Options.UseFont = true;



        //    //_tabs.AppearancePage.Header.Font = _tabs.Appearance.Header.Font;



        //    _tabs.AppearancePage.Header.Options.UseFont = true;







        //    _batchesTab = new XtraTabPage { Text = "Batches" };



        //    _grid = new GridControl { Dock = DockStyle.Fill };



        //    _view = new GridView(_grid);



        //    _grid.MainView = _view;



        //    _view.FocusedRowChanged += (_, _) => UpdateSignOffButtons();



        //    ConfigureGridView(_view);



        //    // _view.DoubleClick += async (_, _) => await PreviewAsync().ConfigureAwait(true);







        //    _batchesTab.Controls.Add(_grid);



        //    BuildFilterPanel(_batchesTab);







        //    _alarmsTab = new XtraTabPage { Text = "Alarms" };



        //    _alarmGrid = new GridControl { Dock = DockStyle.Fill };



        //    _alarmView = new GridView(_alarmGrid);



        //    _alarmGrid.MainView = _alarmView;



        //    ConfigureGridView(_alarmView);



        //    //_alarmView.DoubleClick += async (_, _) => await AlarmReportPreviewAsync().ConfigureAwait(true);



        //    _alarmsTab.Controls.Add(_alarmGrid);



        //    _auditTab = new XtraTabPage { Text = "Audit" };



        //    _auditGrid = new GridControl { Dock = DockStyle.Fill };



        //    _auditView = new GridView(_auditGrid);



        //    _auditGrid.MainView = _auditView;







        //    ConfigureGridView(_auditView);







        //    _auditTab.Controls.Add(_auditGrid);







        //    _tabs.TabPages.AddRange(new[]



        //    {



        //                    _batchesTab



        //    });



        //    Controls.Add(_tabs);



        //}



        //    private void BuildWorkspace()



        //    {



        //        _tabs = new XtraTabControl



        //        {



        //            Dock = DockStyle.Fill



        //        };







        //        _tabs.AppearancePage.Header.Options.UseFont = true;











        //        // ============================================================



        //        // BATCHES WORKSPACE



        //        // ============================================================







        //        _batchesTab = new XtraTabPage



        //        {



        //            Text = "Batches"



        //        };







        //        _grid = new GridControl



        //        {



        //            Dock = DockStyle.Fill



        //        };







        //        _view = new GridView(_grid);







        //        _grid.MainView = _view;







        //        _view.FocusedRowChanged += (_, _) =>



        //            UpdateSignOffButtons();







        //        ConfigureGridView(_view);







        //        _batchesTab.Controls.Add(_grid);







        //        // Batch filter panel



        //        BuildFilterPanel(_batchesTab);











        //        // ============================================================



        //        // ALARMS WORKSPACE



        //        // ============================================================







        //        _alarmsTab = new XtraTabPage



        //        {



        //            Text = "Alarms"



        //        };







        //        _alarmGrid = new GridControl



        //        {



        //            Dock = DockStyle.Fill



        //        };







        //        _alarmView = new GridView(_alarmGrid);







        //        _alarmGrid.MainView = _alarmView;







        //        ConfigureGridView(_alarmView);







        //        _alarmsTab.Controls.Add(_alarmGrid);











        //        // ============================================================



        //        // AUDIT WORKSPACE



        //        // ============================================================







        //        _auditTab = new XtraTabPage



        //        {



        //            Text = "Audit"



        //        };







        //        _auditGrid = new GridControl



        //        {



        //            Dock = DockStyle.Fill



        //        };







        //        _auditView = new GridView(_auditGrid);







        //        _auditGrid.MainView = _auditView;







        //        ConfigureGridView(_auditView);







        //        _auditTab.Controls.Add(_auditGrid);











        //        // ============================================================



        //        // ADD ALL WORKSPACES



        //        // ============================================================







        //        _tabs.TabPages.AddRange(new[]



        //        {



        //    _batchesTab,



        //    _alarmsTab,



        //    _auditTab



        //});











        //        // Add workspace to control



        //        Controls.Add(_tabs);



        //    }



        private void BuildBatchWorkspace()



        {



            ClearWorkspace();







            var panel = new PanelControl



            {



                Dock = DockStyle.Fill,



                BorderStyle = BorderStyles.NoBorder



            };







            _grid = new GridControl



            {



                Dock = DockStyle.Fill



            };







            _view = new GridView(_grid);







            _grid.MainView = _view;







            _view.FocusedRowChanged += (_, _) =>



                UpdateSignOffButtons();







            ConfigureGridView(_view);



            _view.CustomColumnDisplayText += (s, e) =>

            {

                if (e.Column == null || e.Value == null || e.Value == DBNull.Value) return;

                var fn = e.Column.FieldName;

                if (fn == nameof(BatchListItem.Batch_Start) ||

                    fn == nameof(BatchListItem.Batch_End) ||

                    fn == nameof(BatchListItem.Checked_By_Date) ||

                    fn == nameof(BatchListItem.Approved_By_Date))

                {

                    var parsed = ExternalBatchProjection.ToDateTime(e.Value);

                    if (parsed.HasValue)

                    {

                        e.DisplayText = parsed.Value.ToString(_config?.Report?.DateTimeFormat ?? "dd.MM.yyyy HH:mm:ss", CultureInfo.InvariantCulture);

                    }

                }

            };







            // Grid goes into workspace



            panel.Controls.Add(_grid);







            // Filter panel goes above the grid



            BuildFilterPanel(panel);







            // Add complete batch workspace



            _workspace.Controls.Add(panel);



        }



        private void BuildWorkspace()



        {



            _workspace = new PanelControl



            {



                Dock = DockStyle.Fill,



                BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder



            };







            Controls.Add(_workspace);



        }



        private void ClearWorkspace()



        {



            if (_workspace == null)



                return;







            _workspace.Controls.Clear();



        }



        private void BuildAlarmWorkspace()



        {



            ClearWorkspace();







            var panel = new PanelControl



            {



                Dock = DockStyle.Fill,



                BorderStyle = BorderStyles.NoBorder



            };







            _alarmGrid = new GridControl



            {



                Dock = DockStyle.Fill



            };







            _alarmView = new GridView(_alarmGrid);







            _alarmGrid.MainView = _alarmView;







            ConfigureGridView(_alarmView);



            _alarmView.CustomColumnDisplayText += (s, e) =>

            {

                if (e.Column == null || e.Value == null || e.Value == DBNull.Value) return;

                var fn = e.Column.FieldName;

                if (fn == nameof(AlarmRow.DateText))

                {

                    var parsed = ExternalBatchProjection.ToDateTime(e.Value);

                    if (parsed.HasValue)

                    {

                        e.DisplayText = parsed.Value.ToString(_config?.Report?.DateFormat ?? "dd.MM.yyyy", CultureInfo.InvariantCulture);

                    }

                }

                else if (fn == nameof(AlarmRow.TimeText))

                {

                    var parsed = ExternalBatchProjection.ToDateTime(e.Value);

                    if (parsed.HasValue)

                    {

                        e.DisplayText = parsed.Value.ToString(_config?.Report?.TimeFormat ?? "HH:mm:ss", CultureInfo.InvariantCulture);

                    }

                }

            };







            // Retain existing alarm data if loaded, otherwise start with empty typed list



            _alarmGrid.DataSource = _alarmModel?.Rows ?? new List<AlarmRow>();







            _alarmView.PopulateColumns();







            panel.Controls.Add(_alarmGrid);







            _workspace.Controls.Add(panel);







            panel.BringToFront();



            _alarmGrid.BringToFront();



        }







        private void BuildAuditWorkspace()



        {



            ClearWorkspace();







            var panel = new PanelControl



            {



                Dock = DockStyle.Fill,



                BorderStyle = BorderStyles.NoBorder



            };







            _auditGrid = new GridControl



            {



                Dock = DockStyle.Fill



            };







            _auditView = new GridView(_auditGrid);







            _auditGrid.MainView = _auditView;







            ConfigureGridView(_auditView);



            _auditView.CustomColumnDisplayText += (s, e) =>

            {

                if (e.Column == null || e.Value == null || e.Value == DBNull.Value) return;

                var fn = e.Column.FieldName;

                if (fn == nameof(AuditRow.DateText))

                {

                    var parsed = ExternalBatchProjection.ToDateTime(e.Value);

                    if (parsed.HasValue)

                    {

                        e.DisplayText = parsed.Value.ToString(_config?.Report?.DateFormat ?? "dd.MM.yyyy", CultureInfo.InvariantCulture);

                    }

                }

                else if (fn == nameof(AuditRow.TimeText))

                {

                    var parsed = ExternalBatchProjection.ToDateTime(e.Value);

                    if (parsed.HasValue)

                    {

                        e.DisplayText = parsed.Value.ToString(_config?.Report?.TimeFormat ?? "HH:mm:ss", CultureInfo.InvariantCulture);

                    }

                }

            };







            // Retain existing audit data if loaded, otherwise start with empty typed list



            _auditGrid.DataSource = _auditModel?.Rows ?? new List<AuditRow>();







            _auditView.PopulateColumns();



            ConfigureAuditColumns();







            panel.Controls.Add(_auditGrid);







            _workspace.Controls.Add(panel);







            panel.BringToFront();



            _auditGrid.BringToFront();



        }



        //private static void ConfigureGridView(GridView view)



        //{



        //    view.OptionsBehavior.Editable = false;



        //    view.OptionsView.ShowGroupPanel = false;



        //    view.OptionsSelection.EnableAppearanceFocusedCell = false;



        //    view.OptionsSelection.MultiSelect = false;



        //    view.FocusRectStyle = DevExpress.XtraGrid.Views.Grid.DrawFocusRectStyle.RowFocus;



        //    // Fill available width — auto-fits columns proportionally instead of



        //    // clipping the right-most ones off screen (which is what happens



        //    // inside a fixed-width WinCC picture).



        //    view.OptionsView.ColumnAutoWidth = true;



        //    view.OptionsView.ShowIndicator = false;



        //    view.Appearance.HeaderPanel.Font = new Font("Segoe UI", 11F, FontStyle.Bold);



        //    view.Appearance.HeaderPanel.Options.UseFont = true;



        //    view.Appearance.Row.Font = new Font("Segoe UI", 11F);



        //    view.Appearance.Row.Options.UseFont = true;



        //    view.Appearance.FocusedRow.Font = new Font("Segoe UI", 11F, FontStyle.Bold);



        //    view.Appearance.FocusedRow.Options.UseFont = true;



        //    view.RowHeight = 34;



        //    view.ColumnPanelRowHeight = 34;



        //}







        private void BuildFilterPanel(Control host)



        {



            // Two-row layout: row 1 = Recipe + Batch ID + Search



            //                 row 2 = From … To (dates)



            // Nothing ever clips because rows wrap.



            var panel = new PanelControl



            {



                Dock = DockStyle.Top,



                Height = 110,



                BorderStyle = BorderStyles.NoBorder,



                Padding = new Padding(10, 8, 10, 8),



            };



            var labelFont = new Font("Segoe UI", 11F, FontStyle.Bold);



            var editFont = new Font("Segoe UI", 11F);







            const int rowH = 34;



            const int gapY = 46;   // vertical distance between the two rows



            int row1Y = 6;



            int row2Y = row1Y + gapY;

            string dateFmt = _config?.Report?.DateFormat ?? "dd.MM.yyyy";







            LabelControl Label(string text, int left, int top)



            {



                var lbl = new LabelControl { Text = text, Left = left, Top = top + 8 };



                lbl.Appearance.Font = labelFont;



                lbl.Appearance.Options.UseFont = true;



                panel.Controls.Add(lbl);



                return lbl;



            }







            // Row 1: Search [text]   [Search button] (In CCS there is no recipe type)



            Label("Search", 6, row1Y);



            _search = new TextEdit { Left = 76, Top = row1Y, Width = 524, Height = rowH };



            _search.Properties.Appearance.Font = editFont;



            _search.Properties.Appearance.Options.UseFont = true;



            _search.Properties.NullValuePrompt = "Search by Batch ID, Batch Number, Recipe Name or Product...";



            _search.Properties.ShowNullValuePromptWhenFocused = true;



            panel.Controls.Add(_search);



            _recipeCombo = new ComboBoxEdit { Visible = false };



            _recipeCombo.Properties.Items.Add("All");



            _recipeCombo.SelectedIndex = 0;







            var btnSearch = new SimpleButton { Text = "Search", Left = 614, Top = row1Y - 2, Width = 120, Height = 38 };



            btnSearch.Appearance.Font = labelFont;



            btnSearch.Appearance.Options.UseFont = true;



            btnSearch.Click += async (_, _) => await LoadBatchesAsync().ConfigureAwait(true);



            panel.Controls.Add(btnSearch);







            // Row 2: From [date]   To [date]



            Label("From", 6, row2Y);



            _fromDate = new DateEdit



            {



                Left = 76,



                Top = row2Y,



                Width = 200,



                Height = rowH,



                DateTime = DateTime.Today.AddDays(-(_config?.Report?.Filter?.DefaultDaysBack ?? 30)),



            };



            _fromDate.Properties.Appearance.Font = editFont;



            _fromDate.Properties.Appearance.Options.UseFont = true;



            _fromDate.Properties.DisplayFormat.FormatType = DevExpress.Utils.FormatType.DateTime;



            _fromDate.Properties.DisplayFormat.FormatString = dateFmt;



            _fromDate.Properties.EditFormat.FormatType = DevExpress.Utils.FormatType.DateTime;



            _fromDate.Properties.EditFormat.FormatString = dateFmt;



            _fromDate.Properties.Mask.EditMask = dateFmt;



            _fromDate.Properties.Mask.UseMaskAsDisplayFormat = true;



            panel.Controls.Add(_fromDate);







            Label("To", 300, row2Y);



            _toDate = new DateEdit { Left = 340, Top = row2Y, Width = 200, Height = rowH, DateTime = DateTime.Today };



            _toDate.Properties.Appearance.Font = editFont;



            _toDate.Properties.Appearance.Options.UseFont = true;



            _toDate.Properties.DisplayFormat.FormatType = DevExpress.Utils.FormatType.DateTime;



            _toDate.Properties.DisplayFormat.FormatString = dateFmt;



            _toDate.Properties.EditFormat.FormatType = DevExpress.Utils.FormatType.DateTime;



            _toDate.Properties.EditFormat.FormatString = dateFmt;



            _toDate.Properties.Mask.EditMask = dateFmt;



            _toDate.Properties.Mask.UseMaskAsDisplayFormat = true;



            panel.Controls.Add(_toDate);







            void AdjustFilterLayout()

            {

                int availW = panel.ClientSize.Width;

                if (availW <= 0) return;

                int btnW = 120;

                int gap = 14;

                int searchW = Math.Max(260, Math.Min(availW - 76 - btnW - gap - 20, 900));

                _search.Width = searchW;

                btnSearch.Left = _search.Right + gap;

            }

            panel.Resize += (_, _) => AdjustFilterLayout();

            panel.HandleCreated += (_, _) => AdjustFilterLayout();



            host.Controls.Add(panel);



        }







        // ─── Ribbon-button helpers ─────────────────────────────────────────────







        private BarButtonItem Button(RibbonControl ribbon, string caption, Action onClick)



        {



            var item = new BarButtonItem { Caption = caption, RibbonStyle = RibbonItemStyles.Large };



            item.ImageOptions.ImageUri.Uri = GetImageUri(caption);



            item.Appearance.Font = new Font("Segoe UI", 11F, FontStyle.Bold);



            item.Appearance.Options.UseFont = true;



            item.ItemAppearance.Normal.Font = item.Appearance.Font;



            item.ItemAppearance.Normal.Options.UseFont = true;



            item.ItemClick += (_, _) => onClick();



            ribbon.Items.Add(item);



            return item;



        }







        //private BarButtonItem AsyncButton(RibbonControl ribbon, string caption, Func<Task> onClick)



        //{



        //    var item = new BarButtonItem { Caption = caption, RibbonStyle = RibbonItemStyles.Large };



        //    item.ImageOptions.ImageUri.Uri = GetImageUri(caption);



        //    item.Appearance.Font = new Font("Segoe UI", 11F, FontStyle.Bold);



        //    item.Appearance.Options.UseFont = true;



        //    item.ItemAppearance.Normal.Font = item.Appearance.Font;



        //    item.ItemAppearance.Normal.Options.UseFont = true;



        //    item.ItemClick += async (_, _) =>



        //    {



        //        item.Enabled = false;



        //        try { await onClick().ConfigureAwait(true); }



        //        finally



        //        {



        //            UpdateSignOffButtons();



        //            if (caption != "Checked By" && caption != "Approved By")



        //                item.Enabled = true;



        //        }



        //    };



        //    ribbon.Items.Add(item);



        //    return item;



        //}



        private BarButtonItem AsyncButton(



            RibbonControl ribbon,



            string caption,



            Func<Task> onClick)



        {



            var item = new BarButtonItem



            {



                Caption = caption,



                RibbonStyle = RibbonItemStyles.Large



            };







            item.ImageOptions.ImageUri.Uri = GetImageUri(caption);







            item.Appearance.Font =



                new Font("Segoe UI", 11F, FontStyle.Bold);







            item.Appearance.Options.UseFont = true;







            item.ItemAppearance.Normal.Font =



                item.Appearance.Font;







            item.ItemAppearance.Normal.Options.UseFont = true;







            item.ItemClick += async (_, _) =>



            {



                if (!item.Enabled)



                    return;







                item.Enabled = false;







                try



                {



                    await onClick().ConfigureAwait(true);



                }



                finally



                {



                    item.Enabled = true;



                    UpdateSignOffButtons();



                    UpdateReportPermissionButtons();



                }



            };







            ribbon.Items.Add(item);







            return item;



        }



        private static string GetImageUri(string caption) => caption switch



        {



            "Refresh" => "Refresh",



            "Search" => "Find",



            "Clear" => "Delete",



            "Preview" => "Preview",



            "Print" => "Print",



            "Export PDF" => "ExportToPDF",



            "Selected Batch" => "Apply",



            "Date Range\u2026" => "Calendar",



            "Checked By" => "Apply",



            "Approved By" => "Apply",



            _ => "Apply",



        };







        // ═══════════════════════════════════════════════════════════════════════



        //  Batch data flow



        // ═══════════════════════════════════════════════════════════════════════







        private async Task LoadBatchesAsync()



        {



            var svc = EnsureServices(); if (svc == null) return;



            try



            {



                SetStatus("Loading batches\u2026");



                var list = await svc.BatchReader.ListBatchesAsync(



                    _fromDate.DateTime.Date,



                    _toDate.DateTime.Date.AddDays(1).AddSeconds(-1),



                    _search.Text, take: _config?.Report?.Filter?.MaxBatchRows ?? 1000, _cts.Token).ConfigureAwait(true);







                if (!string.IsNullOrWhiteSpace(_search.Text))

                {

                    var q = _search.Text.Trim();

                    list = list.Where(b =>

                        (b.Batch_Number != null && b.Batch_Number.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) ||

                        (b.Batch_ID != null && b.Batch_ID.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) ||

                        (b.Recipe_Name != null && b.Recipe_Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) ||

                        (b.Product_Name != null && b.Product_Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)

                    ).ToList();

                }



                _grid.DataSource = list;



                ConfigureBatchColumns();







                if (list.Count > 0) _view.FocusedRowHandle = 0;







                UpdateSignOffButtons();



                SetStatus($"{list.Count} batch(es).");



            }



            catch (Exception ex)



            {



                SetStatus("Load failed");



                ShowError("Unable to load batches", ex);



            }



        }







        private void ConfigureBatchColumns()



        {



            _view.PopulateColumns();







            foreach (DevExpress.XtraGrid.Columns.GridColumn c in _view.Columns)



            {



                c.Visible = false;



                c.OptionsColumn.ShowInCustomizationForm = false;



            }







            var bg = _config?.Report?.BatchGrid ?? new Maximus.Reporting.WinCC.Configuration.ReportingOptions.BatchGridOptions();







            int order = 0;



            void Show(string field, Maximus.Reporting.WinCC.Configuration.ReportingOptions.BatchGridColumn def, bool asDateTime = false)



            {



                if (!def.Visible) return;



                var col = _view.Columns[field];



                if (col == null) return;



                col.Caption = def.Caption;



                col.Width = def.Width;



                col.MinWidth = 60;



                col.Visible = true;



                col.OptionsColumn.ShowInCustomizationForm = true;



                col.VisibleIndex = order++;



                if (asDateTime)



                {



                    col.DisplayFormat.FormatType = DevExpress.Utils.FormatType.DateTime;



                    col.DisplayFormat.FormatString = _config?.Report?.DateTimeFormat ?? "dd.MM.yyyy HH:mm:ss";



                }



            }







            Show(nameof(BatchListItem.Batch_Number), bg.BatchNumber);



            Show(nameof(BatchListItem.Recipe_Name), bg.RecipeName);



            Show(nameof(BatchListItem.Product_Name), bg.ProductName);



            Show(nameof(BatchListItem.Batch_Start), bg.BatchStart, asDateTime: true);



            Show(nameof(BatchListItem.StartUser), bg.StartUser);



            Show(nameof(BatchListItem.Batch_End), bg.BatchEnd, asDateTime: true);



            Show(nameof(BatchListItem.Enduser), bg.EndUser);



            Show(nameof(BatchListItem.Checked_By), bg.CheckedBy);



            Show(nameof(BatchListItem.Checked_By_Date), bg.CheckedDate, asDateTime: true);



            Show(nameof(BatchListItem.Approved_By), bg.ApprovedBy);



            Show(nameof(BatchListItem.Approved_By_Date), bg.ApprovedDate, asDateTime: true);



            _view.BestFitColumns();



        }







        private BatchListItem? SelectedBatch() => _view.GetFocusedRow() as BatchListItem;







        private async Task<BatchReportModel?> LoadSelectedAsync()



        {



            var svc = EnsureServices(); if (svc == null) return null;



            var batch = SelectedBatch();



            if (batch == null)



            {



                XtraMessageBox.Show(this, "Select a batch first.", "Maximus Reporting",



                    MessageBoxButtons.OK, MessageBoxIcon.Information);



                return null;



            }



            var model = await svc.BatchReader.LoadAsync(



                batch.Batch_ID ?? string.Empty, batch.LotNo, _cts.Token).ConfigureAwait(true);



            if (model == null)



            {



                XtraMessageBox.Show(this, $"No data found for batch '{batch.Batch_ID}'.", "Maximus Reporting",



                    MessageBoxButtons.OK, MessageBoxIcon.Warning);



                return null;



            }



            if (model.DbId <= 0 && batch.Id > 0) model.DbId = batch.Id;



            model.PrintedBy = _user.HasIdentity ? _user.UserName : Environment.UserName;



            if (model.DataSet != null && model.DataSet.BatchHeader.Rows.Count > 0)

            {

                var r = model.DataSet.BatchHeader.Rows[0];

                r["PrintedBy"] = model.PrintedBy;

                r["GeneratedBy"] = model.PrintedBy;

            }



            return model;



        }







        private void ClearBatchSelection()



        {



            _view.ClearSelection();



            _view.FocusedRowHandle = GridControl.InvalidRowHandle;



            _recipeCombo.SelectedIndex = 0;



            _search.Text = string.Empty;



            string dateFmt = _config?.Report?.DateFormat ?? "dd.MM.yyyy";

            _fromDate.Properties.DisplayFormat.FormatString = dateFmt;

            _fromDate.Properties.EditFormat.FormatString = dateFmt;

            _fromDate.Properties.Mask.EditMask = dateFmt;

            _fromDate.DateTime = DateTime.Today.AddDays(-(_config?.Report?.Filter?.DefaultDaysBack ?? 30));



            _toDate.Properties.DisplayFormat.FormatString = dateFmt;

            _toDate.Properties.EditFormat.FormatString = dateFmt;

            _toDate.Properties.Mask.EditMask = dateFmt;

            _toDate.DateTime = DateTime.Today;



            _grid.DataSource = null;



            UpdateSignOffButtons();



            SetStatus("Batch selection cleared.");



        }







        // ═══════════════════════════════════════════════════════════════════════



        //  Batch report actions



        // ═══════════════════════════════════════════════════════════════════════







        //private async Task PreviewAsync()



        //{



        //    try



        //    {



        //        var svc = EnsureServices(); if (svc == null) return;



        //        var model = await LoadSelectedAsync().ConfigureAwait(true);



        //        if (model == null) return;







        //        var report = svc.Factory.CreateBatchReport(model, new ReportOptions());



        //        using (var tool = new ReportPrintTool(report))



        //            tool.ShowRibbonPreviewDialog();



        //    }



        //    catch (Exception ex) { ShowError("Preview failed", ex); }



        //}



        private async Task PreviewAsync()



        {



            if (!_user.BatchEnabled || !_user.BatchPreviewRight)



                return;







            try



            {



                var svc = EnsureServices();



                if (svc == null) return;







                var model = await LoadSelectedAsync().ConfigureAwait(true);



                if (model == null) return;







                var reportOpts = ResolveBatchReportOptions("Preview");



                if (reportOpts == null) return;   // user cancelled the popup







                //var report = svc.Factory.CreateBatchReport(model, reportOpts);



                var report = svc.Factory.CreateBatchReport(model, reportOpts); using (var tool = new ReportPrintTool(report)) { ShowReportPreview(tool); }



                //using (var tool = new ReportPrintTool(report))



                //using (var tool = new ReportPrintTool(report)) { 



                //    var preview = new DevExpress.XtraPrinting.PreviewControl(); 



                //    preview.PrintingSystem = tool.PrintingSystem; 



                //    using (var form = new XtraForm()) 



                //    { 



                //        form.Text = report.DisplayName; 



                //        form.WindowState = FormWindowState.Maximized; 



                //        preview.Dock = DockStyle.Fill; 



                //        form.Controls.Add(preview); 



                //        form.ShowDialog(this); } 



                //    }



                //tool.ShowRibbonPreviewDialog();



            }



            catch (Exception ex)



            {



                ShowError("Preview failed", ex);



            }



        }



        //private async Task PrintAsync()



        //{



        //    try



        //    {



        //        var svc = EnsureServices(); if (svc == null) return;



        //        var model = await LoadSelectedAsync().ConfigureAwait(true);



        //        if (model == null) return;







        //        var report = svc.Factory.CreateBatchReport(model, new ReportOptions());



        //        using (var tool = new ReportPrintTool(report))



        //            tool.PrintDialog();



        //    }



        //    catch (Exception ex) { ShowError("Print failed", ex); }



        //}



        private async Task PrintAsync()



        {



            if (!_user.BatchEnabled || !_user.BatchPrintRight)



                return;







            try



            {



                var svc = EnsureServices();



                if (svc == null) return;







                var model = await LoadSelectedAsync().ConfigureAwait(true);



                if (model == null) return;







                var reportOpts = ResolveBatchReportOptions("Print");



                if (reportOpts == null) return;   // user cancelled the popup







                var report = svc.Factory.CreateBatchReport(model, reportOpts);







                using (var tool = new ReportPrintTool(report))
                    ShowReportPrint(tool);



            }



            catch (Exception ex)



            {



                ShowError("Print failed", ex);



            }



        }







        private async Task ExportAsync(bool pdf)



        {



            if (!_user.BatchEnabled || !_user.BatchExportRight)



                return;







            try



            {



                var svc = EnsureServices();



                if (svc == null) return;







                var model = await LoadSelectedAsync().ConfigureAwait(true);



                if (model == null) return;







                var reportOpts = ResolveBatchReportOptions(pdf ? "Export PDF" : "Export Excel");



                if (reportOpts == null) return;







                var report = svc.Factory.CreateBatchReport(model, reportOpts);



                var exportCfg = _config?.Report?.Export ?? new Maximus.Reporting.WinCC.Configuration.ReportingOptions.ExportOptions();



                var ext = pdf ? "pdf" : "xlsx";







                if (exportCfg.HasAutoExport)



                {



                    var dir = exportCfg.AutoExportDirectory;



                    System.IO.Directory.CreateDirectory(dir);



                    var fileName = exportCfg.BuildFileName(model.BatchId, model.LotNo, ext);



                    var fullPath = System.IO.Path.Combine(dir, fileName);



                    if (pdf) report.ExportToPdf(fullPath);



                    else report.ExportToXlsx(fullPath);



                    SetStatus($"Exported \u00B7 {fullPath}");



                    if (exportCfg.OpenFolderAfterExport)



                        OfferToReveal(fullPath);



                    else



                        XtraMessageBox.Show(this, $"Saved:\n{fullPath}", "Export complete",



                            MessageBoxButtons.OK, MessageBoxIcon.Information);



                }



                else



                {



                    var suggestedName = exportCfg.BuildFileName(model.BatchId, model.LotNo, ext);



                    using (var save = new SaveFileDialog



                    {



                        Filter = pdf ? "PDF (*.pdf)|*.pdf" : "Excel (*.xlsx)|*.xlsx",



                        FileName = suggestedName,



                    })



                    {



                        if (save.ShowDialog(this) != DialogResult.OK) return;



                        if (pdf) report.ExportToPdf(save.FileName);



                        else report.ExportToXlsx(save.FileName);



                        OfferToReveal(save.FileName);



                    }



                }



            }



            catch (Exception ex)



            {



                ShowError("Export failed", ex);



            }



        }



        //private async Task ExportAsync(bool pdf)



        //{



        //    try



        //    {



        //        var svc = EnsureServices(); if (svc == null) return;



        //        var model = await LoadSelectedAsync().ConfigureAwait(true);



        //        if (model == null) return;







        //        var report = svc.Factory.CreateBatchReport(model, new ReportOptions());



        //        using (var save = new SaveFileDialog



        //        {



        //            Filter = pdf ? "PDF (*.pdf)|*.pdf" : "Excel (*.xlsx)|*.xlsx",



        //            FileName = SanitiseFileName($"Batch_{model.BatchId}") + (pdf ? ".pdf" : ".xlsx"),



        //        })



        //        {



        //            if (save.ShowDialog(this) != DialogResult.OK) return;



        //            if (pdf) report.ExportToPdf(save.FileName);



        //            else report.ExportToXlsx(save.FileName);



        //            OfferToReveal(save.FileName);



        //        }



        //    }



        //    catch (Exception ex) { ShowError("Export failed", ex); }



        //}







        // ═══════════════════════════════════════════════════════════════════════



        //  Alarm workspace



        // ═══════════════════════════════════════════════════════════════════════







        private async Task LoadAlarmsForBatchAsync()



        {



            var batch = SelectedBatch();



            if (batch == null)



            {



                if (_batchPage != null)



                    _ribbon.SelectedPage = _batchPage;



                XtraMessageBox.Show(this, "Select a batch on the Batch Reports tab first.", "Alarms",



                    MessageBoxButtons.OK, MessageBoxIcon.Information);



                return;



            }



            var from = batch.Batch_Start ?? DateTime.Today;



            var to = batch.Batch_End ?? DateTime.Now;



            if (to < from) to = from;







            _alarmFrom = from;



            _alarmTo = to;







            await LoadAlarmsAsync(from, to, batch.Batch_ID, batch.LotNo).ConfigureAwait(true);



        }







        private async Task LoadAlarmsForRangeAsync()



        {



            var batch = SelectedBatch();



            using (var dlg = new AlarmRangeForm(_config?.Report?.DateTimeFormat))



            {



                if (_alarmFrom.HasValue && _alarmTo.HasValue)



                    dlg.Preset(_alarmFrom.Value, _alarmTo.Value);



                if (dlg.ShowDialog(this) != DialogResult.OK) return;



                _alarmFrom = dlg.FromLocal;



                _alarmTo = dlg.ToLocal;



                await LoadAlarmsAsync(dlg.FromLocal, dlg.ToLocal, batch?.Batch_ID, batch?.LotNo)



                      .ConfigureAwait(true);



            }



        }







        private async Task LoadAlarmsAsync(



            DateTime from, DateTime to, string? batchId, string? lotNo)



        {



            var svc = EnsureServices(); if (svc == null) return;



            try



            {



                if (_alarmPage != null) _ribbon.SelectedPage = _alarmPage;







                if (!svc.AlarmReader.HasAlarmQuery)



                {



                    SetStatus("No alarm query configured.");



                    XtraMessageBox.Show(this,



                        "No alarm query is configured. Set the [Alarm] section in Maximus.Reporting.WinCC.ini.",



                        "Alarms", MessageBoxButtons.OK, MessageBoxIcon.Information);



                    return;



                }







                SetStatus("Loading alarms\u2026");



                var rows = await svc.AlarmReader.QueryAlarmsAsync(from, to, batchId, lotNo, _cts.Token)



                                                .ConfigureAwait(true);







                _alarmModel = new AlarmReportModel



                {



                    FromLocal = from,



                    ToLocal = to,



                    BatchId = batchId,



                    Lotno = lotNo,



                    PrintedBy = _user.HasIdentity ? _user.UserName : Environment.UserName,



                    DateTimeFormat = _config?.Report?.DateTimeFormat,



                    Rows = rows.ToList(),



                };



                _alarmGrid.DataSource = _alarmModel.Rows;



                ConfigureAlarmColumns();







                SetStatus($"{rows.Count} alarm(s) \u00B7 {_alarmModel.SubjectText} \u00B7 offset {svc.AlarmReader.AlarmOffsetMinutes} min");



            }



            catch (Exception ex)



            {



                SetStatus("Alarm load failed");



                ShowError("Unable to load alarms", ex);



            }



        }







        private void ConfigureAlarmColumns()



        {



            _alarmView.PopulateColumns();



            var ag = _config?.Report?.AlarmGrid ?? new Maximus.Reporting.WinCC.Configuration.ReportingOptions.AlarmGridOptions();







            void SetCol(string field, bool show, string caption, int width)



            {



                var col = _alarmView.Columns[field];



                if (col == null) return;



                col.Visible = show;



                col.Caption = caption;



                col.Width = width;



                col.OptionsColumn.ShowInCustomizationForm = show;



            }







            SetCol(nameof(AlarmRow.DateText), ag.ShowDate, ag.DateCaption, ag.DateWidth);



            SetCol(nameof(AlarmRow.TimeText), ag.ShowTime, ag.TimeCaption, ag.TimeWidth);



            SetCol(nameof(AlarmRow.AlarmType), ag.ShowType, ag.TypeCaption, ag.TypeWidth);



            SetCol(nameof(AlarmRow.State), ag.ShowStatus, ag.StatusCaption, ag.StatusWidth);



            SetCol(nameof(AlarmRow.Message), ag.ShowMessage, ag.MessageCaption, ag.MessageWidth);



            SetCol(nameof(AlarmRow.Source), ag.ShowSource, ag.SourceCaption, ag.SourceWidth);



            SetCol(nameof(AlarmRow.Priority), ag.ShowPriority, ag.PriorityCaption, ag.PriorityWidth);



            SetCol(nameof(AlarmRow.UserName), ag.ShowUser, ag.UserCaption, ag.UserWidth);



            _alarmView.BestFitColumns();



        }







        private async Task RefreshAlarmsAsync()



        {



            if (_alarmModel == null)



            {



                await LoadAlarmsForBatchAsync().ConfigureAwait(true);



                return;



            }



            await LoadAlarmsAsync(



                _alarmModel.FromLocal, _alarmModel.ToLocal,



                _alarmModel.BatchId, _alarmModel.Lotno).ConfigureAwait(true);



        }







        private void ClearAlarms()



        {



            _alarmFrom = null;



            _alarmTo = null;



            _alarmModel = null;



            if (_alarmGrid != null)



                _alarmGrid.DataSource = new List<AlarmRow>();



            SetStatus("Alarm list cleared.");



        }







        private bool EnsureAlarms()



        {



            if (_alarmModel != null) return true;



            XtraMessageBox.Show(this,



                "Load alarms first — use \"Selected Batch\" or \"Date Range…\".",



                "Alarm Report", MessageBoxButtons.OK, MessageBoxIcon.Information);



            return false;



        }







        //private async Task AlarmReportPreviewAsync()



        //{



        //    if (!_user.AlarmEnabled || !_user.AlarmPreviewRight)



        //        return;



        //    try



        //    {



        //        var svc = EnsureServices(); if (svc == null) return;



        //        if (!EnsureAlarms()) return;



        //        //var report = svc.Factory.CreateAlarmReport(_alarmModel!, svc.AlarmReader.AlarmSourceDescription);



        //        //using (var tool = new ReportPrintTool(report))



        //        //    tool.ShowRibbonPreviewDialog();







        //    }



        //    catch (Exception ex) { ShowError("Alarm report failed", ex); }



        //    await Task.CompletedTask;



        //}



        private async Task AlarmReportPreviewAsync()



        {



            if (!_user.AlarmEnabled || !_user.AlarmPreviewRight)



                return;







            try



            {



                var svc = EnsureServices();



                if (svc == null) return;







                if (!EnsureAlarms())



                    return;







                var report = svc.Factory.CreateAlarmReport(



                    _alarmModel!,



                    svc.AlarmReader.AlarmSourceDescription);







                using (var tool = new ReportPrintTool(report))
                {
                    ShowReportPreview(tool);
                }



            }



            catch (Exception ex)



            {



                ShowError("Alarm report failed", ex);



            }







            await Task.CompletedTask;



        }



        private async Task ExportAlarmsAsync(bool pdf)



        {



            if (!_user.AlarmEnabled || !_user.AlarmExportRight)



                return;







            try



            {



                var svc = EnsureServices(); if (svc == null) return;



                if (!EnsureAlarms()) return;







                var report = svc.Factory.CreateAlarmReport(_alarmModel!, svc.AlarmReader.AlarmSourceDescription);



                var exportCfg = _config?.Report?.Export ?? new Maximus.Reporting.WinCC.Configuration.ReportingOptions.ExportOptions();



                var ext = pdf ? "pdf" : "xlsx";







                if (exportCfg.HasAutoExport)



                {



                    System.IO.Directory.CreateDirectory(exportCfg.AutoExportDirectory);



                    var fileName = exportCfg.BuildFileName($"Alarms_{_alarmModel!.SubjectText}", ext);



                    var fullPath = System.IO.Path.Combine(exportCfg.AutoExportDirectory, fileName);



                    if (pdf) report.ExportToPdf(fullPath);



                    else report.ExportToXlsx(fullPath);



                    if (exportCfg.OpenFolderAfterExport) OfferToReveal(fullPath);



                    else XtraMessageBox.Show(this, $"Saved:\n{fullPath}", "Export complete", MessageBoxButtons.OK, MessageBoxIcon.Information);



                }



                else



                {



                    var suggestedName = exportCfg.BuildFileName($"Alarms_{_alarmModel!.SubjectText}", ext);



                    using (var save = new SaveFileDialog { Filter = pdf ? "PDF (*.pdf)|*.pdf" : "Excel (*.xlsx)|*.xlsx", FileName = suggestedName })



                    {



                        if (save.ShowDialog(this) != DialogResult.OK) return;



                        if (pdf) report.ExportToPdf(save.FileName);



                        else report.ExportToXlsx(save.FileName);



                        OfferToReveal(save.FileName);



                    }



                }



            }



            catch (Exception ex) { ShowError("Alarm export failed", ex); }



            await Task.CompletedTask;



        }







        // ═══════════════════════════════════════════════════════════════════════



        //  Audit report



        // ═══════════════════════════════════════════════════════════════════════







        private async Task<(AuditReportModel Model, bool Ok)> BuildAuditModelAsync()



        {



            var svc = EnsureServices(); if (svc == null) return (null!, false);



            if (!svc.AuditReader.IsConfigured)



            {



                XtraMessageBox.Show(this,



                    "The audit database is not configured. Set the [Audit] section in Maximus.Reporting.WinCC.ini.",



                    "Audit Report", MessageBoxButtons.OK, MessageBoxIcon.Information);



                return (null!, false);



            }







            DateTime fromLocal, toLocal;



            if (_auditFrom.HasValue && _auditTo.HasValue)



            {



                // Range already picked via the Date Range… button — go straight



                // to loading. No modal in front of Preview / Print / Export.



                fromLocal = _auditFrom.Value;



                toLocal = _auditTo.Value;



            }



            else



            {



                using (var dlg = new AuditRangeForm(_config?.Report?.DateTimeFormat))



                {



                    if (dlg.ShowDialog(this) != DialogResult.OK) return (null!, false);



                    fromLocal = dlg.FromLocal;



                    toLocal = dlg.ToLocal;



                    _auditFrom = fromLocal;



                    _auditTo = toLocal;



                }



            }







            try



            {



                SetStatus("Loading audit trail\u2026");



                await svc.AuditReader.EnsureReachableAsync(_cts.Token).ConfigureAwait(true);



                var rows = await svc.AuditReader.QueryAuditAsync(fromLocal, toLocal, _cts.Token)



                                                .ConfigureAwait(true);







                //var model = new AuditReportModel



                //{



                //    FromLocal = fromLocal,



                //    ToLocal = toLocal,



                //    PrintedBy = _user.HasIdentity ? _user.UserName : Environment.UserName,



                //    Rows = rows.ToList(),



                //};



                //SetStatus($"{rows.Count} audit entry(s) \u00B7 {model.WindowText}");



                //return (model, true);



                var model = new AuditReportModel



                {



                    FromLocal = fromLocal,



                    ToLocal = toLocal,



                    PrintedBy = _user.HasIdentity



                        ? _user.UserName



                        : Environment.UserName,



                    DateTimeFormat = _config?.Report?.DateTimeFormat,



                    Rows = rows.ToList(),



                };







                _auditModel = model;







                // Show data in Audit workspace



                if (_auditGrid != null)



                {



                    _auditGrid.DataSource = model.Rows;



                    ConfigureAuditColumns();



                }







                SetStatus($"{rows.Count} audit entry(s) · {model.WindowText}");







                return (model, true);



            }



            catch (Exception ex)



            {



                SetStatus("Audit load failed");



                ShowError("Unable to load the audit trail", ex);



                return (null!, false);



            }



        }







        //private async Task AuditReportPreviewAsync()



        //{



        //    if (!_user.AuditEnabled || !_user.AuditPreviewRight)



        //        return;



        //    try



        //    {



        //        var svc = EnsureServices(); if (svc == null) return;



        //        var (model, ok) = await BuildAuditModelAsync().ConfigureAwait(true);



        //        if (!ok) return;



        //        var report = svc.Factory.CreateAuditReport(model);



        //        using (var tool = new ReportPrintTool(report))



        //            tool.ShowRibbonPreviewDialog();



        //    }



        //    catch (Exception ex) { ShowError("Audit report failed", ex); }



        //}



private async Task AuditReportPreviewAsync()



        {



            if (!_user.AuditEnabled || !_user.AuditPreviewRight)



                return;







            try



            {



                var svc = EnsureServices();



                if (svc == null)



                    return;







                var result = await BuildAuditModelAsync().ConfigureAwait(true);







                if (!result.Ok || result.Model == null)



                    return;







                var report = svc.Factory.CreateAuditReport(result.Model);







                using (var tool = new ReportPrintTool(report))
                {
                    ShowReportPreview(tool);
                }



            }



            catch (Exception ex)



            {



                ShowError("Audit report failed", ex);



            }



        }











         private async Task PrintAuditAsync()



        {



            if (!_user.AuditEnabled || !_user.AuditPrintRight)



                return;



            try



            {



                var svc = EnsureServices(); if (svc == null) return;



                var (model, ok) = await BuildAuditModelAsync().ConfigureAwait(true);



                if (!ok || model == null) return;



                var report = svc.Factory.CreateAuditReport(model);



                using (var tool = new ReportPrintTool(report))
                    ShowReportPrint(tool);



            }



            catch (Exception ex) { ShowError("Audit print failed", ex); }



        }







        private async Task ExportAuditAsync(bool pdf)



        {



            if (!_user.AuditEnabled || !_user.AuditExportRight)



                return;



            try



            {



                var svc = EnsureServices(); if (svc == null) return;



                var (model, ok) = await BuildAuditModelAsync().ConfigureAwait(true);



                if (!ok || model == null) return;



                var report = svc.Factory.CreateAuditReport(model);



                var exportCfg = _config?.Report?.Export ?? new Maximus.Reporting.WinCC.Configuration.ReportingOptions.ExportOptions();



                var ext = pdf ? "pdf" : "xlsx";



                var prefix = $"Audit_{model.FromLocal:yyyyMMddHHmm}_{model.ToLocal:yyyyMMddHHmm}";







                if (exportCfg.HasAutoExport)



                {



                    System.IO.Directory.CreateDirectory(exportCfg.AutoExportDirectory);



                    var fullPath = System.IO.Path.Combine(exportCfg.AutoExportDirectory, exportCfg.BuildFileName(prefix, ext));



                    if (pdf) report.ExportToPdf(fullPath);



                    else report.ExportToXlsx(fullPath);



                    if (exportCfg.OpenFolderAfterExport) OfferToReveal(fullPath);



                    else XtraMessageBox.Show(this, $"Saved:\n{fullPath}", "Export complete", MessageBoxButtons.OK, MessageBoxIcon.Information);



                }



                else



                {



                    using (var save = new SaveFileDialog { Filter = pdf ? "PDF (*.pdf)|*.pdf" : "Excel (*.xlsx)|*.xlsx", FileName = prefix + "." + ext })



                    {



                        if (save.ShowDialog(this) != DialogResult.OK) return;



                        if (pdf) report.ExportToPdf(save.FileName);



                        else report.ExportToXlsx(save.FileName);



                        OfferToReveal(save.FileName);



                    }



                }



            }



            catch (Exception ex) { ShowError("Audit export failed", ex); }



        }







        // ═══════════════════════════════════════════════════════════════════════



        //  Compliance — Checked By / Approved By



        // ═══════════════════════════════════════════════════════════════════════







        private void UpdateSignOffButtons()



        {



            if (_checkedByButton == null || _approvedByButton == null) return;







            var batch = SelectedBatch();



            if (batch == null)



            {



                _checkedByButton.Enabled = false;



                _approvedByButton.Enabled = false;



                return;



            }



            if (!_user.ESignatureEnabled)



            {



                _checkedByButton.Enabled = false;



                _approvedByButton.Enabled = false;



                return;



            }



            bool checkedPending =



                string.IsNullOrWhiteSpace(batch.Checked_By) ||



                batch.Checked_By!.Trim().Equals("Pending", StringComparison.OrdinalIgnoreCase);



            bool approvedPending =



                string.IsNullOrWhiteSpace(batch.Approved_By) ||



                batch.Approved_By!.Trim().Equals("Pending", StringComparison.OrdinalIgnoreCase);







            // Approval only after checking has completed, and each button demands



            // the current WinCC user be in the configured group.



            _checkedByButton.Enabled = checkedPending && _user.CanCheck;



            _approvedByButton.Enabled = !checkedPending && approvedPending && _user.CanApprove;



        }







        private async Task CheckSelectedBatchAsync()



        {



            var svc = EnsureServices(); if (svc == null) return;



            var batch = SelectedBatch();



            if (batch == null)



            {



                XtraMessageBox.Show(this, "Select a batch first.", "Check Batch",



                    MessageBoxButtons.OK, MessageBoxIcon.Information);



                return;



            }



            if (!_user.ESignatureEnabled)



            {



                XtraMessageBox.Show(this,



                    "Electronic signature is disabled. Enable it from WinCC (ESignatureEnabled property).",



                    "Check Batch", MessageBoxButtons.OK, MessageBoxIcon.Information);



                return;



            }



            if (!_user.CanCheck)



            {



                XtraMessageBox.Show(this,



                    $"User '{_user.UserName}' is not in the Checked-By group.",



                    "Permission denied", MessageBoxButtons.OK, MessageBoxIcon.Warning);



                return;



            }



            using (var dlg = new SignOffForm(SignOffForm.SignOffKind.Check, batch.Batch_ID ?? "-", _user.UserName))



            {



                if (dlg.ShowDialog(this) != DialogResult.OK) return;



                try



                {



                    //var ok = await svc.BatchReader.MarkBatchCheckedAsync(



                    //    batch.Id, dlg.UserName, DateTime.Now, _cts.Token).ConfigureAwait(true);



                    var now1 = DateTime.Now.ToString(_config?.Report?.DateTimeFormat ?? "dd.MM.yyyy HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);







                    var ok = await svc.BatchReader.MarkBatchCheckedAsync(



                        batch.Id,



                        dlg.UserName,



                        now1,



                        _cts.Token);



                    if (!ok)



                    {



                        XtraMessageBox.Show(this, "Batch already checked — no change.", "Check Batch",



                            MessageBoxButtons.OK, MessageBoxIcon.Information);



                        return;



                    }



                    SetStatus($"Marked CHECKED by {dlg.UserName}. Reloading …");



                    await LoadBatchesAsync().ConfigureAwait(true);



                }



                catch (Exception ex) { ShowError("Check failed", ex); }



            }



        }







        private async Task ApproveSelectedBatchAsync()



        {



            var svc = EnsureServices(); if (svc == null) return;



            var batch = SelectedBatch();



            if (batch == null)



            {



                XtraMessageBox.Show(this, "Select a batch first.", "Approve Batch",



                    MessageBoxButtons.OK, MessageBoxIcon.Information);



                return;



            }



            if (!_user.ESignatureEnabled)



            {



                XtraMessageBox.Show(this,



                    "Electronic signature is disabled. Enable it from WinCC (ESignatureEnabled property).",



                    "Approve Batch", MessageBoxButtons.OK, MessageBoxIcon.Information);



                return;



            }



            if (!_user.CanApprove)



            {



                XtraMessageBox.Show(this,



                    $"User '{_user.UserName}' is not in the Approved-By group.",



                    "Permission denied", MessageBoxButtons.OK, MessageBoxIcon.Warning);



                return;



            }



            using (var dlg = new SignOffForm(SignOffForm.SignOffKind.Approve, batch.Batch_ID ?? "-", _user.UserName))



            {



                if (dlg.ShowDialog(this) != DialogResult.OK) return;







                if (!string.IsNullOrWhiteSpace(batch.Checked_By) &&



                    string.Equals(batch.Checked_By!.Trim(), dlg.UserName, StringComparison.OrdinalIgnoreCase))



                {



                    XtraMessageBox.Show(this,



                        "The Approver must be a different user than the Checker.",



                        "21 CFR Part 11", MessageBoxButtons.OK, MessageBoxIcon.Warning);



                    return;



                }



                try



                {



                    //var ok = await svc.BatchReader.MarkBatchApprovedAsync(



                    //    batch.Id, dlg.UserName, DateTime.Now, _cts.Token).ConfigureAwait(true);



                    var now1 = DateTime.Now.ToString(_config?.Report?.DateTimeFormat ?? "dd.MM.yyyy HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);







                    var ok = await svc.BatchReader.MarkBatchApprovedAsync(



                        batch.Id,



                        dlg.UserName,



                        now1,



                        _cts.Token);



                    if (!ok)



                    {



                        XtraMessageBox.Show(this, "Batch already approved — no change.", "Approve Batch",



                            MessageBoxButtons.OK, MessageBoxIcon.Information);



                        return;



                    }



                    SetStatus($"Marked APPROVED by {dlg.UserName}. Reloading …");



                    await LoadBatchesAsync().ConfigureAwait(true);



                }



                catch (Exception ex) { ShowError("Approve failed", ex); }



            }



        }







        // ═══════════════════════════════════════════════════════════════════════



        //  Config / services / helpers



        // ═══════════════════════════════════════════════════════════════════════











        // ═══════════════════════════════════════════════════════════════════════



        //  Batch Band Selector — popup that asks which sections to include



        // ═══════════════════════════════════════════════════════════════════════







        /// <summary>



        /// Returns a <see cref="ReportOptions"/> for a Batch Report action:



        /// <list type="bullet">



        /// <item>If the INI asks to show a popup for this <paramref name="action"/>



        ///       (Preview / Print / Export …), opens <see cref="BatchBandSelectorForm"/>



        ///       and returns <c>null</c> if the user cancels.</item>



        /// <item>Otherwise returns the INI default options directly.</item>



        /// </list>



        /// </summary>



        private ReportOptions? ResolveBatchReportOptions(string action)



        {



            if (_config == null) return new ReportOptions();







            var popup = _config.Report.BatchPopup;







            bool askPopup = action == "Preview" ? popup.AskOnPreview :



                            action == "Print" ? popup.AskOnPrint :



                            /* Export (any format) */  popup.AskOnExport;







            var defaults = popup.ToDefaultReportOptions();







            if (!askPopup)



                return defaults;







            using (var dlg = new BatchBandSelectorForm(defaults, action))



            {



                if (dlg.ShowDialog(this) != DialogResult.OK)



                    return null;   // user cancelled



                return dlg.SelectedOptions;



            }



        }











        // ═══════════════════════════════════════════════════════════════════════



        //  Post-config UI application helpers



        // ═══════════════════════════════════════════════════════════════════════







        /// <summary>Sets From-date from INI DefaultDaysBack after config is loaded.</summary>



        private void ApplyFilterDefaults()



        {



            if (_config == null || _fromDate == null) return;



            var days = _config.Report.Filter.DefaultDaysBack;



            _fromDate.DateTime = DateTime.Today.AddDays(-days);



        }







        /// <summary>Updates Checked By / Approved By ribbon button captions from INI [SignOff].</summary>



        private void ApplySignOffLabels()



        {



            if (_config == null) return;



            var labels = _config.Report.SignOff;



            if (_checkedByButton != null) _checkedByButton.Caption = labels.CheckedByLabel;



            if (_approvedByButton != null) _approvedByButton.Caption = labels.ApprovedByLabel;



        }







        /// <summary>Applies [UI] section — default tab and alarm tab visibility.</summary>



        private void ApplyUiOptions()



        {



            if (_config == null || _ribbon == null) return;



            var ui = _config.Report.UI;







            if (_alarmPage != null)



                _alarmPage.Visible = IsAlarmTabVisible;
            if (_batchPage != null)
                _batchPage.Visible = IsBatchTabVisible;
            if (_auditPage != null)
                _auditPage.Visible = IsAuditTabVisible;







            // Select the configured default tab



            if (ui.DefaultTab.Equals("Alarms", StringComparison.OrdinalIgnoreCase) && _alarmPage != null && _alarmPage.Visible)



            {



                _ribbon.SelectedPage = _alarmPage;



            }



            else if (ui.DefaultTab.Equals("Audit", StringComparison.OrdinalIgnoreCase) && _auditPage != null && _auditPage.Visible)



            {



                _ribbon.SelectedPage = _auditPage;



            }



            else if (_batchPage != null && _batchPage.Visible)
            {
                _ribbon.SelectedPage = _batchPage;
                BuildBatchWorkspace();
            }
            else if (_alarmPage != null && _alarmPage.Visible)
            {
                _ribbon.SelectedPage = _alarmPage;
                BuildAlarmWorkspace();
            }
            else if (_auditPage != null && _auditPage.Visible)
            {
                _ribbon.SelectedPage = _auditPage;
                BuildAuditWorkspace();
            }
            else
            {
                ClearWorkspace();
            }



        }







        private bool LoadConfig()



        {



            try



            {



                var path = string.IsNullOrWhiteSpace(IniPath) ? IniFile.ResolveDefaultPath() : IniPath;



                _configPath = path;



                _config = WinCcConfigLoader.Load(path);



                return true;



            }



            catch (FileNotFoundException fnf) { SetStatus(fnf.Message); _config = null; return false; }



            catch (Exception ex) { SetStatus("INI load failed: " + ex.Message); _config = null; return false; }



        }







        private WinCcReportServices? EnsureServices()



        {



            if (_services != null) return _services;



            if (_config == null && !LoadConfig()) return null;



            if (string.IsNullOrWhiteSpace(_config!.Batch.ConnectionString))



            {



                SetStatus("[CCS] ConnectionString is empty in " + _configPath);



                XtraMessageBox.Show(this,



                    "The Maximus connection string is empty. Edit " + _configPath + " and click Refresh.",



                    "Configuration", MessageBoxButtons.OK, MessageBoxIcon.Warning);



                return null;



            }



            try { _services = new WinCcReportServices(_config); return _services; }



            catch (Exception ex) { ShowError("Init failed", ex); return null; }



        }







        private void SetStatus(string text)



        {



            var who = _user.HasIdentity



                ? $" \u00B7 User: {_user.UserName}{(_user.ESignatureEnabled ? " (e-sig ON)" : " (e-sig OFF)")}"



                : string.Empty;



            _status.Caption = text + who;



        }







        private void ShowError(string title, Exception ex)
        {
            var msg = $"{title}:\n{ex.Message}";
            if (ex.InnerException != null && !string.IsNullOrWhiteSpace(ex.InnerException.Message))
            {
                msg += $"\n\nInner Exception:\n{ex.InnerException.Message}";
            }
            if (!string.IsNullOrWhiteSpace(ex.StackTrace))
            {
                msg += $"\n\nStack Trace:\n{ex.StackTrace}";
            }
            XtraMessageBox.Show(this, msg, "Maximus Reporting", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }







        private void OfferToReveal(string path)



        {



            if (XtraMessageBox.Show(this, $"Saved:\n{path}\n\nOpen the containing folder?",



                    "Export complete", MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes)



                return;



            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo



            {



                FileName = "explorer.exe",



                Arguments = $"/select,\"{path}\"",



                UseShellExecute = true,



            });



        }







        private static string SanitiseFileName(string s)



        {



            var invalid = System.IO.Path.GetInvalidFileNameChars();



            var sb = new System.Text.StringBuilder(s.Length);



            foreach (var c in s) sb.Append(Array.IndexOf(invalid, c) >= 0 ? '_' : c);



            return sb.ToString();



        }







        protected override void OnParentChanged(EventArgs e)

        {

            base.OnParentChanged(e);

            if (Parent != null)

            {

                Dock = DockStyle.Fill;

            }

        }



        protected override void Dispose(bool disposing)



        {



            if (disposing)



            {



                try { _cts.Cancel(); _cts.Dispose(); } catch { /* ignore */ }



            }



            base.Dispose(disposing);



        }



        private void UpdateReportPermissionButtons()



        {



            // ============================================================



            // Batch



            // ============================================================







            if (_batchPage != null)



                _batchPage.Visible = IsBatchTabVisible;







            if (_batchPreviewButton != null)



                _batchPreviewButton.Enabled =



                    _user.BatchEnabled &&



                    _user.BatchPreviewRight;







            if (_batchPrintButton != null)



                _batchPrintButton.Enabled =



                    _user.BatchEnabled &&



                    _user.BatchPrintRight;







            if (_batchExportButton != null)



                _batchExportButton.Enabled =



                    _user.BatchEnabled &&



                    _user.BatchExportRight;











            // ============================================================



            // Alarm



            // ============================================================







            if (_alarmPage != null)



                _alarmPage.Visible = IsAlarmTabVisible;







            if (_alarmPreviewButton != null)



                _alarmPreviewButton.Enabled =



                    _user.AlarmEnabled &&



                    _user.AlarmPreviewRight;







            if (_alarmPrintButton != null)



                _alarmPrintButton.Enabled =



                    _user.AlarmEnabled &&



                    _user.AlarmPrintRight;







            if (_alarmExportButton != null)



                _alarmExportButton.Enabled =



                    _user.AlarmEnabled &&



                    _user.AlarmExportRight;











            // ============================================================



            // Audit



            // ============================================================







            if (_auditPage != null)



                _auditPage.Visible = IsAuditTabVisible;







            if (_auditPreviewButton != null)



                _auditPreviewButton.Enabled =



                    _user.AuditEnabled &&



                    _user.AuditPreviewRight;







            if (_auditPrintButton != null)



                _auditPrintButton.Enabled =



                    _user.AuditEnabled &&



                    _user.AuditPrintRight;







            if (_auditExportButton != null)



                _auditExportButton.Enabled =



                    _user.AuditEnabled &&



                    _user.AuditExportRight;



        }



        private void ConfigureAuditColumns()
        {
            if (_auditView == null) return;

            var cols = _config?.Report?.AuditColumns;

            void SetCol(string fieldName, string caption, bool visible, ref int visibleIndex)
            {
                var col = _auditView.Columns[fieldName];
                if (col == null)
                {
                    col = _auditView.Columns.AddField(fieldName);
                }
                col.Caption = caption;
                col.Visible = visible;
                if (visible)
                {
                    col.VisibleIndex = visibleIndex++;
                }
                else
                {
                    col.VisibleIndex = -1;
                }
            }

            int index = 0;
            // Standard / convenience columns
            SetCol(nameof(AuditRow.DateText), "Date", cols == null || cols.Date, ref index);
            SetCol(nameof(AuditRow.TimeText), "Time", cols == null || cols.Time, ref index);
            SetCol(nameof(AuditRow.Event), "Event", cols == null || cols.Event, ref index);

            // 33 cl_traildata database columns
            SetCol(nameof(AuditRow.ID), "ID", cols?.ID ?? false, ref index);
            SetCol(nameof(AuditRow.ProjectID), "Project ID", cols?.ProjectID ?? false, ref index);
            SetCol(nameof(AuditRow.ProjectName), "Project Name", cols?.ProjectName ?? false, ref index);
            SetCol(nameof(AuditRow.DateTime), "Date Time", cols?.DateTime ?? false, ref index);
            SetCol(nameof(AuditRow.TimeZoneOffset), "Time Zone Offset", cols?.TimeZoneOffset ?? false, ref index);
            SetCol(nameof(AuditRow.WindowsUser), "Windows User", cols?.WindowsUser ?? false, ref index);
            SetCol(nameof(AuditRow.ApplicationUser), "Application User", cols?.ApplicationUser ?? false, ref index);
            SetCol(nameof(AuditRow.ComputerName), "Computer Name", cols?.ComputerName ?? false, ref index);
            SetCol(nameof(AuditRow.CategoryID), "Category ID", cols?.CategoryID ?? false, ref index);
            SetCol(nameof(AuditRow.SubCategoryID), "Sub Category ID", cols?.SubCategoryID ?? false, ref index);
            SetCol(nameof(AuditRow.TargetID), "Target ID", cols?.TargetID ?? false, ref index);
            SetCol(nameof(AuditRow.TargetName), "Target Name", cols?.TargetName ?? false, ref index);
            SetCol(nameof(AuditRow.SpecificChangeID), "Specific Change ID", cols?.SpecificChangeID ?? false, ref index);
            SetCol(nameof(AuditRow.ModificationID), "Modification ID", cols?.ModificationID ?? false, ref index);
            SetCol(nameof(AuditRow.OldValue), "Old Value", cols == null || cols.OldValue, ref index);
            SetCol(nameof(AuditRow.NewValue), "New Value", cols == null || cols.NewValue, ref index);
            SetCol(nameof(AuditRow.OperatorMsgID), "Operator Msg ID", cols?.OperatorMsgID ?? false, ref index);
            SetCol(nameof(AuditRow.Reason), "Reason", cols?.Reason ?? false, ref index);
            SetCol(nameof(AuditRow.AuditType), "Audit Type", cols?.AuditType ?? false, ref index);
            SetCol(nameof(AuditRow.Legacy_ProjectGUID), "Legacy Project GUID", cols?.Legacy_ProjectGUID ?? false, ref index);
            SetCol(nameof(AuditRow.Legacy_DatabaseName), "Legacy Database Name", cols?.Legacy_DatabaseName ?? false, ref index);
            SetCol(nameof(AuditRow.Legacy_ApplicationName), "Legacy Application Name", cols?.Legacy_ApplicationName ?? false, ref index);
            SetCol(nameof(AuditRow.Legacy_TableName), "Legacy Table Name", cols?.Legacy_TableName ?? false, ref index);
            SetCol(nameof(AuditRow.Legacy_FieldName), "Legacy Field Name", cols?.Legacy_FieldName ?? false, ref index);
            SetCol(nameof(AuditRow.Legacy_EventType), "Legacy Event Type", cols?.Legacy_EventType ?? false, ref index);
            SetCol(nameof(AuditRow.Legacy_EventItem), "Legacy Event Item", cols?.Legacy_EventItem ?? false, ref index);
            SetCol(nameof(AuditRow.LocalIPAddress), "Local IP Address", cols?.LocalIPAddress ?? false, ref index);
            SetCol(nameof(AuditRow.RemoteIPAddress), "Remote IP Address", cols?.RemoteIPAddress ?? false, ref index);
            SetCol(nameof(AuditRow.ProductName), "Product Name", cols?.ProductName ?? false, ref index);
            SetCol(nameof(AuditRow.ApplicationName), "Application Name", cols?.ApplicationName ?? false, ref index);
            SetCol(nameof(AuditRow.TrackingCheckSum), "Tracking CheckSum", cols?.TrackingCheckSum ?? false, ref index);
            SetCol(nameof(AuditRow.TrailID), "Trail ID", cols?.TrailID ?? false, ref index);
            SetCol(nameof(AuditRow.Misc), "Misc", cols?.Misc ?? false, ref index);

            // User column
            SetCol(nameof(AuditRow.UserName), "User", cols == null || cols.User, ref index);

            _auditView.BestFitColumns();
        }


        private static void ConfigureGridView(GridView view)



        {



            view.OptionsBehavior.Editable = false;



            view.OptionsView.ShowGroupPanel = false;



            view.OptionsView.ShowIndicator = false;







            view.OptionsSelection.EnableAppearanceFocusedCell = false;



            view.OptionsSelection.MultiSelect = false;







            view.FocusRectStyle =



                DevExpress.XtraGrid.Views.Grid.DrawFocusRectStyle.RowFocus;







            // Best-fit columns + automatic horizontal scrolling.



            view.OptionsView.ColumnAutoWidth = false;







            view.HorzScrollVisibility =



                DevExpress.XtraGrid.Views.Base.ScrollVisibility.Auto;







            view.Appearance.HeaderPanel.Font =



                new Font("Segoe UI", 11F, FontStyle.Bold);



            view.Appearance.HeaderPanel.Options.UseFont = true;







            view.Appearance.Row.Font =



                new Font("Segoe UI", 11F);



            view.Appearance.Row.Options.UseFont = true;







            view.Appearance.FocusedRow.Font =



                new Font("Segoe UI", 11F, FontStyle.Bold);



            view.Appearance.FocusedRow.Options.UseFont = true;







            view.RowHeight = 34;



            view.ColumnPanelRowHeight = 34;



        }







        // ═══════════════════════════════════════════════════════════════════════



        //  Report Designer & Administration (Password-Protected & Dynamic)



        // ═══════════════════════════════════════════════════════════════════════







        private void BuildDesignerPage(RibbonControl ribbon)



        {



            _designerPage = new RibbonPage("Report Designer") { Visible = false };



            ribbon.Pages.Add(_designerPage);







            var batchGroup = new RibbonPageGroup("Batch Templates");



            var alarmAuditGroup = new RibbonPageGroup("Alarms & Audit");



            var toolsGroup = new RibbonPageGroup("Tools & Templates");



            var lockGroup = new RibbonPageGroup("Security");







            _designerPage.Groups.AddRange(new[] { batchGroup, alarmAuditGroup, toolsGroup, lockGroup });







            batchGroup.ItemLinks.Add(Button(ribbon, "Batch Report Template", () => DesignBatchTemplate("Batch")));



            batchGroup.ItemLinks.Add(AsyncButton(ribbon, "Selected Batch Template", DesignSelectedBatchTemplateAsync));







            alarmAuditGroup.ItemLinks.Add(Button(ribbon, "Alarm Report Template", DesignAlarmTemplate));



            alarmAuditGroup.ItemLinks.Add(Button(ribbon, "Audit Report Template", DesignAuditTemplate));







            toolsGroup.ItemLinks.Add(Button(ribbon, "Configuration Manager", PromptEditIniConfig));



            toolsGroup.ItemLinks.Add(Button(ribbon, "Open Templates Folder", OpenTemplatesFolder));



            toolsGroup.ItemLinks.Add(Button(ribbon, "Export Schema XSD", ExportSchemaOnly));







            lockGroup.ItemLinks.Add(Button(ribbon, "Lock Designer", LockDesigner));



        }







        private void UpdateDesignerUnlockButton()



        {



            bool isUnlocked = _designerPage is { Visible: true } || (_designGroup is { Visible: true });



            if (_designerUnlockBtn is not null)



            {



                _designerUnlockBtn.Caption = isUnlocked ? "\uD83D\uDD13" : "\u270E";



                _designerUnlockBtn.Hint = isUnlocked



                    ? "Report Designer & Tools Unlocked (Click to Lock)"



                    : "Unlock Report Designer & Tools (Password Protected)";



            }



        }







        private void PromptToggleDesignerUnlock()



        {



            bool isUnlocked = _designerPage is { Visible: true } || (_designGroup is { Visible: true });



            if (isUnlocked)



            {



                var res = XtraMessageBox.Show(this,



                    "Report Designer and administrative tools are currently unlocked.\n\nDo you want to lock them?",



                    "Lock Designer & Tools",



                    MessageBoxButtons.YesNo,



                    MessageBoxIcon.Question);







                if (res == DialogResult.Yes)



                {



                    LockDesigner();



                }



                return;



            }







            PromptUnlockDesigner();



        }







        private void PromptUnlockDesigner()



        {



            var allow = _config?.Report.Security.AllowReportDesign ?? true;



            if (!allow)



            {



                XtraMessageBox.Show(this,



                    "Report Designer is disabled in configuration ([Security] AllowReportDesign = false).",



                    "Report Designer", MessageBoxButtons.OK, MessageBoxIcon.Warning);



                return;



            }







            var expectedPassword = _config?.Report.Security.DesignerPassword ?? string.Empty;



            using (var dlg = new PasswordPromptForm(expectedPassword))



            {



                if (dlg.ShowDialog(this) == DialogResult.OK)



                {



                    UnlockDesigner();



                    XtraMessageBox.Show(this,



                        "Report Designer & Tools unlocked successfully!\n\n" +



                        "\u2022 'Design' and 'Crystal Reports' ribbon groups are now visible on the Batch Reports tab.\n" +



                        "\u2022 The dedicated 'Report Designer' tab is now accessible.",



                        "Designer & Tools Unlocked", MessageBoxButtons.OK, MessageBoxIcon.Information);



                }



            }



        }







        private void UnlockDesigner()



        {



            _designerPage.Visible = true;



            if (_designGroup is not null) _designGroup.Visible = true;



            if (_crystalGroup is not null) _crystalGroup.Visible = true;



            _ribbon.SelectedPage = _designerPage;



            UpdateDesignerUnlockButton();



            SetStatus("Report Designer & Tools unlocked \u00B7 Velox Administrator");



        }







        private void LockDesigner()



        {



            _designerPage.Visible = false;



            if (_designGroup is not null) _designGroup.Visible = false;



            if (_crystalGroup is not null) _crystalGroup.Visible = false;



            _ribbon.SelectedPage = _batchPage;



            UpdateDesignerUnlockButton();



            SetStatus("Report Designer & Tools locked.");



        }







        private void PromptEditIniConfig()



        {



            var expectedPassword = _config?.Report.Security.DesignerPassword ?? string.Empty;



            using (var pwdDlg = new PasswordPromptForm(expectedPassword))



            {



                if (pwdDlg.ShowDialog(this) != DialogResult.OK)



                    return;



            }







            var path = string.IsNullOrWhiteSpace(_configPath)



                ? (string.IsNullOrWhiteSpace(IniPath) ? Configuration.IniFile.ResolveDefaultPath() : IniPath)



                : _configPath;







            using (var editor = new IniConfigEditorForm(path))



            {



                if (editor.ShowDialog(this) == DialogResult.OK)



                {



                    if (!string.IsNullOrWhiteSpace(editor.CurrentIniPath))



                    {



                        IniPath = editor.CurrentIniPath;



                        _configPath = editor.CurrentIniPath;



                    }







                    _services = null;



                    if (LoadConfig())



                    {



                        SetStatus($"Configuration reloaded \u00B7 {Path.GetFileName(_configPath)}");



                        XtraMessageBox.Show(this,



                            $"Configuration saved and live-reloaded successfully!\n\nFile:\n{_configPath}",



                            "Configuration Updated",



                            MessageBoxButtons.OK,



                            MessageBoxIcon.Information);



                    }



                }



            }



        }







        private void DesignBatchTemplate(string recipeType)



        {



            var svc = EnsureServices();



            if (svc is null) return;



            try



            {



                var report = svc.Factory.CreateDesignBatchReport(recipeType);



                LaunchDesigner(report, svc.Factory.RepxPathFor(recipeType), $"{recipeType} Report Template");



            }



            catch (Exception ex)



            {



                ShowError($"Failed to design {recipeType} template", ex);



            }



        }







        private async Task DesignSelectedBatchTemplateAsync()



        {



            var svc = EnsureServices();



            if (svc is null) return;







            var model = await LoadSelectedAsync().ConfigureAwait(true);



            if (model is null) return;







            try



            {



                var recipe = string.IsNullOrWhiteSpace(model.RecipeType) ? "Batch" : model.RecipeType;



                var report = svc.Factory.CreateDesignBatchReport(recipe, model);



                LaunchDesigner(report, svc.Factory.RepxPathFor(recipe), $"{recipe} Template (Batch: {model.BatchId})");



            }



            catch (Exception ex)



            {



                ShowError($"Failed to design batch {model.BatchId}", ex);



            }



        }







        private void DesignAlarmTemplate()



        {



            var svc = EnsureServices();



            if (svc is null) return;



            try



            {



                var report = svc.Factory.CreateDesignAlarmReport(_alarmModel, svc.AlarmReader.AlarmSourceDescription);



                LaunchDesigner(report, svc.Factory.RepxPathForAlarm(), "Alarm Report Template");



            }



            catch (Exception ex)



            {



                ShowError("Failed to design Alarm template", ex);



            }



        }







        private void DesignAuditTemplate()



        {



            var svc = EnsureServices();



            if (svc is null) return;



            try



            {



                var report = svc.Factory.CreateDesignAuditReport(_auditModel);



                LaunchDesigner(report, svc.Factory.RepxPathForAudit(), "Audit Report Template");



            }



            catch (Exception ex)



            {



                ShowError("Failed to design Audit template", ex);



            }



        }







        private void OpenTemplatesFolder()



        {



            var svc = EnsureServices();



            if (svc is null) return;



            try



            {



                svc.Factory.EnsureTemplateDirectory();



                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo



                {



                    FileName = svc.Factory.TemplateDirectory,



                    UseShellExecute = true,



                });



            }



            catch (Exception ex)



            {



                ShowError("Failed to open templates folder", ex);



            }



        }







        private void ExportSchemaOnly()



        {



            var svc = EnsureServices();



            if (svc is null) return;



            try



            {



                var path = svc.Factory.ExportSchemaOnly();



                SetStatus($"Schema XSD exported: {Path.GetFileName(path)}");



                XtraMessageBox.Show(this,



                    $"BatchReportDataSet schema XSD generated successfully!\n\nPath:\n{path}\n\n" +



                    "Use this file as the ADO.NET XML schema in SAP Crystal Reports.",



                    "Schema Exported",



                    MessageBoxButtons.OK,



                    MessageBoxIcon.Information);



            }



            catch (Exception ex)



            {



                ShowError("Failed to export schema XSD", ex);



            }



        }







        private void LaunchDesigner(XtraReport report, string repxPath, string reportTitle)



        {



            try



            {



                SetStatus($"Report Designer: {reportTitle}\u2026");



                var svc = EnsureServices();



                if (svc is null) return;







                svc.Factory.EnsureTemplateDirectory();







                var tool = new ReportDesignTool(report);



                tool.ShowRibbonDesignerDialog();







                if (XtraMessageBox.Show(this,



                        $"Do you want to save changes to the template override for '{reportTitle}'?\n\nFile:\n{repxPath}",



                        "Save Report Template",



                        MessageBoxButtons.YesNo,



                        MessageBoxIcon.Question) == DialogResult.Yes)



                {



                    var dir = Path.GetDirectoryName(repxPath);



                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))



                        Directory.CreateDirectory(dir);







                    report.SaveLayoutToXml(repxPath);



                    SetStatus($"Template saved: {Path.GetFileName(repxPath)}");



                    XtraMessageBox.Show(this,



                        $"Template override saved successfully!\n\nPath: {repxPath}\n\nFuture reports will automatically use your custom layout.",



                        "Template Saved",



                        MessageBoxButtons.OK,



                        MessageBoxIcon.Information);



                }



            }



            catch (Exception ex)



            {



                ShowError($"Report Designer error ({reportTitle})", ex);



            }



        }







    }



}



