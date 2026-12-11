using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using DevExpress.XtraTab;
using Maximus.Reporting.Engine.Abstractions;
using Maximus.Reporting.Engine.Configuration;
using Maximus.Reporting.Engine.Data;
using Maximus.Reporting.Engine.Data.Providers;
using Maximus.Reporting.Engine.Models;
using Maximus.Reporting.Engine.Reports;

namespace Maximus.Reporting.Universal.WinCC.UI
{
    /// <summary>
    /// Offline WinCC Configuration Studio for DataSources (+ Test Connection),
    /// Report Catalog, [CustomQueries] (+ Test & Column Discovery), and Templates/.repx/.xsd.
    /// </summary>
    public sealed class IniConfigEditorForm : XtraForm
    {
        private readonly UnifiedReportingConfig _config;
        private readonly DataSourceRegistry _registry;
        private readonly UniversalReportFactory _factory;
        private readonly string _iniPath;

        private ListBoxControl _dsList = null!;
        private TextEdit _dsKey = null!, _dsName = null!, _dsConn = null!, _dsFailover = null!;
        private ComboBoxEdit _dsType = null!;
        private MemoEdit _dsStatus = null!;

        private ListBoxControl _repList = null!;
        private TextEdit _repKey = null!, _repName = null!, _repDs = null!, _repTpl = null!;
        private ComboBoxEdit _repScope = null!;
        private MemoEdit _repSql = null!;

        private ListBoxControl _cqList = null!;
        private TextEdit _cqKey = null!, _cqDs = null!;
        private MemoEdit _cqSql = null!, _cqPreview = null!;

        private ListBoxControl _repxList = null!;

        public IniConfigEditorForm(
            UnifiedReportingConfig config,
            DataSourceRegistry registry,
            UniversalReportFactory factory,
            string iniPath)
        {
            _config = config;
            _registry = registry;
            _factory = factory;
            _iniPath = iniPath;

            Text = $"Maximus Universal Config Studio — {Path.GetFileName(iniPath)}";
            Width = 980;
            Height = 640;
            StartPosition = FormStartPosition.CenterParent;

            BuildUi();
            LoadData();
        }

        private void BuildUi()
        {
            var tabs = new XtraTabControl { Dock = DockStyle.Fill };

            var tabDs = new XtraTabPage { Text = "DataSources" };
            BuildDataSourcesTab(tabDs);

            var tabRep = new XtraTabPage { Text = "Report Catalog" };
            BuildReportsTab(tabRep);

            var tabCq = new XtraTabPage { Text = "[CustomQueries]" };
            BuildCustomQueriesTab(tabCq);

            var tabTpl = new XtraTabPage { Text = "Templates & .repx / .xsd" };
            BuildTemplatesTab(tabTpl);

            tabs.TabPages.AddRange(new[] { tabDs, tabRep, tabCq, tabTpl });

            var footer = new PanelControl { Dock = DockStyle.Bottom, Height = 44 };
            var saveBtn = new SimpleButton { Text = "Save INI & Apply", Width = 140, Left = 12, Top = 8 };
            saveBtn.Click += (_, _) => SaveIni();
            var closeBtn = new SimpleButton { Text = "Close", Width = 90, Left = 162, Top = 8 };
            closeBtn.Click += (_, _) => Close();
            footer.Controls.AddRange(new Control[] { saveBtn, closeBtn });

            Controls.Add(tabs);
            Controls.Add(footer);
        }

        private void BuildDataSourcesTab(XtraTabPage page)
        {
            var split = new SplitContainerControl { Dock = DockStyle.Fill, SplitterPosition = 240 };
            _dsList = new ListBoxControl { Dock = DockStyle.Fill };
            _dsList.SelectedIndexChanged += (_, _) =>
            {
                if (_dsList.SelectedItem is DataSourceDefinition ds)
                {
                    _dsKey.Text = ds.DataSourceKey;
                    _dsName.Text = ds.DisplayName;
                    _dsType.EditValue = ds.ProviderType.ToString();
                    _dsConn.Text = ds.ConnectionString;
                    _dsFailover.Text = ds.FailoverConnectionString ?? string.Empty;
                }
            };
            split.Panel1.Controls.Add(_dsList);

            var p = new PanelControl { Dock = DockStyle.Fill, Padding = new Padding(12) };
            int y = 12;
            _dsKey = AddLabeledEdit(p, "DataSource Key:", ref y);
            _dsName = AddLabeledEdit(p, "Display Name:", ref y);
            _dsType = new ComboBoxEdit { Left = 150, Top = y, Width = 500 };
            _dsType.Properties.Items.AddRange(Enum.GetNames(typeof(DataSourceProviderType)));
            p.Controls.Add(new LabelControl { Text = "Provider Type:", Left = 12, Top = y + 3 });
            p.Controls.Add(_dsType);
            y += 30;
            _dsConn = AddLabeledEdit(p, "Connection / Path:", ref y);
            _dsFailover = AddLabeledEdit(p, "Failover Conn:", ref y);

            var upsertBtn = new SimpleButton { Text = "Add / Update", Left = 150, Top = y, Width = 120 };
            upsertBtn.Click += (_, _) => UpsertDataSource();
            var testBtn = new SimpleButton { Text = "Test Connection", Left = 280, Top = y, Width = 130 };
            testBtn.Click += async (_, _) => await TestSelectedDataSourceAsync();
            p.Controls.AddRange(new Control[] { upsertBtn, testBtn });
            y += 34;

            _dsStatus = new MemoEdit { Left = 12, Top = y, Width = 640, Height = 200, ReadOnly = true };
            p.Controls.Add(_dsStatus);

            split.Panel2.Controls.Add(p);
            page.Controls.Add(split);
        }

        private void BuildReportsTab(XtraTabPage page)
        {
            var split = new SplitContainerControl { Dock = DockStyle.Fill, SplitterPosition = 240 };
            _repList = new ListBoxControl { Dock = DockStyle.Fill };
            _repList.SelectedIndexChanged += (_, _) =>
            {
                if (_repList.SelectedItem is ReportCatalogEntry r)
                {
                    _repKey.Text = r.ReportKey;
                    _repName.Text = r.DisplayName;
                    _repScope.EditValue = r.ScopeMode.ToString();
                    _repDs.Text = r.ListDataSourceKey;
                    _repTpl.Text = r.DefaultTemplateKey ?? string.Empty;
                    _repSql.Text = r.ListQuerySql ?? string.Empty;
                }
            };
            split.Panel1.Controls.Add(_repList);

            var p = new PanelControl { Dock = DockStyle.Fill };
            int y = 12;
            _repKey = AddLabeledEdit(p, "Report Key:", ref y);
            _repName = AddLabeledEdit(p, "Display Name:", ref y);
            _repScope = new ComboBoxEdit { Left = 150, Top = y, Width = 500 };
            _repScope.Properties.Items.AddRange(Enum.GetNames(typeof(ReportScopeMode)));
            p.Controls.Add(new LabelControl { Text = "Scope Mode:", Left = 12, Top = y + 3 });
            p.Controls.Add(_repScope);
            y += 30;
            _repDs = AddLabeledEdit(p, "List DataSource:", ref y);
            _repTpl = AddLabeledEdit(p, "Template Key:", ref y);
            p.Controls.Add(new LabelControl { Text = "List SQL Query:", Left = 12, Top = y });
            y += 20;
            _repSql = new MemoEdit { Left = 12, Top = y, Width = 640, Height = 180 };
            p.Controls.Add(_repSql);
            y += 190;
            var saveRepBtn = new SimpleButton { Text = "Add / Update Report", Left = 12, Top = y, Width = 150 };
            saveRepBtn.Click += (_, _) => UpsertReport();
            p.Controls.Add(saveRepBtn);

            split.Panel2.Controls.Add(p);
            page.Controls.Add(split);
        }

        private void BuildCustomQueriesTab(XtraTabPage page)
        {
            var split = new SplitContainerControl { Dock = DockStyle.Fill, SplitterPosition = 240 };
            _cqList = new ListBoxControl { Dock = DockStyle.Fill };
            _cqList.SelectedIndexChanged += (_, _) =>
            {
                if (_cqList.SelectedItem is string key && _config.CustomQueries.TryGetValue(key, out var b))
                {
                    _cqKey.Text = key;
                    _cqDs.Text = b.DataSourceKey;
                    _cqSql.Text = b.QuerySql;
                }
            };
            split.Panel1.Controls.Add(_cqList);

            var p = new PanelControl { Dock = DockStyle.Fill };
            int y = 12;
            _cqKey = AddLabeledEdit(p, "Section Key:", ref y);
            _cqDs = AddLabeledEdit(p, "DataSource Key:", ref y);
            p.Controls.Add(new LabelControl { Text = "Read-Only SQL:", Left = 12, Top = y });
            y += 20;
            _cqSql = new MemoEdit { Left = 12, Top = y, Width = 640, Height = 130 };
            p.Controls.Add(_cqSql);
            y += 140;

            var saveCq = new SimpleButton { Text = "Add / Update Query", Left = 12, Top = y, Width = 150 };
            saveCq.Click += (_, _) => UpsertCustomQuery();
            var testCq = new SimpleButton { Text = "Test Query & Discover Columns", Left = 172, Top = y, Width = 210 };
            testCq.Click += async (_, _) => await TestCustomQueryAsync();
            p.Controls.AddRange(new Control[] { saveCq, testCq });
            y += 34;

            _cqPreview = new MemoEdit { Left = 12, Top = y, Width = 640, Height = 160, ReadOnly = true };
            p.Controls.Add(_cqPreview);

            split.Panel2.Controls.Add(p);
            page.Controls.Add(split);
        }

        private void BuildTemplatesTab(XtraTabPage page)
        {
            var p = new PanelControl { Dock = DockStyle.Fill, Padding = new Padding(12) };
            _repxList = new ListBoxControl { Left = 12, Top = 12, Width = 460, Height = 380 };
            var refreshBtn = new SimpleButton { Text = "Refresh .repx List", Left = 490, Top = 12, Width = 150 };
            refreshBtn.Click += (_, _) => RefreshRepxList();
            var xsdBtn = new SimpleButton { Text = "Export Universal .xsd", Left = 490, Top = 48, Width = 150 };
            xsdBtn.Click += (_, _) => ExportUniversalXsd();

            p.Controls.AddRange(new Control[] { _repxList, refreshBtn, xsdBtn });
            page.Controls.Add(p);
        }

        private void LoadData()
        {
            _dsList.DataSource = _config.DataSources.ToList();
            _dsList.DisplayMember = nameof(DataSourceDefinition.DataSourceKey);
            _repList.DataSource = _config.Reports.ToList();
            _repList.DisplayMember = nameof(ReportCatalogEntry.ReportKey);
            _cqList.DataSource = _config.CustomQueries.Keys.ToList();
            RefreshRepxList();
        }

        private void RefreshRepxList()
        {
            var dir = _factory.TemplateDirectory;
            _repxList.Items.Clear();
            if (Directory.Exists(dir))
            {
                foreach (var f in Directory.GetFiles(dir, "*.repx"))
                    _repxList.Items.Add(Path.GetFileName(f));
            }
        }

        private void ExportUniversalXsd()
        {
            var payload = new UniversalReportPayload { ReportKey = "SCHEMA", DisplayTitle = "Schema" };
            var ds = UniversalDataSetBuilder.Build(payload, addEmptyPlaceholders: true);
            var outDir = Path.IsPathRooted(_config.DataSetDirectory)
                ? _config.DataSetDirectory
                : Path.Combine(AppContext.BaseDirectory, _config.DataSetDirectory);
            var xsdPath = Path.Combine(outDir, "MaximusUniversalDataSet.xsd");
            UniversalDataSetBuilder.WriteSchema(ds, xsdPath);
            XtraMessageBox.Show($"Exported schema to:\n{xsdPath}", "Maximus", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void UpsertDataSource()
        {
            if (string.IsNullOrWhiteSpace(_dsKey.Text)) return;
            Enum.TryParse<DataSourceProviderType>(_dsType.Text, true, out var pt);
            var existing = _config.DataSources.FirstOrDefault(d => d.DataSourceKey.Equals(_dsKey.Text.Trim(), StringComparison.OrdinalIgnoreCase));
            if (existing == null)
            {
                existing = new DataSourceDefinition { DataSourceKey = _dsKey.Text.Trim() };
                _config.DataSources.Add(existing);
            }
            existing.DisplayName = string.IsNullOrWhiteSpace(_dsName.Text) ? existing.DataSourceKey : _dsName.Text.Trim();
            existing.ProviderType = pt;
            existing.ConnectionString = _dsConn.Text;
            existing.FailoverConnectionString = string.IsNullOrWhiteSpace(_dsFailover.Text) ? null : _dsFailover.Text;
            _registry.Register(existing);
            _dsList.DataSource = _config.DataSources.ToList();
        }

        private async System.Threading.Tasks.Task TestSelectedDataSourceAsync()
        {
            UpsertDataSource();
            var res = await _registry.TestAsync(_dsKey.Text.Trim());
            _dsStatus.Text = $"[{DateTime.Now:HH:mm:ss}] {res.DataSourceKey}: {(res.IsHealthy ? "HEALTHY" : "FAILED")} ({res.LatencyMs} ms)\r\n{res.Message}";
        }

        private void UpsertReport()
        {
            if (string.IsNullOrWhiteSpace(_repKey.Text)) return;
            Enum.TryParse<ReportScopeMode>(_repScope.Text, true, out var sm);
            var existing = _config.Reports.FirstOrDefault(r => r.ReportKey.Equals(_repKey.Text.Trim(), StringComparison.OrdinalIgnoreCase));
            if (existing == null)
            {
                existing = new ReportCatalogEntry { ReportKey = _repKey.Text.Trim() };
                _config.Reports.Add(existing);
            }
            existing.DisplayName = string.IsNullOrWhiteSpace(_repName.Text) ? existing.ReportKey : _repName.Text.Trim();
            existing.ScopeMode = sm;
            existing.ListDataSourceKey = string.IsNullOrWhiteSpace(_repDs.Text) ? "Maximus_Primary" : _repDs.Text.Trim();
            existing.DefaultTemplateKey = string.IsNullOrWhiteSpace(_repTpl.Text) ? null : _repTpl.Text.Trim();
            existing.ListQuerySql = _repSql.Text;
            _repList.DataSource = _config.Reports.ToList();
        }

        private void UpsertCustomQuery()
        {
            if (string.IsNullOrWhiteSpace(_cqKey.Text)) return;
            _config.CustomQueries[_cqKey.Text.Trim()] = new ReportDataBindingDef
            {
                DatasetKey = _cqKey.Text.Trim(),
                DataSourceKey = string.IsNullOrWhiteSpace(_cqDs.Text) ? "Maximus_Primary" : _cqDs.Text.Trim(),
                QuerySql = _cqSql.Text
            };
            _cqList.DataSource = _config.CustomQueries.Keys.ToList();
        }

        private async System.Threading.Tasks.Task TestCustomQueryAsync()
        {
            try
            {
                UpsertCustomQuery();
                var check = ReadOnlySqlValidator.Validate(_cqSql.Text);
                if (!check.IsValid)
                {
                    _cqPreview.Text = $"Validation blocked: {check.ErrorMessage}";
                    return;
                }
                var dsKey = string.IsNullOrWhiteSpace(_cqDs.Text) ? "Maximus_Primary" : _cqDs.Text.Trim();
                var res = await _registry.ExecuteAsync(new QueryExecutionRequest
                {
                    DataSourceKey = dsKey,
                    QueryText = _cqSql.Text
                });
                var cols = string.Join(", ", res.Table.Columns.Cast<DataColumn>().Select(c => $"{c.ColumnName} ({c.DataType.Name})"));
                _cqPreview.Text = $"Succeeded in {res.ElapsedMs} ms | Rows: {res.RowCount}\r\nColumns: {cols}";
            }
            catch (Exception ex)
            {
                _cqPreview.Text = $"Query failed: {ex.Message}";
            }
        }

        private void SaveIni()
        {
            var sb = new StringBuilder();
            sb.AppendLine("[Maximus]");
            sb.AppendLine($"Machine = {_config.MachineCode}");
            sb.AppendLine();
            sb.AppendLine("[Report]");
            sb.AppendLine($"CompanyName = {_config.CompanyName}");
            sb.AppendLine($"SiteName = {_config.SiteName}");
            sb.AppendLine($"TemplateDirectory = {_config.TemplateDirectory}");
            sb.AppendLine($"ExportDirectory = {_config.ExportDirectory}");
            sb.AppendLine($"DataSetDirectory = {_config.DataSetDirectory}");
            sb.AppendLine();

            foreach (var ds in _config.DataSources)
            {
                sb.AppendLine($"[DataSource.{ds.DataSourceKey}]");
                sb.AppendLine($"Provider = {ds.ProviderType}");
                sb.AppendLine($"DisplayName = {ds.DisplayName}");
                sb.AppendLine($"ConnectionString = \"{ds.ConnectionString}\"");
                if (!string.IsNullOrWhiteSpace(ds.FailoverConnectionString))
                    sb.AppendLine($"FailoverConnectionString = \"{ds.FailoverConnectionString}\"");
                sb.AppendLine($"UtcOffsetMinutes = {ds.UtcOffsetMinutes}");
                sb.AppendLine();
            }

            foreach (var r in _config.Reports)
            {
                sb.AppendLine($"[Report.{r.ReportKey}]");
                sb.AppendLine($"DisplayName = {r.DisplayName}");
                sb.AppendLine($"Category = {r.Category}");
                sb.AppendLine($"ScopeMode = {r.ScopeMode}");
                sb.AppendLine($"ListDataSourceKey = {r.ListDataSourceKey}");
                if (!string.IsNullOrWhiteSpace(r.DefaultTemplateKey))
                    sb.AppendLine($"TemplateKey = {r.DefaultTemplateKey}");
                if (!string.IsNullOrWhiteSpace(r.ListQuerySql))
                    sb.AppendLine($"ListQuery = {r.ListQuerySql.Replace("\r", " ").Replace("\n", " ")}");
                sb.AppendLine();
            }

            if (_config.CustomQueries.Count > 0)
            {
                sb.AppendLine("[CustomQueries]");
                foreach (var kv in _config.CustomQueries)
                {
                    sb.AppendLine($"{kv.Key} = {kv.Value.DataSourceKey} | {kv.Value.QuerySql.Replace("\r", " ").Replace("\n", " ")}");
                }
            }

            var dir = Path.GetDirectoryName(_iniPath);
            if (!string.IsNullOrWhiteSpace(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir!);
            File.WriteAllText(_iniPath, sb.ToString(), Encoding.UTF8);
            DialogResult = DialogResult.OK;
        }

        private static TextEdit AddLabeledEdit(Control parent, string label, ref int y)
        {
            parent.Controls.Add(new LabelControl { Text = label, Left = 12, Top = y + 3 });
            var edit = new TextEdit { Left = 150, Top = y, Width = 500 };
            parent.Controls.Add(edit);
            y += 30;
            return edit;
        }
    }
}
