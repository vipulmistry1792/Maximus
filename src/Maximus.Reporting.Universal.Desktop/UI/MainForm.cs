using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using DevExpress.XtraBars;
using DevExpress.XtraBars.Navigation;
using DevExpress.XtraBars.Ribbon;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraPrinting.Preview;
using DevExpress.XtraReports.UserDesigner;
using DevExpress.XtraTab;
using Maximus.AI.Agent;
using Maximus.Reporting.Engine.Abstractions;
using Maximus.Reporting.Engine.Compliance;
using Maximus.Reporting.Engine.Configuration;
using Maximus.Reporting.Engine.Dashboards;
using Maximus.Reporting.Engine.Data;
using Maximus.Reporting.Engine.Import;
using Maximus.Reporting.Engine.Logbooks;
using Maximus.Reporting.Engine.Models;
using Maximus.Reporting.Engine.Packaging;
using Maximus.Reporting.Engine.Reports;
using Maximus.Reporting.Engine.Security;

namespace Maximus.Reporting.Universal.Desktop.UI;

/// <summary>
/// Universal Desktop Reporting & Studio Shell.
/// Features a dynamic <see cref="AccordionControl"/> catalog, multi-tab <see cref="DocumentViewer"/> workspace,
/// Bulk Export, Sample Format Importer, DevExpress <c>.repx</c> Designer, <c>.maxpkg</c> packager, and Part 11 Audit verifier.
/// </summary>
public sealed class MainForm : RibbonForm
{
    private readonly UnifiedReportingConfig _config;
    private readonly IDataSourceRegistry _registry;
    private readonly CatalogLoader _catalogLoader;
    private readonly UniversalReportExecutor _executor;
    private readonly DashboardDataExecutor _dashboardExecutor;
    private readonly UniversalReportFactory _factory;
    private readonly TemplateImportService _importer;
    private readonly AuditChainService _auditChain;
    private readonly SignatureAndSnapshotService _signService;
    private readonly LogbookService _logbookService;
    private readonly AutonomousAiAgentService? _agent;
    private readonly AgentToolRegistry? _agentTools;
    private readonly TenantContext? _tenant;

    private AccordionControl _nav = null!;
    private XtraTabControl _workspaceTabs = null!;
    private BarStaticItem _statusItem = null!;

    public MainForm(
        UnifiedReportingConfig config,
        IDataSourceRegistry registry,
        CatalogLoader catalogLoader,
        UniversalReportExecutor executor,
        DashboardDataExecutor dashboardExecutor,
        UniversalReportFactory factory,
        TemplateImportService importer,
        AuditChainService auditChain,
        SignatureAndSnapshotService signService,
        LogbookService logbookService,
        AutonomousAiAgentService? agent = null,
        AgentToolRegistry? agentTools = null,
        TenantContext? tenant = null)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _catalogLoader = catalogLoader ?? throw new ArgumentNullException(nameof(catalogLoader));
        _executor = executor ?? throw new ArgumentNullException(nameof(executor));
        _dashboardExecutor = dashboardExecutor ?? throw new ArgumentNullException(nameof(dashboardExecutor));
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
        _importer = importer ?? throw new ArgumentNullException(nameof(importer));
        _auditChain = auditChain ?? throw new ArgumentNullException(nameof(auditChain));
        _signService = signService ?? throw new ArgumentNullException(nameof(signService));
        _logbookService = logbookService ?? throw new ArgumentNullException(nameof(logbookService));
        _agent = agent;
        _agentTools = agentTools;
        _tenant = tenant;

        Text = $"{_config.SystemName} — Universal Desktop";
        Width = 1400;
        Height = 860;
        StartPosition = FormStartPosition.CenterScreen;

        BuildUi();
        Load += async (_, _) => await PopulateCatalogAsync();
    }

    private void BuildUi()
    {
        var ribbon = new RibbonControl { Dock = DockStyle.Top };
        var reportsPage = new RibbonPage("Reporting Hub");

        var dsGroup = new RibbonPageGroup("DataSources & Catalog");
        var testDsBtn = new BarButtonItem(ribbon.Manager, "Test DataSources");
        testDsBtn.ItemClick += async (_, _) => await TestAllDataSourcesAsync();
        var reloadBtn = new BarButtonItem(ribbon.Manager, "Refresh Catalog");
        reloadBtn.ItemClick += async (_, _) => await PopulateCatalogAsync();
        dsGroup.ItemLinks.AddRange(new BarItem[] { testDsBtn, reloadBtn });

        var studioGroup = new RibbonPageGroup("Studio & Packaging");
        var designerBtn = new BarButtonItem(ribbon.Manager, ".repx Designer");
        designerBtn.ItemClick += (_, _) => OpenDesignerForActiveTab();
        var importSampleBtn = new BarButtonItem(ribbon.Manager, "Import Excel/PDF/JPG");
        importSampleBtn.ItemClick += async (_, _) => await ImportSampleFormatAsync();
        var exportPkgBtn = new BarButtonItem(ribbon.Manager, "Export .maxpkg");
        exportPkgBtn.ItemClick += (_, _) => ExportMaxPackage();
        var importPkgBtn = new BarButtonItem(ribbon.Manager, "Import .maxpkg");
        importPkgBtn.ItemClick += (_, _) => ImportMaxPackage();
        studioGroup.ItemLinks.AddRange(new BarItem[] { designerBtn, importSampleBtn, exportPkgBtn, importPkgBtn });

        var complianceGroup = new RibbonPageGroup("21 CFR Part 11");
        var verifyAuditBtn = new BarButtonItem(ribbon.Manager, "Verify Audit Chain");
        verifyAuditBtn.ItemClick += async (_, _) => await VerifyAuditChainAsync();
        complianceGroup.ItemLinks.Add(verifyAuditBtn);

        var aiGroup = new RibbonPageGroup("AI Assistant");
        var openAiBtn = new BarButtonItem(ribbon.Manager, "Open AI Chat");
        openAiBtn.ItemClick += (_, _) => OpenAiAssistantTab();
        aiGroup.ItemLinks.Add(openAiBtn);

        reportsPage.Groups.AddRange(new[] { dsGroup, studioGroup, complianceGroup, aiGroup });
        ribbon.Pages.Add(reportsPage);

        var statusBar = new RibbonStatusBar { Ribbon = ribbon, Dock = DockStyle.Bottom };
        _statusItem = new BarStaticItem { Caption = $"Ready — {_registry.GetAll().Count} DataSource(s)" };
        statusBar.ItemLinks.Add(_statusItem);

        var split = new SplitContainerControl { Dock = DockStyle.Fill, SplitterPosition = 260 };
        _nav = new AccordionControl { Dock = DockStyle.Fill, ViewType = AccordionControlViewType.HamburgerMenu };
        split.Panel1.Controls.Add(_nav);

        _workspaceTabs = new XtraTabControl
        {
            Dock = DockStyle.Fill,
            ClosePageButtonShowMode = ClosePageButtonShowMode.InAllTabPageHeaders
        };
        _workspaceTabs.CloseButtonClick += (_, e) =>
        {
            if (e is DevExpress.XtraTab.ViewInfo.ClosePageButtonEventArgs args && args.Page is XtraTabPage tab)
                _workspaceTabs.TabPages.Remove(tab);
        };
        split.Panel2.Controls.Add(_workspaceTabs);

        Controls.Add(split);
        Controls.Add(statusBar);
        Controls.Add(ribbon);
        Ribbon = ribbon;
        StatusBar = statusBar;
    }

    private async Task PopulateCatalogAsync()
    {
        var catalog = await _catalogLoader.LoadReportCatalogAsync(_config);
        _nav.Elements.Clear();

        foreach (var group in catalog.Where(r => r.ShowInDesktop).OrderBy(r => r.SortOrder).GroupBy(r => r.Category))
        {
            var accGroup = new AccordionControlElement(ElementStyle.Group) { Text = group.Key, Expanded = true };
            foreach (var report in group)
            {
                var item = new AccordionControlElement(ElementStyle.Item) { Text = report.DisplayName, Tag = report };
                item.Click += (_, _) => OpenReportTab(report);
                accGroup.Elements.Add(item);
            }
            _nav.Elements.Add(accGroup);
        }

        if (_workspaceTabs.TabPages.Count == 0)
        {
            var first = catalog.FirstOrDefault(r => r.ShowInDesktop);
            if (first != null) OpenReportTab(first);
        }
        _statusItem.Caption = $"Catalog ready — {_registry.GetAll().Count} DataSource(s), {catalog.Count} Report(s)";
    }

    private void OpenReportTab(ReportCatalogEntry report)
    {
        var existing = _workspaceTabs.TabPages.FirstOrDefault(p => Equals((p.Tag as TabContext)?.Report.ReportKey, report.ReportKey));
        if (existing != null)
        {
            _workspaceTabs.SelectedTabPage = existing;
            return;
        }

        var page = new XtraTabPage { Text = report.DisplayName };

        // Top filter & action bar inside tab
        var toolbar = new PanelControl { Dock = DockStyle.Top, Height = 38 };
        var searchEdit = new TextEdit { Left = 8, Top = 7, Width = 180 };
        searchEdit.Properties.NullValuePrompt = "Search batch / text...";
        var fromEdit = new DateEdit { Left = 196, Top = 7, Width = 115, DateTime = DateTime.Today.AddDays(-30) };
        var toEdit = new DateEdit { Left = 318, Top = 7, Width = 115, DateTime = DateTime.Now };

        var loadBtn = new SimpleButton { Text = "Load Rows", Left = 442, Top = 6, Width = 90 };
        var previewBtn = new SimpleButton { Text = "Preview", Left = 538, Top = 6, Width = 80 };
        var pdfBtn = new SimpleButton { Text = "Export PDF", Left = 624, Top = 6, Width = 90 };
        var bulkBtn = new SimpleButton { Text = "Bulk Export", Left = 720, Top = 6, Width = 95 };
        toolbar.Controls.AddRange(new Control[] { searchEdit, fromEdit, toEdit, loadBtn, previewBtn, pdfBtn, bulkBtn });

        var innerSplit = new SplitContainerControl { Dock = DockStyle.Fill, Horizontal = false, SplitterPosition = 220 };
        var grid = new GridControl { Dock = DockStyle.Fill };
        var view = new GridView(grid);
        view.OptionsSelection.MultiSelect = true;
        grid.MainView = view;
        innerSplit.Panel1.Controls.Add(grid);

        var viewer = new DocumentViewer { Dock = DockStyle.Fill };
        innerSplit.Panel2.Controls.Add(viewer);

        var ctx = new TabContext(report, grid, view, viewer, searchEdit, fromEdit, toEdit);
        page.Tag = ctx;

        loadBtn.Click += async (_, _) => await LoadTabRowsAsync(ctx);
        previewBtn.Click += async (_, _) => await PreviewSelectedRowAsync(ctx);
        pdfBtn.Click += async (_, _) => await ExportSelectedRowAsync(ctx, "pdf");
        bulkBtn.Click += async (_, _) => await BulkExportSelectedRowsAsync(ctx);

        page.Controls.Add(innerSplit);
        page.Controls.Add(toolbar);
        _workspaceTabs.TabPages.Add(page);
        _workspaceTabs.SelectedTabPage = page;
    }

    private async Task LoadTabRowsAsync(TabContext ctx)
    {
        try
        {
            var p = BuildTabParams(ctx);
            var res = await _executor.QueryListAsync(ctx.Report.ReportKey, p);
            ctx.Grid.DataSource = res.Rows;
            ctx.View.PopulateColumns();
            _statusItem.Caption = $"Loaded {res.Rows.Rows.Count} row(s) for '{ctx.Report.DisplayName}' in {res.ElapsedMs} ms";
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(ex.Message, "Load Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private async Task PreviewSelectedRowAsync(TabContext ctx)
    {
        try
        {
            var p = BuildParamsForFocusedRow(ctx);
            var payload = await _executor.LoadPayloadAsync(ctx.Report.ReportKey, p, ctx.Report.DefaultTemplateKey, Environment.UserName);
            var doc = _factory.CreateReport(payload);
            doc.CreateDocument();
            ctx.Viewer.DocumentSource = doc;
            _statusItem.Caption = $"Previewed '{ctx.Report.DisplayName}'";
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(ex.Message, "Preview Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private async Task ExportSelectedRowAsync(TabContext ctx, string format)
    {
        using var sfd = new SaveFileDialog { Filter = "PDF|*.pdf|Excel|*.xlsx|CSV|*.csv", FileName = $"{ctx.Report.ReportKey}_{DateTime.Now:yyyyMMdd_HHmm}.pdf" };
        if (sfd.ShowDialog(this) != DialogResult.OK) return;

        var p = BuildParamsForFocusedRow(ctx);
        var payload = await _executor.LoadPayloadAsync(ctx.Report.ReportKey, p, ctx.Report.DefaultTemplateKey, Environment.UserName);
        var doc = _factory.CreateReport(payload);
        var res = UniversalReportFactory.Export(doc, format);
        File.WriteAllBytes(sfd.FileName, res.Bytes);
        _statusItem.Caption = $"Exported {sfd.FileName} (SHA256: {res.Sha256Hex[..12]}...)";
    }

    private async Task BulkExportSelectedRowsAsync(TabContext ctx)
    {
        using var fbd = new FolderBrowserDialog { Description = "Select output folder for Bulk Export (PDF)" };
        if (fbd.ShowDialog(this) != DialogResult.OK) return;

        var handles = ctx.View.GetSelectedRows();
        if (handles.Length == 0 && ctx.View.RowCount > 0) handles = new[] { 0 };

        int count = 0;
        foreach (var h in handles)
        {
            var row = ctx.View.GetDataRow(h);
            var p = BuildParamsFromRow(ctx, row);
            var payload = await _executor.LoadPayloadAsync(ctx.Report.ReportKey, p, ctx.Report.DefaultTemplateKey, Environment.UserName);
            var doc = _factory.CreateReport(payload);
            var res = UniversalReportFactory.Export(doc, "pdf");
            var name = $"{ctx.Report.ReportKey}_{++count}_{DateTime.Now:yyyyMMddHHmmss}.pdf";
            File.WriteAllBytes(Path.Combine(fbd.SelectedPath, name), res.Bytes);
        }

        XtraMessageBox.Show($"Bulk exported {count} PDF file(s) to:\n{fbd.SelectedPath}", "Bulk Export Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void OpenDesignerForActiveTab()
    {
        var ctx = _workspaceTabs.SelectedTabPage?.Tag as TabContext;
        var payload = new UniversalReportPayload
        {
            ReportKey = ctx?.Report.ReportKey ?? "BATCH_BMR",
            DisplayTitle = ctx?.Report.DisplayName ?? "Maximus Report",
            TemplateKey = ctx?.Report.DefaultTemplateKey ?? string.Empty
        };
        var starter = _factory.CreateDesignReport(payload);
        using var form = new XRDesignRibbonForm();
        form.OpenReport(starter);
        form.ShowDialog(this);
    }

    private async Task ImportSampleFormatAsync()
    {
        using var ofd = new OpenFileDialog { Filter = "Sample Formats|*.xlsx;*.pdf;*.jpg;*.jpeg;*.png" };
        if (ofd.ShowDialog(this) != DialogResult.OK) return;

        using var fs = File.OpenRead(ofd.FileName);
        var res = await _importer.ImportSampleAsync(fs, Path.GetFileName(ofd.FileName), saveRepxDirectory: _factory.TemplateDirectory);
        XtraMessageBox.Show(
            $"Imported '{res.DraftTemplate.TemplateKey}' ({res.DraftTemplate.Status})!\nSaved .repx: {res.SavedRepxPath}",
            "Sample Format Imported", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void ExportMaxPackage()
    {
        using var sfd = new SaveFileDialog { Filter = "Maximus Package|*.maxpkg", FileName = $"maximus_{DateTime.Now:yyyyMMdd}.maxpkg" };
        if (sfd.ShowDialog(this) != DialogResult.OK) return;
        var bytes = PackageBundleService.ExportPackage(_config, repxDirectory: _factory.TemplateDirectory);
        File.WriteAllBytes(sfd.FileName, bytes);
        _statusItem.Caption = $"Exported .maxpkg bundle -> {sfd.FileName}";
    }

    private void ImportMaxPackage()
    {
        using var ofd = new OpenFileDialog { Filter = "Maximus Package|*.maxpkg;*.zip" };
        if (ofd.ShowDialog(this) != DialogResult.OK) return;
        using var fs = File.OpenRead(ofd.FileName);
        var imported = PackageBundleService.ImportPackage(fs, _factory.TemplateDirectory);
        XtraMessageBox.Show(
            $"Imported package '{imported.Manifest.ProfileName}':\nReports: {imported.Config.Reports.Count}, Templates: {imported.Templates.Count}, .repx: {imported.ImportedRepxFiles.Count}",
            "Package Imported", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private async Task TestAllDataSourcesAsync()
    {
        var sb = new StringBuilder();
        foreach (var ds in _registry.GetAll())
        {
            var health = await _registry.TestAsync(ds.DataSourceKey);
            sb.AppendLine($"{ds.DataSourceKey} ({ds.ProviderType}): {(health.IsHealthy ? "OK" : "FAIL")} ({health.LatencyMs} ms) - {health.Message}");
        }
        XtraMessageBox.Show(sb.Length > 0 ? sb.ToString() : "No DataSources configured.",
            "Maximus DataSource Health", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private async Task VerifyAuditChainAsync()
    {
        try
        {
            var res = await _auditChain.VerifySqlChainAsync();
            XtraMessageBox.Show(res.Message, res.IsValid ? "Audit Chain Intact" : "Audit Chain Broken",
                MessageBoxButtons.OK, res.IsValid ? MessageBoxIcon.Information : MessageBoxIcon.Error);
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(ex.Message, "Audit Verification", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void OpenAiAssistantTab()
    {
        if (_agent == null || _agentTools == null)
        {
            XtraMessageBox.Show("AI Assistant services are not registered in this host.", "Maximus AI Assistant",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        const string tabTag = "__AI_ASSISTANT__";
        var existing = _workspaceTabs.TabPages.FirstOrDefault(p => Equals(p.Tag, tabTag));
        if (existing != null)
        {
            _workspaceTabs.SelectedTabPage = existing;
            return;
        }

        var page = new XtraTabPage { Text = "AI Assistant", Tag = tabTag };
        var panel = new AiAssistantPanel(_agent, _agentTools, tenant: _tenant);
        page.Controls.Add(panel);
        _workspaceTabs.TabPages.Add(page);
        _workspaceTabs.SelectedTabPage = page;
    }

    private static Dictionary<string, object?> BuildTabParams(TabContext ctx) => new(StringComparer.OrdinalIgnoreCase)
    {
        ["search"] = string.IsNullOrWhiteSpace(ctx.Search.Text) ? null : $"%{ctx.Search.Text.Trim()}%",
        ["from"] = ctx.From.DateTime,
        ["to"] = ctx.To.DateTime
    };

    private static Dictionary<string, object?> BuildParamsForFocusedRow(TabContext ctx) =>
        BuildParamsFromRow(ctx, ctx.View.GetFocusedDataRow());

    private static Dictionary<string, object?> BuildParamsFromRow(TabContext ctx, DataRow? row)
    {
        var p = BuildTabParams(ctx);
        if (row != null)
        {
            foreach (DataColumn c in row.Table.Columns)
                p[c.ColumnName] = row[c] == DBNull.Value ? null : row[c];
            if (p.TryGetValue("Batch_ID", out var bid)) p["batchId"] = bid;
            if (p.TryGetValue("LotNo", out var lot)) p["lotNo"] = lot;
            if (p.TryGetValue("Machine", out var m)) p["machine"] = m;
        }
        return p;
    }

    private sealed record TabContext(
        ReportCatalogEntry Report,
        GridControl Grid,
        GridView View,
        DocumentViewer Viewer,
        TextEdit Search,
        DateEdit From,
        DateEdit To);
}
