using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using DevExpress.XtraBars;
using DevExpress.XtraBars.Ribbon;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraNavBar;
using DevExpress.XtraPrinting.Preview;
using DevExpress.XtraReports.UI;
using DevExpress.XtraReports.UserDesigner;
using DevExpress.XtraTab;
using Maximus.Reporting.Engine.Abstractions;
using Maximus.Reporting.Engine.Compliance;
using Maximus.Reporting.Engine.Configuration;
using Maximus.Reporting.Engine.Data;
using Maximus.Reporting.Engine.Data.Providers;
using Maximus.Reporting.Engine.Models;
using Maximus.Reporting.Engine.Reports;
using Maximus.Reporting.Universal.WinCC.UI;

namespace Maximus.Reporting.Universal.WinCC
{
    [ComVisible(true)]
    [Guid("7D4A1F20-1001-4D8A-9C11-4D6178696D75")]
    [InterfaceType(ComInterfaceType.InterfaceIsIDispatch)]
    public interface IMaximusReportControlEvents
    {
        [DispId(1)] void ReportGenerated(string reportKey, string batchOrScopeId);
        [DispId(2)] void ReportExported(string reportKey, string outputPath);
        [DispId(3)] void SignOffCompleted(string reportKey, string stage, string signedBy);
        [DispId(4)] void ReportError(string reportKey, string message);
    }

    /// <summary>
    /// Universal WinCC-embeddable UserControl powered by <see cref="Maximus.Reporting.Engine"/>.
    /// Supports dynamic report catalogs (Batch, Logbooks, Energy, Alarms, Audit, Custom),
    /// multi-datasource queries, embedded preview, and WinCC COM automation.
    /// </summary>
    [ComVisible(true)]
    [Guid("7D4A1F20-1002-4D8A-9C11-4D6178696D75")]
    [ProgId("Maximus.Reporting.Universal.WinCC.MaximusReportControl")]
    [ClassInterface(ClassInterfaceType.AutoDual)]
    [ComSourceInterfaces(typeof(IMaximusReportControlEvents))]
    [ToolboxItem(true)]
    [Description("Maximus Universal Multi-Report & Multi-DataSource WinCC Control")]
    public class MaximusReportControl : UserControl
    {
        private CancellationTokenSource _cts = new CancellationTokenSource();
        private UnifiedReportingConfig _config = new UnifiedReportingConfig();
        private DataSourceRegistry _registry = new DataSourceRegistry();
        private UniversalReportExecutor? _executor;
        private UniversalReportFactory _factory = new UniversalReportFactory(new UnifiedReportingConfig());
        private readonly SignatureAndSnapshotService _signService = new SignatureAndSnapshotService();
        private IReadOnlyList<ReportCatalogEntry> _activeCatalog = Array.Empty<ReportCatalogEntry>();

        private RibbonControl _ribbon = null!;
        private XtraTabControl _tabs = null!;
        private GridControl _browserGrid = null!;
        private GridView _browserView = null!;
        private DocumentViewer _previewViewer = null!;
        private BarStaticItem _statusItem = null!;
        private LabelControl _headerBanner = null!;

        private string _iniPath = string.Empty;
        private string _profileName = "Default";
        private string _machineCode = string.Empty;
        private string _reportKey = string.Empty;
        private string _templateKey = string.Empty;
        private string _visibleReports = string.Empty;
        private bool _compactMode;

        public event Action<string, string>? ReportGenerated;
        public event Action<string, string>? ReportExported;
        public event Action<string, string, string>? SignOffCompleted;
        public event Action<string, string>? ReportError;

        public MaximusReportControl()
        {
            BuildUi();
            Load += (_, _) => ReloadConfig();
        }

        // ---- COM-Visible WinCC Screen Properties ----

        [Browsable(true), Category("Maximus")]
        public string IniPath
        {
            get => _iniPath;
            set => _iniPath = value ?? string.Empty;
        }

        [Browsable(true), Category("Maximus")]
        public string ProfileName
        {
            get => _profileName;
            set => _profileName = string.IsNullOrWhiteSpace(value) ? "Default" : value.Trim();
        }

        [Browsable(true), Category("Maximus")]
        public string MachineCode
        {
            get => _machineCode;
            set => _machineCode = value ?? string.Empty;
        }

        [Browsable(true), Category("Maximus")]
        public string ReportKey
        {
            get => _reportKey;
            set => _reportKey = value ?? string.Empty;
        }

        [Browsable(true), Category("Maximus")]
        public string TemplateKey
        {
            get => _templateKey;
            set => _templateKey = value ?? string.Empty;
        }

        [Browsable(true), Category("Maximus")]
        public string VisibleReports
        {
            get => _visibleReports;
            set => _visibleReports = value ?? string.Empty;
        }

        [Browsable(true), Category("Maximus")]
        public bool CompactMode
        {
            get => _compactMode;
            set
            {
                _compactMode = value;
                if (_ribbon != null) _ribbon.Visible = !value;
            }
        }

        [Browsable(true), Category("Maximus Security")]
        public string CurrentUser { get; set; } = string.Empty;

        [Browsable(true), Category("Maximus Security")]
        public int CurrentUserGroupId { get; set; }

        [Browsable(true), Category("Maximus Security")]
        public bool ESignatureEnabled { get; set; } = true;

        // ---- COM-Visible WinCC Automation Methods ----

        [ComVisible(true)]
        public async void ReloadConfig()
        {
            try
            {
                var resolved = ResolveIniPath();
                _config = File.Exists(resolved)
                    ? UnifiedIniLoader.Load(resolved)
                    : new UnifiedReportingConfig();
                _registry = DataSourceRegistry.FromConfig(_config);
                _factory = new UniversalReportFactory(_config);
                var catalogLoader = new CatalogLoader(_registry);
                _executor = new UniversalReportExecutor(_config, _registry, catalogLoader);
                _activeCatalog = await catalogLoader.LoadReportCatalogAsync(_config, _cts.Token);

                PopulateCatalogTabs();
                _statusItem.Caption = $"Loaded {_config.DataSources.Count} DataSource(s), {_activeCatalog.Count} Report(s)";
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                _statusItem.Caption = $"Config error: {ex.Message}";
                ReportError?.Invoke(_reportKey, ex.Message);
            }
        }

        public async System.Threading.Tasks.Task LoadActiveListAsync(IDictionary<string, object?>? parameters = null)
        {
            if (_executor == null || string.IsNullOrWhiteSpace(_reportKey)) return;
            try
            {
                var res = await _executor.QueryListAsync(_reportKey, parameters, _cts.Token);
                _browserGrid.DataSource = res.Rows;
                _browserView.PopulateColumns();
                if (res.Report.GridColumns.Count > 0)
                {
                    foreach (DevExpress.XtraGrid.Columns.GridColumn col in _browserView.Columns)
                    {
                        var def = res.Report.GridColumns.FirstOrDefault(c =>
                            c.FieldName.Equals(col.FieldName, StringComparison.OrdinalIgnoreCase));
                        if (def != null)
                        {
                            col.Caption = def.Caption;
                            col.Width = def.Width;
                            col.Visible = def.Visible;
                        }
                    }
                }
                _statusItem.Caption = $"Loaded {res.Rows.Rows.Count} row(s) in {res.ElapsedMs} ms";
            }
            catch (Exception ex)
            {
                _statusItem.Caption = $"Query error: {ex.Message}";
                ReportError?.Invoke(_reportKey, ex.Message);
            }
        }

        [ComVisible(true)]
        public void OpenReport(string reportKey, string? filterJson = null)
        {
            _reportKey = reportKey ?? string.Empty;
            var target = _tabs.TabPages.FirstOrDefault(p =>
                string.Equals(p.Tag as string, _reportKey, StringComparison.OrdinalIgnoreCase));
            if (target != null)
                _tabs.SelectedTabPage = target;

            _statusItem.Caption = $"Active Report: {_reportKey}";
        }

        [ComVisible(true)]
        public async void PreviewBatch(string batchId, string? lotNo = null, string? templateKey = null)
        {
            if (!string.IsNullOrWhiteSpace(templateKey))
                _templateKey = templateKey!;
            if (_executor == null) return;
            try
            {
                var p = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
                {
                    ["batchId"] = batchId,
                    ["lotNo"] = lotNo,
                    ["machine"] = _machineCode
                };
                var key = string.IsNullOrWhiteSpace(_reportKey) ? "BATCH_BMR" : _reportKey;
                var payload = await _executor.LoadPayloadAsync(key, p, _templateKey, CurrentUser, _cts.Token);
                var doc = _factory.CreateReport(payload);
                doc.CreateDocument();
                _previewViewer.DocumentSource = doc;
                _statusItem.Caption = $"Previewed '{key}' for Batch '{batchId}'";
                ReportGenerated?.Invoke(key, batchId ?? string.Empty);
            }
            catch (Exception ex)
            {
                _statusItem.Caption = $"Preview error: {ex.Message}";
                ReportError?.Invoke(_reportKey, ex.Message);
            }
        }

        [ComVisible(true)]
        public bool AutoExportBatch(string batchId, string? lotNo, string format, string outputPath)
        {
            return ExportReport(string.IsNullOrWhiteSpace(_reportKey) ? "BATCH_BMR" : _reportKey,
                JsonHelper.Serialize(new Dictionary<string, object?> { ["batchId"] = batchId, ["lotNo"] = lotNo }),
                format,
                outputPath);
        }

        [ComVisible(true)]
        public bool ExportReport(string reportKey, string? filterJson, string format, string outputPath)
        {
            if (_executor == null) return false;
            try
            {
                var p = !string.IsNullOrWhiteSpace(filterJson)
                    ? (JsonHelper.DeserializeObject(filterJson!) ?? new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase))
                    : new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

                var payload = _executor.LoadPayloadAsync(reportKey, p, _templateKey, CurrentUser, _cts.Token)
                    .GetAwaiter().GetResult();
                var doc = _factory.CreateReport(payload);
                var res = UniversalReportFactory.Export(doc, format);

                var dir = Path.GetDirectoryName(outputPath);
                if (!string.IsNullOrWhiteSpace(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir!);
                File.WriteAllBytes(outputPath, res.Bytes);

                _statusItem.Caption = $"Exported '{reportKey}' -> {outputPath} (SHA256 {res.Sha256Hex.Substring(0, 8)}...)";
                ReportExported?.Invoke(reportKey ?? string.Empty, outputPath ?? string.Empty);
                return true;
            }
            catch (Exception ex)
            {
                _statusItem.Caption = $"Export error: {ex.Message}";
                ReportError?.Invoke(reportKey ?? string.Empty, ex.Message);
                return false;
            }
        }

        [ComVisible(true)]
        public void NotifySignOffCompleted(string reportKey, string stage, string signedBy)
        {
            _statusItem.Caption = $"Signed '{reportKey}' ({stage}) by {signedBy}";
            SignOffCompleted?.Invoke(reportKey ?? string.Empty, stage ?? string.Empty, signedBy ?? string.Empty);
        }

        [ComVisible(true)]
        public bool SignReport(string reportKey, string scopeKey, int stepNumber, string roleName, string meaning, string reason)
        {
            try
            {
                var sig = _signService.ApplySignature(new SignatureRequest
                {
                    ReportKey = reportKey,
                    ScopeKey = scopeKey,
                    TemplateKey = string.IsNullOrWhiteSpace(_templateKey) ? reportKey : _templateKey,
                    StepNumber = stepNumber,
                    RoleName = roleName,
                    SignedByUser = string.IsNullOrWhiteSpace(CurrentUser) ? Environment.UserName : CurrentUser,
                    SignatureMeaning = meaning,
                    ReasonForSigning = reason
                });
                NotifySignOffCompleted(reportKey, $"Step {sig.StepNumber} ({sig.RoleName})", sig.SignedByUser);
                return true;
            }
            catch (Exception ex)
            {
                _statusItem.Caption = $"Sign-off error: {ex.Message}";
                ReportError?.Invoke(reportKey ?? string.Empty, ex.Message);
                return false;
            }
        }

        public UnifiedReportingConfig CurrentConfig => _config;
        public IDataSourceRegistry DataSources => _registry;

        private string ResolveIniPath()
        {
            if (!string.IsNullOrWhiteSpace(_iniPath) && File.Exists(_iniPath))
                return _iniPath;

            var env = Environment.GetEnvironmentVariable("MAXIMUS_REPORTING_INI")
                      ?? Environment.GetEnvironmentVariable("CCS_REPORTING_INI");
            if (!string.IsNullOrWhiteSpace(env) && File.Exists(env))
                return env!;

            var baseDir = Path.GetDirectoryName(typeof(MaximusReportControl).Assembly.Location) ?? AppContext.BaseDirectory;
            var candidates = new[]
            {
                Path.Combine(baseDir, "Maximus.Reporting.Universal.WinCC.ini"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Velox", "Maximus.Reporting", "Maximus.Reporting.Universal.WinCC.ini"),
                Path.Combine(baseDir, "Maximus.Reporting.WinCC.ini")
            };

            return candidates.FirstOrDefault(File.Exists) ?? candidates[0];
        }

        private void PopulateCatalogTabs()
        {
            _tabs.TabPages.Clear();
            var allowed = string.IsNullOrWhiteSpace(_visibleReports)
                ? null
                : new HashSet<string>(_visibleReports.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()), StringComparer.OrdinalIgnoreCase);

            var sourceReports = _activeCatalog.Count > 0 ? _activeCatalog : _config.Reports;
            var reports = sourceReports
                .Where(r => r.ShowInWinCC)
                .Where(r => allowed == null || allowed.Contains(r.ReportKey))
                .OrderBy(r => r.SortOrder)
                .ToList();

            if (reports.Count == 0)
            {
                reports.Add(new ReportCatalogEntry { ReportKey = "BATCH_BMR", DisplayName = "Batch Reports", Category = "Batch" });
                reports.Add(new ReportCatalogEntry { ReportKey = "LOGBOOK_EQUIP", DisplayName = "Logbooks", Category = "Logbook", ScopeMode = ReportScopeMode.LogbookInteractive });
                reports.Add(new ReportCatalogEntry { ReportKey = "EMS_SHIFT", DisplayName = "Energy Reports", Category = "Energy", ScopeMode = ReportScopeMode.TimeRangeScoped });
                reports.Add(new ReportCatalogEntry { ReportKey = "ALARM_LOG", DisplayName = "Alarms", Category = "Alarm", ScopeMode = ReportScopeMode.TimeRangeScoped });
                reports.Add(new ReportCatalogEntry { ReportKey = "AUDIT_21CFR", DisplayName = "Audit Trail", Category = "Audit", ScopeMode = ReportScopeMode.TimeRangeScoped });
            }

            foreach (var r in reports)
            {
                _tabs.TabPages.Add(new XtraTabPage { Text = r.DisplayName, Tag = r.ReportKey });
            }

            if (!string.IsNullOrWhiteSpace(_reportKey))
                OpenReport(_reportKey);
        }

        private void BuildUi()
        {
            SuspendLayout();
            Dock = DockStyle.Fill;

            _ribbon = new RibbonControl
            {
                Dock = DockStyle.Top,
                ShowApplicationButton = DevExpress.Utils.DefaultBoolean.False
            };

            var page = new RibbonPage("Maximus Reporting");
            var actions = new RibbonPageGroup("Actions");

            var reloadBtn = new BarButtonItem(_ribbon.Manager, "Reload Config");
            reloadBtn.ItemClick += (_, _) => ReloadConfig();
            var loadListBtn = new BarButtonItem(_ribbon.Manager, "Load Data");
            loadListBtn.ItemClick += async (_, _) => await LoadActiveListAsync();
            var configBtn = new BarButtonItem(_ribbon.Manager, "Config Studio");
            configBtn.ItemClick += (_, _) =>
            {
                using var dlg = new IniConfigEditorForm(_config, _registry, _factory, ResolveIniPath());
                if (dlg.ShowDialog(this) == DialogResult.OK)
                    ReloadConfig();
            };
            var designerBtn = new BarButtonItem(_ribbon.Manager, "Report Designer");
            designerBtn.ItemClick += (_, _) =>
            {
                var starter = _factory.CreateDesignReport(new UniversalReportPayload
                {
                    ReportKey = string.IsNullOrWhiteSpace(_reportKey) ? "BATCH_BMR" : _reportKey,
                    TemplateKey = _templateKey,
                    Machine = _machineCode
                });
                using var form = new XRDesignRibbonForm();
                form.OpenReport(starter);
                form.ShowDialog(this);
            };

            actions.ItemLinks.AddRange(new BarItem[] { loadListBtn, reloadBtn, configBtn, designerBtn });
            page.Groups.Add(actions);
            _ribbon.Pages.Add(page);

            var statusBar = new RibbonStatusBar { Ribbon = _ribbon, Dock = DockStyle.Bottom };
            _statusItem = new BarStaticItem { Caption = "Ready" };
            statusBar.ItemLinks.Add(_statusItem);
            _ribbon.StatusBar = statusBar;

            _headerBanner = new LabelControl
            {
                Dock = DockStyle.Top,
                AutoSizeMode = LabelAutoSizeMode.None,
                Height = 28,
                Padding = new Padding(8, 4, 8, 4),
                Text = "Maximus Universal Reporting Control"
            };

            _tabs = new XtraTabControl { Dock = DockStyle.Top, Height = 32 };

            var split = new SplitContainerControl { Dock = DockStyle.Fill, Horizontal = false, SplitterPosition = 260 };
            _browserGrid = new GridControl { Dock = DockStyle.Fill };
            _browserView = new GridView(_browserGrid);
            _browserGrid.MainView = _browserView;
            split.Panel1.Controls.Add(_browserGrid);

            _previewViewer = new DocumentViewer { Dock = DockStyle.Fill };
            split.Panel2.Controls.Add(_previewViewer);

            Controls.Add(split);
            Controls.Add(_tabs);
            Controls.Add(_headerBanner);
            Controls.Add(statusBar);
            Controls.Add(_ribbon);
            ResumeLayout(false);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _cts.Cancel();
                _cts.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
