using Maximus.Configuration;
using Maximus.Core.Abstractions;
using Maximus.Core.Enums;
using Maximus.Reporting.Desktop.Configuration;
using Maximus.Reporting.Desktop.Data;
using Maximus.Reporting.Desktop.Reports;
using Maximus.Reporting.Desktop.Services;
using DevExpress.Images;
using DevExpress.Utils.Svg;
using DevExpress.XtraBars;
using DevExpress.XtraBars.Ribbon;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraPrinting;
using DevExpress.XtraPrinting.Preview;
using DevExpress.XtraReports.UI;
using DevExpress.XtraReports.UserDesigner;
using DevExpress.XtraTab;
using Microsoft.Extensions.DependencyInjection;
using System.Drawing;
using Maximus.Reporting.Desktop.Security;

namespace Maximus.Reporting.Desktop.UI;

/// <summary>
/// Application shell.
///
/// <para><b>Batch Reports</b> ribbon page — a batch browser over BatchHistory with
/// recipe/date/id filters, plus preview, print, export (PDF/XLSX), the End-User Report
/// Designer, the Part 11 chain check, and the Crystal Reports dataset hand-off.</para>
///
/// <para><b>Alarms</b> ribbon page — the alarm workspace. Alarms always come from the
/// CCS data-service database on the local clock (never from the WinCC audit database,
/// which supplies the audit trail on a -330 minute shift). Two scopes are offered: the
/// selected batch's own window, or an operator-chosen window. The result is shown in the
/// Alarms grid and can be previewed or exported as the standalone alarm report, which
/// prints the identical "Batch Alarms" table the batch report embeds.</para>
///
/// <para>Every generate/print/export is written to the hash-chained AuditHistory;
/// printing and exporting require an electronic signature when RequireSignOff is on.</para>
/// </summary>
public sealed class MainForm : RibbonForm
{
    private readonly IBatchReportReader _reader;
    private readonly IAlarmReader _alarmReader;
    private readonly IAuditTrailReader _auditReader;
    private readonly ReportFactory _factory;
    private readonly ReportExportService _export;
    private readonly IReportAuditLogger _audit;
    private readonly IServiceProvider _sp;
    private readonly ReportingOptions _opts;
    private readonly DatabaseOptions _db;
    private readonly CancellationTokenSource _cts = new();

    // ---- batch browser ----
    private ComboBoxEdit _recipeCombo = null!;
    private DateEdit _fromDate = null!;
    private DateEdit _toDate = null!;
    private TextEdit _search = null!;
    private GridControl _grid = null!;
    private GridView _view = null!;

    // ---- alarm workspace ----
    private GridControl _alarmGrid = null!;
    private GridView _alarmView = null!;
    private XtraTabControl _tabs = null!;
    private XtraTabPage _batchesTab = null!;
    private XtraTabPage _alarmsTab = null!;
    private AlarmReportModel? _alarmModel;

    // ---- audit workspace ----
    private GridControl _auditGrid = null!;
    private GridView _auditView = null!;
    private XtraTabPage _auditTab = null!;
    private AuditReportModel? _auditModel;
    private DateTime? _auditFrom;
    private DateTime? _auditTo;

    private BarButtonItem _checkedByButton = null!;
    private BarButtonItem _approvedByButton = null!;
    public ReportOptions Options { get; } = new();
    private BarStaticItem _status = null!;
    private RibbonPage? _batchPage;
    private RibbonPage? _alarmPage;
    private RibbonPage? _auditPage;
    private readonly ReportHostOptions _host;
    private readonly WinCcUserContext _winCcUser;
    public MainForm(
        IBatchReportReader reader, IAlarmReader alarmReader, IAuditTrailReader auditReader,
        ReportFactory factory, ReportExportService export, IReportAuditLogger audit,
        IServiceProvider sp, ReportingOptions opts, DatabaseOptions db, ReportHostOptions host, WinCcUserContext winCcUser)
    {
        _reader = reader;
        _alarmReader = alarmReader;
        _auditReader = auditReader;
        _factory = factory;
        _export = export;
        _audit = audit;
        _sp = sp;
        _opts = opts;
        _db = db;

        _host = host;   
        _winCcUser = winCcUser;

        _factory.EnsureTemplateDirectory();
        _factory.EnsureDataSetDirectory();

        BuildUi();

        Load += async (_, _) => await InitialLoadAsync();
        FormClosed += (_, _) => _cts.Cancel();


    }
    private void ApplyHostOptions(RibbonControl ribbon)
    {
        _batchPage.Visible = _host.EnableBatch;
        _alarmPage.Visible = _host.EnableAlarm;
        _auditPage.Visible = _host.EnableAudit;

        _batchesTab.PageVisible = _host.EnableBatch;
        _alarmsTab.PageVisible = _host.EnableAlarm;
        _auditTab.PageVisible = _host.EnableAudit;

        if (_host.EnableBatch)
        {
            ribbon.SelectedPage = _batchPage;
            _tabs.SelectedTabPage = _batchesTab;
        }
        else if (_host.EnableAlarm)
        {
            ribbon.SelectedPage = _alarmPage;
            _tabs.SelectedTabPage = _alarmsTab;
        }
        else if (_host.EnableAudit)
        {
            ribbon.SelectedPage = _auditPage;
            _tabs.SelectedTabPage = _auditTab;
        }
    }
    private void BuildAuditPage(RibbonControl ribbon)
    {
        _auditPage = new RibbonPage("Audit");
        ribbon.Pages.Add(_auditPage);

        var scopeGroup = new RibbonPageGroup("Scope");
        var viewGroup = new RibbonPageGroup("View");
        var reportGroup = new RibbonPageGroup("Audit Report");
        _auditPage.Groups.AddRange(new[] { scopeGroup, viewGroup, reportGroup });

        scopeGroup.ItemLinks.Add(AsyncButton(ribbon, "Date Range\u2026", PickAuditRangeAsync));

        viewGroup.ItemLinks.Add(AsyncButton(ribbon, "Refresh", RefreshAuditAsync));
        viewGroup.ItemLinks.Add(Button(ribbon, "Clear", ClearAudit));

        reportGroup.ItemLinks.Add(
            AsyncButton(ribbon,
                "Preview",
                AuditReportPreviewAsync));

        reportGroup.ItemLinks.Add(
            AsyncButton(ribbon,
                "Print",
                PrintAuditAsync));

        reportGroup.ItemLinks.Add(
            AsyncButton(ribbon,
                "Export PDF",
                () => ExportAuditAsync(true)));
    }
    // ================================================================ UI
    private void BuildUi()
    {
        Text = "CCS Batch Reporting";
        IconOptions.ShowIcon = false;
        AutoScaleMode = AutoScaleMode.Dpi;

        var screen = Screen.PrimaryScreen;
        var workArea = screen?.WorkingArea ?? SystemInformation.WorkingArea;
        MinimumSize = new Size(Math.Min(800, workArea.Width), Math.Min(480, workArea.Height));
        Size = new Size(Math.Min(1280, (int)(workArea.Width * 0.95)), Math.Min(800, (int)(workArea.Height * 0.95)));
        StartPosition = FormStartPosition.CenterScreen;
        WindowState = FormWindowState.Maximized;

        var ribbon = new RibbonControl { RibbonStyle = RibbonControlStyle.Office2019 };

        BuildBatchPage(ribbon);
        BuildAlarmPage(ribbon);
        BuildAuditPage(ribbon);

        var statusBar = new RibbonStatusBar { Ribbon = ribbon };
        _status = new BarStaticItem { Caption = "Ready" };
        ribbon.Items.Add(_status);
        statusBar.ItemLinks.Add(_status);

        // Docking is resolved back-to-front: the control nearest the front of the
        // z-order is laid out last and receives whatever space is left. The tab control
        // is therefore added first (front-most) so it fills the area the ribbon and the
        // status bar leave behind, rather than being overlapped by them.
        BuildWorkspace();

        Controls.Add(statusBar);
        Controls.Add(ribbon);

        Ribbon = ribbon;
        StatusBar = statusBar;

        ribbon.SelectedPageChanged += (_, _) =>
        {
            if (ribbon.SelectedPage == _batchPage && _batchesTab != null && _tabs.SelectedTabPage != _batchesTab)
                _tabs.SelectedTabPage = _batchesTab;
            else if (ribbon.SelectedPage == _alarmPage && _alarmsTab != null && _tabs.SelectedTabPage != _alarmsTab)
                _tabs.SelectedTabPage = _alarmsTab;
            else if (ribbon.SelectedPage == _auditPage && _auditTab != null && _tabs.SelectedTabPage != _auditTab)
                _tabs.SelectedTabPage = _auditTab;
        };

        ApplyHostOptions(ribbon);
    }

    private void BuildBatchPage(RibbonControl ribbon)
    {
        //var page = new RibbonPage("Batch Reports");
        //ribbon.Pages.Add(page);
        _batchPage = new RibbonPage("Batch Reports");

        ribbon.Pages.Add(_batchPage);
        var dataGroup = new RibbonPageGroup("Data");
        var reportGroup = new RibbonPageGroup("Report");
        //var auditGroup = new RibbonPageGroup("Audit");
        //var designGroup = new RibbonPageGroup("Design");
        //var crystalGroup = new RibbonPageGroup("Crystal Reports");
        var complianceGroup = new RibbonPageGroup("Compliance");
        _batchPage.Groups.AddRange(new[]
        {
            dataGroup, reportGroup, complianceGroup,
        });

        dataGroup.ItemLinks.Add(AsyncButton(ribbon, "Refresh", LoadBatchesAsync));
        dataGroup.ItemLinks.Add(Button(ribbon, "Clear", ClearBatchSelection));
        reportGroup.ItemLinks.Add(AsyncButton(ribbon, "Preview", PreviewAsync));
        reportGroup.ItemLinks.Add(AsyncButton(ribbon, "Print", PrintAsync));
        reportGroup.ItemLinks.Add(AsyncButton(ribbon, "Export PDF", () => ExportAsync(pdf: true)));
        //reportGroup.ItemLinks.Add(AsyncButton(ribbon, "Export Excel", () => ExportAsync(pdf: false)));

        //auditGroup.ItemLinks.Add(AsyncButton(ribbon, "Audit Report", AuditReportPreviewAsync));
        //auditGroup.ItemLinks.Add(AsyncButton(ribbon, "Audit PDF", () => ExportAuditAsync(pdf: true)));
        //auditGroup.ItemLinks.Add(AsyncButton(ribbon, "Audit Excel", () => ExportAuditAsync(pdf: false)));

        //designGroup.ItemLinks.Add(Button(ribbon, "Design Template", DesignTemplate));
        _checkedByButton = Button(
            ribbon,
            "Checked By",
            () => _ = CheckSelectedBatchAsync());

        _approvedByButton = Button(
            ribbon,
            "Approved By",
            () => _ = ApproveSelectedBatchAsync());

        complianceGroup.ItemLinks.Add(_checkedByButton);
        complianceGroup.ItemLinks.Add(_approvedByButton);

        //complianceGroup.ItemLinks.Add(
        //    AsyncButton(
        //        ribbon,
        //        "Verify Audit Chain",
        //        VerifyChainAsync));
        ////crystalGroup.ItemLinks.Add(AsyncButton(ribbon, "Export DataSet", ExportDataSetAsync));
        ////crystalGroup.ItemLinks.Add(Button(ribbon, "Export Schema", ExportSchemaOnly));

        //complianceGroup.ItemLinks.Add(AsyncButton(ribbon, "Verify Audit Chain", VerifyChainAsync));
    }

    /// <summary>
    /// The Alarms ribbon page. Kept separate from the Audit group on purpose: the two
    /// read different databases on different clocks, and putting them side by side in one
    /// group is how an operator ends up comparing a local alarm time against a UTC audit
    /// time. The page's status line always states which source and window were used.
    /// </summary>
    private void BuildAlarmPage(RibbonControl ribbon)
    {
        _alarmPage = new RibbonPage("Alarms");

        ribbon.Pages.Add(_alarmPage);

        var scopeGroup = new RibbonPageGroup("Scope");
        var viewGroup = new RibbonPageGroup("View");
        var reportGroup = new RibbonPageGroup("Alarm Report");
        _alarmPage.Groups.AddRange(new[] { scopeGroup, viewGroup, reportGroup });

        scopeGroup.ItemLinks.Add(AsyncButton(ribbon, "Selected Batch", () => LoadAlarmsForBatchAsync()));
        scopeGroup.ItemLinks.Add(AsyncButton(ribbon, "Date Range\u2026", LoadAlarmsForRangeAsync));

        viewGroup.ItemLinks.Add(AsyncButton(ribbon, "Refresh", RefreshAlarmsAsync));
        viewGroup.ItemLinks.Add(Button(ribbon, "Clear", ClearAlarms));
        //viewGroup.ItemLinks.Add(Button(ribbon, "Alarm Source", ShowAlarmSource));

        reportGroup.ItemLinks.Add(AsyncButton(ribbon, "Preview", AlarmReportPreviewAsync));
        reportGroup.ItemLinks.Add(AsyncButton(ribbon, "Export PDF", () => ExportAlarmsAsync(pdf: true)));
        //reportGroup.ItemLinks.Add(AsyncButton(ribbon, "Export Excel", () => ExportAlarmsAsync(pdf: false)));
    }

    private void BuildWorkspace()
    {
        _tabs = new XtraTabControl { Dock = DockStyle.Fill };

        _batchesTab = new XtraTabPage { Text = "Batches" };
        _grid = new GridControl { Dock = DockStyle.Fill };
        _view = new GridView(_grid);
        _grid.MainView = _view;
        _view.FocusedRowChanged += (_, _) =>
        {
            UpdateSignOffButtons();
        };

        ConfigureGridView(_view);
        _view.RowCellStyle += BatchRowCellStyle;
        _view.DoubleClick += async (_, _) => await PreviewAsync();

        // Grid first (front-most, so it takes the leftover space), filter strip second.
        _batchesTab.Controls.Add(_grid);
        BuildFilterPanel(_batchesTab);

        _alarmsTab = new XtraTabPage { Text = "Alarms" };
        _alarmGrid = new GridControl { Dock = DockStyle.Fill };
        _alarmView = new GridView(_alarmGrid);
        _alarmGrid.MainView = _alarmView;
        ConfigureGridView(_alarmView);
        _alarmView.DoubleClick += async (_, _) => await AlarmReportPreviewAsync();
        _alarmsTab.Controls.Add(_alarmGrid);

        _auditTab = new XtraTabPage { Text = "Audit" };
        _auditGrid = new GridControl { Dock = DockStyle.Fill };
        _auditView = new GridView(_auditGrid);
        _auditGrid.MainView = _auditView;
        ConfigureGridView(_auditView);
        _auditView.DoubleClick += async (_, _) => await AuditReportPreviewAsync();
        _auditTab.Controls.Add(_auditGrid);

        _tabs.TabPages.AddRange(new[] { _batchesTab, _alarmsTab, _auditTab });

        _tabs.SelectedPageChanged += (_, e) =>
        {
            if (Ribbon == null) return;
            if (e.Page == _batchesTab && _batchPage != null && Ribbon.SelectedPage != _batchPage)
                Ribbon.SelectedPage = _batchPage;
            else if (e.Page == _alarmsTab && _alarmPage != null && Ribbon.SelectedPage != _alarmPage)
                Ribbon.SelectedPage = _alarmPage;
            else if (e.Page == _auditTab && _auditPage != null && Ribbon.SelectedPage != _auditPage)
                Ribbon.SelectedPage = _auditPage;
        };

        Controls.Add(_tabs);
    }

    private static void ConfigureGridView(GridView view)
    {
        view.OptionsBehavior.Editable = false;
        view.OptionsView.ShowGroupPanel = false;
        view.OptionsSelection.EnableAppearanceFocusedCell = false;
        view.OptionsSelection.MultiSelect = false;
        view.FocusRectStyle = DrawFocusRectStyle.RowFocus;
        view.OptionsView.ColumnAutoWidth = false;
        view.OptionsView.ShowIndicator = false;
        view.Appearance.HeaderPanel.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        view.Appearance.Row.Font = new Font("Segoe UI", 9F);
        view.RowHeight = 26;
    }

    private void BuildFilterPanel(Control host)
    {
        var panel = new PanelControl
        {
            Dock = DockStyle.Top,
            Height = 48,
            BorderStyle = BorderStyles.NoBorder,
        };

        var lblRecipe = new LabelControl { Text = "Recipe" };
        _recipeCombo = new ComboBoxEdit { Height = 28 };
        _recipeCombo.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        _recipeCombo.Properties.Items.Add("All");   // replaced at InitialLoadAsync with the DB's distinct recipe types
        _recipeCombo.SelectedIndex = 0;

        var lblFrom = new LabelControl { Text = "From" };
        _fromDate = new DateEdit
        {
            Height = 28,
            DateTime = DateTime.Today.AddDays(-30),
        };

        var lblTo = new LabelControl { Text = "To" };
        _toDate = new DateEdit { Height = 28, DateTime = DateTime.Today };

        var lblSearch = new LabelControl { Text = "Batch ID" };
        _search = new TextEdit { Height = 28 };
        _search.Properties.NullValuePrompt = "Enter Batch ID...";
        _search.Properties.ShowNullValuePromptWhenFocused = true;

        var btnSearch = new SimpleButton { Text = "Search", Width = 95, Height = 30 };
        btnSearch.Click += async (_, _) => await LoadBatchesAsync();

        panel.Controls.AddRange(new Control[] { lblRecipe, _recipeCombo, lblFrom, _fromDate, lblTo, _toDate, lblSearch, _search, btnSearch });

        void ArrangeControls()
        {
            int availW = panel.ClientSize.Width;
            if (availW <= 0) return;

            const int comboWidth = 140;
            const int dateWidth = 130;
            const int btnWidth = 95;

            // If wide enough (>= 960px), lay out in a single line
            if (availW >= 960)
            {
                panel.Height = 48;
                int y = 10;
                int x = 12;

                lblRecipe.Location = new Point(x, y + 5);
                x += 50;
                _recipeCombo.Location = new Point(x, y);
                _recipeCombo.Width = comboWidth;
                x += comboWidth + 14;

                lblFrom.Location = new Point(x, y + 5);
                x += 38;
                _fromDate.Location = new Point(x, y);
                _fromDate.Width = dateWidth;
                x += dateWidth + 14;

                lblTo.Location = new Point(x, y + 5);
                x += 24;
                _toDate.Location = new Point(x, y);
                _toDate.Width = dateWidth;
                x += dateWidth + 14;

                lblSearch.Location = new Point(x, y + 5);
                x += 54;

                int remaining = availW - x - btnWidth - 25;
                int searchW = Math.Max(160, Math.Min(320, remaining));
                _search.Location = new Point(x, y);
                _search.Width = searchW;
                x += searchW + 12;

                btnSearch.Location = new Point(x, y - 1);
            }
            else
            {
                // Narrower screen: wrap into 2 rows so nothing is clipped
                panel.Height = 84;
                int row1Y = 8;
                int x1 = 12;

                lblRecipe.Location = new Point(x1, row1Y + 5);
                x1 += 50;
                _recipeCombo.Location = new Point(x1, row1Y);
                _recipeCombo.Width = comboWidth;
                x1 += comboWidth + 14;

                lblFrom.Location = new Point(x1, row1Y + 5);
                x1 += 38;
                _fromDate.Location = new Point(x1, row1Y);
                _fromDate.Width = dateWidth;
                x1 += dateWidth + 14;

                lblTo.Location = new Point(x1, row1Y + 5);
                x1 += 24;
                _toDate.Location = new Point(x1, row1Y);
                _toDate.Width = dateWidth;

                int row2Y = 46;
                int x2 = 12;

                lblSearch.Location = new Point(x2, row2Y + 5);
                x2 += 58;

                int searchW = Math.Max(160, Math.Min(320, availW - x2 - btnWidth - 25));
                _search.Location = new Point(x2, row2Y);
                _search.Width = searchW;
                x2 += searchW + 12;

                btnSearch.Location = new Point(x2, row2Y - 1);
            }
        }

        panel.Resize += (_, _) => ArrangeControls();
        panel.HandleCreated += (_, _) => ArrangeControls();

        host.Controls.Add(panel);
    }

    //private BarButtonItem Button(RibbonControl ribbon, string caption, Action onClick)
    //{
    //    var item = new BarButtonItem { Caption = caption, RibbonStyle = RibbonItemStyles.Large };
    //    item.ItemClick += (_, _) => onClick();
    //    ribbon.Items.Add(item);
    //    return item;
    //}

    //private BarButtonItem AsyncButton(RibbonControl ribbon, string caption, Func<Task> onClick)
    //{
    //    var item = new BarButtonItem { Caption = caption, RibbonStyle = RibbonItemStyles.Large };
    //    item.ItemClick += async (_, _) => await onClick();
    //    ribbon.Items.Add(item);
    //    return item;
    //}
    private BarButtonItem Button(
          RibbonControl ribbon,
          string caption,
          Action onClick)
    {
        var item = new BarButtonItem
        {
            Caption = caption,
            RibbonStyle = RibbonItemStyles.Large
        };

        item.ImageOptions.ImageUri.Uri = GetImageUri(caption);

        item.ItemClick += (_, _) => onClick();

        ribbon.Items.Add(item);

        return item;
    }
    //private BarButtonItem AsyncButton(RibbonControl ribbon, string caption, Func<Task> onClick)
    //{
    //    var item = new BarButtonItem { Caption = caption, RibbonStyle = RibbonItemStyles.Large };
    //    item.ItemClick += async (_, _) => await onClick();
    //    ribbon.Items.Add(item);
    //    return item;
    //}
    private static string GetImageUri(string caption)
    {
        return caption switch
        {
            "Refresh" => "Refresh",
            "Search" => "Find",
            "Clear" => "Delete",

            "Preview" => "Preview",
            "Print" => "Print",

            "Export PDF" => "ExportToPDF",
            "Export Excel" => "ExportToXLSX",

            "Audit Report" => "Report",
            "Audit PDF" => "ExportToPDF",
            "Audit Excel" => "ExportToXLSX",

            "Verify Audit Chain" => "Apply",

            "Design Template" => "Edit",

            "Export DataSet" => "Export",
            "Export Schema" => "Database",

            "Selected Batch" => "Apply",

            "Date Range…" => "Calendar",
            "Date Range..." => "Calendar",

            "Alarm Source" => "Warning",

            _ => "Apply"
        };
    }
    //private BarButtonItem AsyncButton(
    //RibbonControl ribbon,
    //string caption,
    //Func<Task> onClick)
    //{
    //    var item = new BarButtonItem
    //    {
    //        Caption = caption,
    //        RibbonStyle = RibbonItemStyles.Large
    //    };

    //    item.ImageOptions.ImageUri.Uri = GetImageUri(caption);

    //    item.ItemClick += async (_, _) =>
    //    {
    //        item.Enabled = false;
    //        try
    //        {
    //            await onClick();
    //        }
    //        finally
    //        {
    //            item.Enabled = true;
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

        item.ItemClick += async (_, _) =>
        {
            item.Enabled = false;

            try
            {
                await onClick();
            }
            finally
            {
                UpdateSignOffButtons();

                if (caption != "Checked By" &&
                    caption != "Approved By")
                {
                    item.Enabled = true;
                }
            }
        };

        ribbon.Items.Add(item);

        return item;
    }
    // ================================================================ batch data flow
    private async Task InitialLoadAsync()
    {
        try
        {
            var types = await _reader.ListRecipeTypesAsync(_cts.Token);
            if (types.Count > 0)
            {
                _recipeCombo.Properties.Items.Clear();
                _recipeCombo.Properties.Items.Add("All");
                _recipeCombo.Properties.Items.AddRange(types.Cast<object>().ToArray());
                _recipeCombo.SelectedIndex = 0;
            }
        }
        catch { /* keep the static list if the DB is unavailable at startup */ }

        await LoadBatchesAsync();
    }

    private async Task LoadBatchesAsync()
    {
        try
        {
            SetStatus("Loading batches\u2026");
            var type = SelectedFilterType();
            var list = await _reader.ListBatchesAsync(
                type, _fromDate.DateTime.Date, _toDate.DateTime.Date.AddDays(1).AddSeconds(-1),
                _search.Text, take: 1000, _cts.Token);

            _grid.DataSource = list;
            ConfigureBatchColumns();

            if (list.Count > 0)
            {
                _view.FocusedRowHandle = 0;
            }

            UpdateSignOffButtons();

            SetStatus($"{list.Count} batch(es) · provider {_db.Provider}");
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
        void Set(string field, string caption, int width, string? fmt = null)
        {
            var col = _view.Columns[field];
            if (col is null) return;
            col.Caption = caption;
            col.Width = width;
            if (fmt is not null)
            {
                col.DisplayFormat.FormatType = DevExpress.Utils.FormatType.DateTime;
                col.DisplayFormat.FormatString = fmt;
            }
        }
        Set(nameof(BatchListItem.Id), "Id", 60);

        Set(nameof(BatchListItem.Batch_Number), "Batch Number", 150);
        Set(nameof(BatchListItem.Batch_ID), "Batch ID", 150);

        Set(nameof(BatchListItem.Recipe_Name), "Recipe Name", 180);
        Set(nameof(BatchListItem.Product_Name), "Product Name", 180);

        Set(nameof(BatchListItem.StartUser), "Start User", 120);
        Set(nameof(BatchListItem.Enduser), "End User", 120);

        Set(nameof(BatchListItem.Batch_Start), "Batch Start", 160, "dd.MM.yyyy HH:mm:ss");
        Set(nameof(BatchListItem.Batch_End), "Batch End", 160, "dd.MM.yyyy HH:mm:ss");

        Set(nameof(BatchListItem.Checked_By), "Checked By", 120);
        Set(nameof(BatchListItem.Approved_By), "Approved By", 120);

        Set(nameof(BatchListItem.LotNo), "Lot No", 100);
        Set(nameof(BatchListItem.Machine), "Machine", 120);
        _view.BestFitColumns();
    }

    private BatchReportType? SelectedFilterType()
    {
        var t = _recipeCombo.Text;
        return string.IsNullOrWhiteSpace(t) || t.Equals("All", StringComparison.OrdinalIgnoreCase)
            ? null : ParseType(t);
    }

    private static BatchReportType ParseType(string? s) => s?.Trim().ToLowerInvariant() switch
    {
        "production" or "prod" => BatchReportType.Production,
        "cip" => BatchReportType.Cip,
        "sip" => BatchReportType.Sip,
        "drain" => BatchReportType.Drain,
        _ => BatchReportType.Production,
    };

    private BatchListItem? SelectedBatch() => _view.GetFocusedRow() as BatchListItem;

    private async Task<LoadedBatch?> LoadSelectedAsync()
    {
        var batch = SelectedBatch();
        if (batch is null)
        {
            XtraMessageBox.Show(this, "Select a batch first.", "Maximus Reporting",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return null;
        }

        const BatchReportType type = BatchReportType.Production;
        var model = await _reader.LoadAsync(
                        type,
                        batch.Batch_Number ?? string.Empty,
                        batch.LotNo,
                        _cts.Token);
        if (model is null)
        {
            XtraMessageBox.Show(this, $"No data found for batch '{batch.Batch_ID}'.", "Maximus Reporting",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return null;
        }
        model.PrintedBy = !string.IsNullOrWhiteSpace(_host.UserName) ? _host.UserName : Environment.UserName;
        if (model.DataSet != null && model.DataSet.BatchHeader.Rows.Count > 0)
        {
            var r = model.DataSet.BatchHeader.Rows[0];
            r["PrintedBy"] = model.PrintedBy;
            r["GeneratedBy"] = model.PrintedBy;
        }
        return new LoadedBatch(type, model);
    }

    private sealed record LoadedBatch(BatchReportType Type, BatchReportModel Model);

    // ================================================================ batch report actions
    private async Task PreviewAsync()
    {
        //try
        //{
        //    var loaded = await LoadSelectedAsync();
        //    if (loaded is null) return;
        //    var (type, model) = (loaded.Type, loaded.Model);

        //    var report = _factory.CreateBatchReport(type, model);
        //    await _audit.LogAsync("ReportPreviewed", type, model.BatchId, ct: _cts.Token);
        //    //SetStatus(DescribeLoad(model));

        //    using var tool = new ReportPrintTool(report);
        //    tool.ShowRibbonPreviewDialog();
        //}
        //catch (Exception ex)
        //{
        //    XtraMessageBox.Show(
        //        ex.ToString(),
        //        "Preview Error");
        //}
        var loaded = await LoadSelectedAsync();
        if (loaded == null)
            return;

        using var dlg = new ReportOptionsForm();

        if (dlg.ShowDialog() != DialogResult.OK)
            return;

        var reportOptions = dlg.Options;

        var report = _factory.CreateBatchReport(
            loaded.Type,
            loaded.Model,
            reportOptions);

        using var tool = new ReportPrintTool(report);
        ShowReportPreview(tool);
    }

    private void ShowReportPreview(ReportPrintTool tool)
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

    /// <summary>
    /// One line telling the reviewer exactly what went into the report — how many rows
    /// each section holds and which database and time window they came from. This is the
    /// fastest way to tell "the batch had no alarms" from "the alarm query failed".
    /// </summary>
    //private static string DescribeLoad(BatchReportModel m) =>
    //    $"{m.RecipeType} {m.BatchId} \u00B7 process {m.Summaries.Count} \u00B7 " +
    //    $"setpoints {m.Setpoints.Count} \u00B7 alarms {m.Alarms.Count} (offset {m.AlarmOffsetMinutes}) \u00B7 " +
    //    $"audit {m.AuditTrail.Count} (offset {m.AuditOffsetMinutes}) \u00B7 trends {m.Trends.Count}";

    private async Task PrintAsync()
    {
        try
        {
            var loaded = await LoadSelectedAsync();
            if (loaded is null) return;
            var (type, model) = (loaded.Type, loaded.Model);

            var signature = RequireSignature(SignatureMeaning.Printed, $"Print {type} report for batch {model.BatchId}");
            if (_opts.RequireSignOff && signature is null) return;

            var report = _factory.CreateBatchReport(type, model, new ReportOptions());
            await _audit.LogAsync("ReportPrinted", type, model.BatchId, signature: signature, ct: _cts.Token);

            using var tool = new ReportPrintTool(report);
            ShowReportPrint(tool);
        }
        catch (Exception ex) { ShowError("Print failed", ex); }
    }

    private async Task ExportAsync(bool pdf)
    {
        try
        {
            var loaded = await LoadSelectedAsync();
            if (loaded is null) return;
            var (type, model) = (loaded.Type, loaded.Model);

            var signature = RequireSignature(SignatureMeaning.Exported,
                $"Export {type} report for batch {model.BatchId} to {(pdf ? "PDF" : "Excel")}");
            if (_opts.RequireSignOff && signature is null) return;

            var report = _factory.CreateBatchReport(type, model, new ReportOptions());
            var path = pdf
                ? await _export.ExportPdfAsync(report, type, model.BatchId)
                : await _export.ExportXlsxAsync(report, type, model.BatchId);

            await _audit.LogAsync("ReportExported", type, model.BatchId,
                comment: $"Exported to {path}", signature: signature, ct: _cts.Token);

            OfferToReveal(path);
        }
        catch (Exception ex) { ShowError("Export failed", ex); }
    }

    // ================================================================ Crystal hand-off
    /// <summary>
    /// Writes the selected batch's dataset (schema + data) to the configured dataset
    /// folder. This is the artefact a Crystal layout is designed against — see
    /// docs/04-Crystal-Reports-Integration.md.
    /// </summary>
    private async Task ExportDataSetAsync()
    {
        try
        {
            var loaded = await LoadSelectedAsync();
            if (loaded is null) return;
            var (type, model) = (loaded.Type, loaded.Model);

            var ds = model.DataSet ?? BatchReportDataSetBuilder.Build(model, _opts);
            var path = _factory.ExportDataSet(ds, type, model.BatchId);

            await _audit.LogAsync("ReportDataSetExported", type, model.BatchId,
                comment: $"DataSet exported to {path}", ct: _cts.Token);

            SetStatus($"DataSet written \u00B7 {path}");
            OfferToReveal(path);
        }
        catch (Exception ex) { ShowError("DataSet export failed", ex); }
    }

    private void ExportSchemaOnly()
    {
        try
        {
            var path = _factory.ExportSchemaOnly();
            SetStatus($"Schema written \u00B7 {path}");
            OfferToReveal(path);
        }
        catch (Exception ex) { ShowError("Schema export failed", ex); }
    }

    // ================================================================ alarm workspace
    /// <summary>
    /// Loads the alarms for the selected batch, using that batch's own start/end as the
    /// window — the same window the batch report's Batch Alarms section uses, so the two
    /// views can never disagree.
    /// </summary>
    private async Task LoadAlarmsForBatchAsync()
    {
        var batch = SelectedBatch();
        if (batch is null)
        {
            _tabs.SelectedTabPage = _batchesTab;
            XtraMessageBox.Show(this, "Select a batch on the Batches tab first.", "Alarms",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var from = batch.Batch_Start ?? DateTime.Today;
        var to = batch.Batch_End ?? DateTime.Now;
        if (to < from) to = from;

        await LoadAlarmsAsync(from, to, batch.Batch_Number, batch.LotNo);
    }

    private async Task LoadAlarmsForRangeAsync()
    {
        using var dlg = _sp.GetRequiredService<AuditRangeForm>();
        dlg.Configure("Alarm Report \u2014 Select Window",
            "Times are in local site time. Alarms are read from the Maximus database, which " +
            "stores them on the local clock \u2014 no offset is applied.");

        var batch = SelectedBatch();
        if (batch?.Batch_Start is { } s)
            dlg.Preset(s, batch.Batch_End ?? DateTime.Now);

        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        await LoadAlarmsAsync(dlg.FromLocal, dlg.ToLocal, batch?.Batch_Number, batch?.LotNo);
    }

    private async Task LoadAlarmsAsync(
        DateTime from, DateTime to, string? batchId,string? lotNo)
    {
        try
        {
            _tabs.SelectedTabPage = _alarmsTab;

            if (!_alarmReader.HasAlarmQuery)
            {
                SetStatus("No alarm query configured.");
                XtraMessageBox.Show(this,
                    "No alarm query is configured.\n\nSet \"Ccs:Database:AlarmsQuery\" in appsettings.json.",
                    "Alarms", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            SetStatus("Loading alarms\u2026");
            var rows = await _alarmReader.QueryAlarmsAsync(from, to, batchId, lotNo, _cts.Token);

            _alarmModel = new AlarmReportModel
            {
                FromLocal = from,
                ToLocal = to,
                BatchId = batchId,
                Lotno = lotNo,

                PrintedBy = _host.UserName,
                Rows = rows.ToList(),
            };

            _alarmGrid.DataSource = _alarmModel.Rows;
            ConfigureAlarmColumns();

            SetStatus($"{rows.Count} alarm(s) \u00B7 {_alarmModel.SubjectText} \u00B7 " +
                      $"offset {_alarmReader.AlarmOffsetMinutes} min (local)");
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
        void Set(string field, string caption, int width)
        {
            var col = _alarmView.Columns[field];
            if (col is null) return;
            col.Caption = caption;
            col.Width = width;
        }
        Set(nameof(AlarmRow.DateText), "Date", 100);
        Set(nameof(AlarmRow.TimeText), "Time", 90);
        Set(nameof(AlarmRow.AlarmType), "Type", 90);
        Set(nameof(AlarmRow.State), "Status", 70);
        Set(nameof(AlarmRow.Message), "Message text", 420);
        Set(nameof(AlarmRow.Source), "Source", 140);
        Set(nameof(AlarmRow.Priority), "Priority", 80);
        Set(nameof(AlarmRow.UserName), "User", 120);
        _alarmView.BestFitColumns();
    }

    private async Task RefreshAlarmsAsync()
    {
        if (_alarmModel is null)
        {
            await LoadAlarmsForBatchAsync();
            return;
        }
        await LoadAlarmsAsync(_alarmModel.FromLocal, _alarmModel.ToLocal, _alarmModel.BatchId, _alarmModel.Lotno);
    }

    private void ClearAlarms()
    {
        _alarmModel = null;
        _alarmGrid.DataSource = null;
        SetStatus("Alarm list cleared.");
    }

    /// <summary>
    /// States, in plain language, which database each of the two time-sensitive sections
    /// reads and what offset it applies. Worth a click before signing a batch record.
    /// </summary>
    private void ShowAlarmSource()
    {
        var text =
            "Batch Alarms\r\n" +
            $"  {_alarmReader.AlarmSourceDescription}\r\n" +
            $"  Window applied in LOCAL time (offset {_alarmReader.AlarmOffsetMinutes} min).\r\n\r\n" +
            "Audit Logs\r\n" +
            $"  {(_auditReader.IsConfigured ? _auditReader.SourceDescription : "Not configured (Ccs:AuditDatabase)")}\r\n" +
            $"  Window shifted by {_auditReader.UtcOffsetMinutes} min onto the stored UTC basis.\r\n\r\n" +
            "Both sections are windowed on the same batch start and end time.";

        XtraMessageBox.Show(this, text, "Alarm & audit sources",
            MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private bool EnsureAlarms()
    {
        if (_alarmModel is not null) return true;
        XtraMessageBox.Show(this,
            "Load alarms first \u2014 use \"Selected Batch\" or \"Date Range\u2026\".",
            "Alarm Report", MessageBoxButtons.OK, MessageBoxIcon.Information);
        return false;
    }

    private async Task AlarmReportPreviewAsync()
    {
        try
        {
            if (!EnsureAlarms()) return;
            var report = _factory.CreateAlarmReport(_alarmModel!, _alarmReader.AlarmSourceDescription);
            await _audit.LogSubjectAsync("AlarmReportPreviewed",
                $"Alarm report {_alarmModel!.SubjectText}", ct: _cts.Token);

            using var tool = new ReportPrintTool(report);
            ShowReportPreview(tool);
        }
        catch (Exception ex) { ShowError("Alarm report failed", ex); }
    }

    private async Task ExportAlarmsAsync(bool pdf)
    {
        try
        {
            if (!EnsureAlarms()) return;

            var signature = RequireSignature(SignatureMeaning.Exported,
                $"Export alarm report {_alarmModel!.SubjectText} to {(pdf ? "PDF" : "Excel")}");
            if (_opts.RequireSignOff && signature is null) return;

            var report = _factory.CreateAlarmReport(_alarmModel!, _alarmReader.AlarmSourceDescription);
            var path = pdf
                ? await _export.ExportPdfAsync(report, "Alarms")
                : await _export.ExportXlsxAsync(report, "Alarms");

            await _audit.LogSubjectAsync("AlarmReportExported",
                $"Alarm report {_alarmModel!.SubjectText}",
                comment: $"Exported to {path}", signature: signature, ct: _cts.Token);

            OfferToReveal(path);
        }
        catch (Exception ex) { ShowError("Alarm export failed", ex); }
    }

    // ================================================================ audit report & workspace
    private async Task PickAuditRangeAsync()
    {
        using var dlg = _sp.GetRequiredService<AuditRangeForm>();
        dlg.Configure("Audit Report \u2014 Select Window",
            "Times are in local site time. SYSTEM entries are excluded automatically. " +
            $"The window is shifted by {_auditReader.UtcOffsetMinutes} minutes onto the stored UTC basis.");

        if (_auditFrom.HasValue && _auditTo.HasValue)
            dlg.Preset(_auditFrom.Value, _auditTo.Value);
        else
        {
            var batch = SelectedBatch();
            if (batch?.Batch_Start is { } s)
                dlg.Preset(s, batch.Batch_End ?? DateTime.Now);
        }

        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        _auditFrom = dlg.FromLocal;
        _auditTo = dlg.ToLocal;

        await LoadAuditAsync(_auditFrom.Value, _auditTo.Value);
    }

    private async Task RefreshAuditAsync()
    {
        if (!_auditFrom.HasValue || !_auditTo.HasValue)
        {
            await PickAuditRangeAsync();
            return;
        }
        await LoadAuditAsync(_auditFrom.Value, _auditTo.Value);
    }

    private void ClearAudit()
    {
        _auditFrom = null;
        _auditTo = null;
        _auditModel = null;
        if (_auditGrid != null)
            _auditGrid.DataSource = null;
        SetStatus("Audit list cleared.");
    }

    private async Task<(AuditReportModel Model, bool Ok)> LoadAuditAsync(DateTime fromLocal, DateTime toLocal)
    {
        if (!_auditReader.IsConfigured)
        {
            XtraMessageBox.Show(this,
                "The audit database is not configured.\n\nSet \"Ccs:AuditDatabase\" (Enabled + ConnectionString) " +
                "in appsettings.json to enable the audit report.",
                "Audit Report", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return (null!, false);
        }

        try
        {
            if (_auditTab != null && _tabs != null)
                _tabs.SelectedTabPage = _auditTab;

            SetStatus("Loading audit trail\u2026");
            await _auditReader.EnsureReachableAsync(_cts.Token);
            var rows = await _auditReader.QueryAuditAsync(fromLocal, toLocal, _cts.Token);

            var model = new AuditReportModel
            {
                FromLocal = fromLocal,
                ToLocal = toLocal,
                PrintedBy = _host.UserName,
                DateTimeFormat = _opts.DateTimeFormat,
                Rows = rows.ToList(),
            };

            _auditModel = model;
            _auditFrom = fromLocal;
            _auditTo = toLocal;

            if (_auditGrid != null)
            {
                _auditGrid.DataSource = model.Rows;
                ConfigureAuditColumns();
            }

            SetStatus($"{rows.Count} audit entr{(rows.Count == 1 ? "y" : "ies")} \u00B7 {model.WindowText}");
            return (model, true);
        }
        catch (Exception ex)
        {
            SetStatus("Audit load failed");
            ShowError("Unable to load the audit trail", ex);
            return (null!, false);
        }
    }

    private void ConfigureAuditColumns()
    {
        if (_auditView == null) return;

        _auditView.PopulateColumns();
        foreach (DevExpress.XtraGrid.Columns.GridColumn c in _auditView.Columns)
        {
            c.Visible = false;
        }

        var cols = _opts?.AuditColumns;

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

    private async Task<(AuditReportModel Model, bool Ok)> BuildAuditModelAsync()
    {
        if (_auditModel != null && _auditFrom.HasValue && _auditTo.HasValue)
        {
            return (_auditModel, true);
        }

        using var dlg = _sp.GetRequiredService<AuditRangeForm>();
        dlg.Configure("Audit Report \u2014 Select Window",
            "Times are in local site time. SYSTEM entries are excluded automatically. " +
            $"The window is shifted by {_auditReader.UtcOffsetMinutes} minutes onto the stored UTC basis.");

        if (_auditFrom.HasValue && _auditTo.HasValue)
            dlg.Preset(_auditFrom.Value, _auditTo.Value);
        else
        {
            var batch = SelectedBatch();
            if (batch?.Batch_Start is { } s)
                dlg.Preset(s, batch.Batch_End ?? DateTime.Now);
        }

        if (dlg.ShowDialog(this) != DialogResult.OK) return (null!, false);

        return await LoadAuditAsync(dlg.FromLocal, dlg.ToLocal);
    }

    private async Task AuditReportPreviewAsync()
    {
        try
        {
            var (model, ok) = await BuildAuditModelAsync();
            if (!ok) return;

            var report = _factory.CreateAuditReport(model);
            await _audit.LogSubjectAsync("AuditReportPreviewed", $"Audit report {model.WindowText}", ct: _cts.Token);

            using var tool = new ReportPrintTool(report);
            ShowReportPreview(tool);
        }
        catch (Exception ex) { ShowError("Audit report failed", ex); }
    }

    private async Task ExportAuditAsync(bool pdf)
    {
        try
        {
            var (model, ok) = await BuildAuditModelAsync();
            if (!ok) return;

            var signature = RequireSignature(SignatureMeaning.Exported,
                $"Export audit report {model.WindowText} to {(pdf ? "PDF" : "Excel")}");
            if (_opts.RequireSignOff && signature is null) return;

            var report = _factory.CreateAuditReport(model);
            var path = pdf
                ? await _export.ExportPdfAsync(report, "Audit")
                : await _export.ExportXlsxAsync(report, "Audit");

            await _audit.LogSubjectAsync("AuditReportExported", $"Audit report {model.WindowText}",
                comment: $"Exported to {path}", signature: signature, ct: _cts.Token);

            OfferToReveal(path);
        }
        catch (Exception ex) { ShowError("Audit export failed", ex); }
    }

    // ================================================================ designer / compliance
    private void DesignTemplate()
    {
        //try
        //{
        //    var batch = SelectedBatch();
        //    const BatchReportType type = BatchReportType.Production;

        //    var report = _factory.CreateBatchReport(type);
        //    var tool = new ReportDesignTool(report);
        //    tool.ShowRibbonDesignerDialog();

        //    if (XtraMessageBox.Show(this,
        //            $"Save this layout as the override for {type} reports?\n\n{_factory.RepxPathFor(type)}",
        //            "Save template", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
        //    {
        //        _factory.EnsureTemplateDirectory();
        //        tool.Report.SaveLayoutToXml(_factory.RepxPathFor(type));
        //        SetStatus($"Saved {type} template override.");
        //    }
        //}
        //catch (Exception ex) { ShowError("Designer failed", ex); }
    }

    private async Task VerifyChainAsync()
    {
        try
        {
            SetStatus("Verifying audit chain\u2026");
            await using var scope = _sp.CreateAsyncScope();
            var auditSvc = scope.ServiceProvider.GetRequiredService<IAuditService>();
            var ok = await auditSvc.VerifyChainAsync(_cts.Token);

            if (ok)
            {
                SetStatus("Audit chain intact.");
                XtraMessageBox.Show(this, "The audit trail hash chain is intact.", "Audit verification",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                SetStatus("Audit chain BROKEN.");
                XtraMessageBox.Show(this,
                    "The audit trail hash chain failed verification. Investigate potential tampering.",
                    "Audit verification", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        catch (Exception ex) { ShowError("Audit verification failed", ex); }
    }
    //private void ClearBatchSelection()
    //{
    //    _view.ClearSelection();
    //    _view.FocusedRowHandle = DevExpress.XtraGrid.GridControl.InvalidRowHandle;

    //    _recipeCombo.SelectedIndex = 0;
    //    _search.Text = string.Empty;
    //    _fromDate.DateTime = DateTime.Today.AddDays(-30);
    //    _toDate.DateTime = DateTime.Today;

    //    _grid.DataSource = null;

    //    SetStatus("Batch selection cleared.");
    //}
    private void ClearBatchSelection()
    {
        _view.ClearSelection();
        _view.FocusedRowHandle = DevExpress.XtraGrid.GridControl.InvalidRowHandle;

        _recipeCombo.SelectedIndex = 0;
        _search.Text = string.Empty;
        _fromDate.DateTime = DateTime.Today.AddDays(-30);
        _toDate.DateTime = DateTime.Today;

        _grid.DataSource = null;

        UpdateSignOffButtons();

        SetStatus("Batch selection cleared.");
    }
    // ================================================================ helpers
    private ESignature? RequireSignature(SignatureMeaning meaning, string context)
    {
        if (!_opts.RequireSignOff) return null;
        using var form = _sp.GetRequiredService<SignOffForm>();
        form.Initialize(meaning, context);
        return form.ShowDialog(this) == DialogResult.OK ? form.Signature : null;
    }

    private void OfferToReveal(string path)
    {
        if (XtraMessageBox.Show(this, $"Saved:\n{path}\n\nOpen the containing folder?", "Export complete",
                MessageBoxButtons.YesNo, MessageBoxIcon.Information) != DialogResult.Yes) return;

        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = $"/select,\"{path}\"",
            UseShellExecute = true,
        });
    }
    private async Task PrintAuditAsync()
    {
        var (model, ok) = await BuildAuditModelAsync();
        if (!ok)
            return;

        var signature = RequireSignature(
            SignatureMeaning.Printed,
            $"Print audit report {model.WindowText}");

        if (_opts.RequireSignOff && signature == null)
            return;

        var report = _factory.CreateAuditReport(model);

        await _audit.LogSubjectAsync(
            "AuditReportPrinted",
            $"Audit report {model.WindowText}",
            signature: signature,
            ct: _cts.Token);

        using var tool = new ReportPrintTool(report);
        ShowReportPrint(tool);
    }
    private void SetStatus(string text) => _status.Caption = text;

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
    private void UpdateSignOffButtons()
    {
        var batch = SelectedBatch();

        if (batch is null)
        {
            _checkedByButton.Enabled = false;
            _approvedByButton.Enabled = false;
            return;
        }

        if (!_winCcUser.ESignatureEnabled)
        {
            _checkedByButton.Enabled = false;
            _approvedByButton.Enabled = false;
            return;
        }

        bool checkedPending =
            string.IsNullOrWhiteSpace(batch.Checked_By) ||
            batch.Checked_By.Trim().Equals(
                "Pending",
                StringComparison.OrdinalIgnoreCase);

        bool approvedPending =
            string.IsNullOrWhiteSpace(batch.Approved_By) ||
            batch.Approved_By.Trim().Equals(
                "Pending",
                StringComparison.OrdinalIgnoreCase);

        bool checkedCompleted =
            !checkedPending;

        bool canCheck =
            _winCcUser.CurrentUserGroupId ==
            _winCcUser.CheckedByGroupId;

        bool canApprove =
            _winCcUser.CurrentUserGroupId ==
            _winCcUser.ApprovedByGroupId;

        // Checked By button
        _checkedByButton.Enabled =
            checkedPending &&
            canCheck;

        // Approved By button
        // Approval is allowed only after Checked By is completed.
        _approvedByButton.Enabled =
            checkedCompleted &&
            approvedPending &&
            canApprove;
    }
    private async Task CheckSelectedBatchAsync()
    {
        var batch = SelectedBatch();

        if (batch is null)
        {
            XtraMessageBox.Show(
                this,
                "Select a batch first.",
                "Check Batch",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);

            return;
        }

        if (!_winCcUser.ESignatureEnabled)
        {
            XtraMessageBox.Show(
                this,
                "Electronic signature is disabled in WinCC.",
                "Check Batch",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);

            return;
        }

        bool checkPending =
            string.IsNullOrWhiteSpace(batch.Checked_By) ||
            batch.Checked_By.Trim().Equals(
                "Pending",
                StringComparison.OrdinalIgnoreCase);

        if (!checkPending)
        {
            XtraMessageBox.Show(
                this,
                "This batch has already been checked.",
                "Check Batch",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);

            return;
        }

        if (_winCcUser.CurrentUserGroupId !=
            _winCcUser.CheckedByGroupId)
        {
            XtraMessageBox.Show(
                this,
                "You do not have permission to check this batch.",
                "Check Batch",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);

            return;
        }

        var username = _host.UserName;

        if (string.IsNullOrWhiteSpace(username))
        {
            username = Environment.UserName;
        }

        var now = DateTime.Now;

        try
        {
            SetStatus($"Checking batch {batch.Batch_ID}...");

            var success = await _reader.MarkBatchCheckedAsync(
                batch.Id,
                username,
                now,
                _cts.Token);

            if (!success)
            {
                XtraMessageBox.Show(
                    this,
                    "The batch was not updated. It may have already been checked by another user.",
                    "Check Batch",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);

                await LoadBatchesAsync();
                return;
            }

            // Update the object currently displayed by the grid.
            batch.Checked_By = username;

            // If these properties exist in BatchListItem:
            batch.Checked_By_Date = now.ToString("dd.MM.yyyy HH:mm:ss");

            _view.RefreshRow(_view.FocusedRowHandle);

            SetStatus(
                $"Batch {batch.Batch_ID} checked by {username} at {now:yyyy-MM-dd HH:mm:ss}");

            UpdateSignOffButtons();
        }
        catch (Exception ex)
        {
            ShowError("Check batch failed", ex);
        }
    }

    private async Task ApproveSelectedBatchAsync()
    {
        var batch = SelectedBatch();

        if (batch is null)
        {
            XtraMessageBox.Show(
                this,
                "Select a batch first.",
                "Approve Batch",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);

            return;
        }

        if (!_winCcUser.ESignatureEnabled)
        {
            XtraMessageBox.Show(
                this,
                "Electronic signature is disabled in WinCC.",
                "Approve Batch",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);

            return;
        }

        bool checkedPending =
            string.IsNullOrWhiteSpace(batch.Checked_By) ||
            batch.Checked_By.Trim().Equals(
                "Pending",
                StringComparison.OrdinalIgnoreCase);

        if (checkedPending)
        {
            XtraMessageBox.Show(
                this,
                "The batch must be checked before it can be approved.",
                "Approve Batch",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);

            return;
        }

        bool approvalPending =
            string.IsNullOrWhiteSpace(batch.Approved_By) ||
            batch.Approved_By.Trim().Equals(
                "Pending",
                StringComparison.OrdinalIgnoreCase);

        if (!approvalPending)
        {
            XtraMessageBox.Show(
                this,
                "This batch has already been approved.",
                "Approve Batch",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);

            return;
        }

        if (_winCcUser.CurrentUserGroupId !=
            _winCcUser.ApprovedByGroupId)
        {
            XtraMessageBox.Show(
                this,
                "You do not have permission to approve this batch.",
                "Approve Batch",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);

            return;
        }

        var username = _host.UserName;

        if (string.IsNullOrWhiteSpace(username))
        {
            username = Environment.UserName;
        }

        var now = DateTime.Now;

        try
        {
            SetStatus($"Approving batch {batch.Batch_ID}...");

            var success = await _reader.MarkBatchApprovedAsync(
                batch.Id,
                username,
                now,
                _cts.Token);

            if (!success)
            {
                XtraMessageBox.Show(
                    this,
                    "The batch was not updated. It may have already been approved by another user.",
                    "Approve Batch",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);

                await LoadBatchesAsync();
                return;
            }

            batch.Approved_By = username;

            // If this property exists in BatchListItem:
            batch.Approved_By_Date = now.ToString("dd.MM.yyyy HH:mm:ss");

            _view.RefreshRow(_view.FocusedRowHandle);

            SetStatus(
                $"Batch {batch.Batch_ID} approved by {username} at {now:yyyy-MM-dd HH:mm:ss}");

            UpdateSignOffButtons();
        }
        catch (Exception ex)
        {
            ShowError("Approve batch failed", ex);
        }
    }
    private void BatchRowCellStyle(
    object sender,
    RowCellStyleEventArgs e)
    {
        if (e.RowHandle < 0)
            return;

        var batch = _view.GetRow(e.RowHandle) as BatchListItem;

        if (batch is null)
            return;

        if (e.Column.FieldName == nameof(BatchListItem.Checked_By))
        {
            bool checkedDone =
                !string.IsNullOrWhiteSpace(batch.Checked_By) &&
                !batch.Checked_By.Trim().Equals(
                    "Pending",
                    StringComparison.OrdinalIgnoreCase);

            if (checkedDone)
            {
                e.Appearance.BackColor = Color.LightGreen;
                e.Appearance.ForeColor = Color.DarkGreen;
            }
            else
            {
                e.Appearance.BackColor = Color.LightGray;
                e.Appearance.ForeColor = Color.DimGray;
            }
        }

        if (e.Column.FieldName == nameof(BatchListItem.Approved_By))
        {
            bool approvedDone =
                !string.IsNullOrWhiteSpace(batch.Approved_By) &&
                !batch.Approved_By.Trim().Equals(
                    "Pending",
                    StringComparison.OrdinalIgnoreCase);

            if (approvedDone)
            {
                e.Appearance.BackColor = Color.LightGreen;
                e.Appearance.ForeColor = Color.DarkGreen;
            }
            else
            {
                e.Appearance.BackColor = Color.LightGray;
                e.Appearance.ForeColor = Color.DimGray;
            }
        }
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) _cts.Dispose();
        base.Dispose(disposing);
    }
}
