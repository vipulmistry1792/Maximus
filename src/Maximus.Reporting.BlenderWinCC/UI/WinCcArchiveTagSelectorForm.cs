using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Grid;

namespace Maximus.Reporting.BlenderWinCC
{
    /// <summary>
    /// Tag selector dialog that connects to the WinCC Runtime SQL Server database,
    /// queries metadata from dbo.Archive (ValueID, ValueName, VarType, CompressionMode, Flags),
    /// and allows configuring unified process archive tag selections for CCS trend charts.
    /// In CCS there are no recipe types: all process tags are selected in a single unified list.
    /// </summary>
    public sealed class WinCcArchiveTagSelectorForm : XtraForm
    {
        public sealed class ArchiveTagItem
        {
            public bool IsSelected { get; set; }
            public int ValueID { get; set; }
            public string ValueName { get; set; } = string.Empty;
            public int VarType { get; set; }
            public int CompressionMode { get; set; }
            public int Flags { get; set; }
        }

        private readonly TextEdit _txtConnStr = new TextEdit();
        private readonly SimpleButton _btnDetectDb = new SimpleButton();
        private readonly SimpleButton _btnConnect = new SimpleButton();
        private readonly SimpleButton _btnSelectAll = new SimpleButton();
        private readonly SimpleButton _btnDeselectAll = new SimpleButton();
        private readonly SimpleButton _btnSampleTags = new SimpleButton();
        private readonly LabelControl _lblStatus = new LabelControl();
        private readonly SimpleButton _btnOk = new SimpleButton();
        private readonly SimpleButton _btnCancel = new SimpleButton();

        private readonly DateEdit _dtTestFrom = new DateEdit();
        private readonly DateEdit _dtTestTo = new DateEdit();
        private readonly SimpleButton _btnTestFetch = new SimpleButton();

        private readonly string _linkedServerName;
        private readonly string _timestep;
        private readonly int _aggMode;
        private readonly string _dateTimeFormat;

        private readonly GridControl _grid = new GridControl();
        private readonly GridView _view;

        private readonly List<ArchiveTagItem> _tags = new List<ArchiveTagItem>();
        private readonly HashSet<int> _selectedTagIds = new HashSet<int>();

        /// <summary>Returns the connection string currently active in the text box</summary>
        public string CurrentConnectionString => _txtConnStr.Text?.Trim() ?? string.Empty;

        /// <summary>Test time range start formatted as yyyy-MM-dd HH:mm:ss</summary>
        public string SelectedTestTimeBegin => _dtTestFrom.DateTime != DateTime.MinValue ? _dtTestFrom.DateTime.ToString("yyyy-MM-dd HH:mm:ss") : "2026-09-01 00:00:00";

        /// <summary>Test time range end formatted as yyyy-MM-dd HH:mm:ss</summary>
        public string SelectedTestTimeEnd => _dtTestTo.DateTime != DateTime.MinValue ? _dtTestTo.DateTime.ToString("yyyy-MM-dd HH:mm:ss") : "2026-09-01 01:00:00";

        /// <summary>Resulting semicolon-delimited ValueIDs (CCS unified tag list)</summary>
        public string SelectedTagIds
        {
            get
            {
                _view?.PostEditor();
                _view?.UpdateCurrentRow();
                if (_tags.Count > 0)
                {
                    var ids = _tags.Where(t => t.IsSelected).Select(t => t.ValueID).Distinct().OrderBy(x => x);
                    return string.Join(";", ids);
                }
                return string.Join(";", _selectedTagIds.OrderBy(x => x));
            }
        }

        /// <summary>Resulting recipe-to-semicolon-delimited-ValueIDs mapping (for backward compatibility: maps 'Default' to SelectedTagIds)</summary>
        public Dictionary<string, string> SelectedRecipeTagIds
        {
            get
            {
                return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Default"] = SelectedTagIds
                };
            }
        }

        /// <summary>Discovered ValueID to ValueName mapping</summary>
        public Dictionary<int, string> DiscoveredValueIdToName { get; } =
            new Dictionary<int, string>();

        /// <summary>Discovered ValueName to ValueID mapping</summary>
        public Dictionary<string, int> DiscoveredTagNameToId { get; } =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        public WinCcArchiveTagSelectorForm(
            string connectionString,
            string? initialTagIds,
            Dictionary<int, string>? initialTagNames = null,
            string? initialTestFrom = null,
            string? initialTestTo = null,
            string? linkedServerName = "LnkRtDb_WinCCOLEDB",
            string? timestep = "TIMESTEP=60,2",
            int aggMode = 1,
            string? dateTimeFormat = null)
        {
            _dateTimeFormat = !string.IsNullOrWhiteSpace(dateTimeFormat) ? dateTimeFormat! : "dd.MM.yyyy HH:mm:ss";
            _linkedServerName = !string.IsNullOrWhiteSpace(linkedServerName) ? linkedServerName.Trim() : "LnkRtDb_WinCCOLEDB";
            _timestep = !string.IsNullOrWhiteSpace(timestep) ? timestep.Trim() : "TIMESTEP=60,2";
            _aggMode = aggMode;

            if (!string.IsNullOrWhiteSpace(initialTestFrom) && DateTime.TryParse(initialTestFrom, out var pFrom))
                _dtTestFrom.DateTime = pFrom;
            else
                _dtTestFrom.DateTime = new DateTime(2026, 9, 1, 0, 0, 0);

            if (!string.IsNullOrWhiteSpace(initialTestTo) && DateTime.TryParse(initialTestTo, out var pTo))
                _dtTestTo.DateTime = pTo;
            else
                _dtTestTo.DateTime = new DateTime(2026, 9, 1, 1, 0, 0);

            _view = new GridView(_grid);
            _grid.MainView = _view;

            // Parse initial tag IDs
            if (!string.IsNullOrWhiteSpace(initialTagIds))
            {
                var parts = initialTagIds.Split(new[] { ';', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var p in parts)
                {
                    if (int.TryParse(p.Trim(), out var id))
                    {
                        _selectedTagIds.Add(id);
                    }
                }
            }

            if (initialTagNames != null)
            {
                foreach (var kv in initialTagNames)
                {
                    DiscoveredValueIdToName[kv.Key] = kv.Value;
                    if (!string.IsNullOrWhiteSpace(kv.Value))
                    {
                        DiscoveredTagNameToId[kv.Value] = kv.Key;
                    }
                }
            }

            InitializeComponents(connectionString);

            // Pre-populate grid from cached initial tags if available
            PopulateFromInitialTagCache();

            // Auto-fetch if connection string is already provided and points to a CC database
            if (!string.IsNullOrWhiteSpace(connectionString) &&
                connectionString.IndexOf("CC_", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                Shown += async (_, __) => await LoadTagsFromDatabaseAsync();
            }
        }

        /// <summary>
        /// Backward-compatible constructor accepting recipe dictionary.
        /// Flattens all recipe tags into a single unified tag selection for Maximus.
        /// </summary>
        public WinCcArchiveTagSelectorForm(
            string connectionString,
            Dictionary<string, string>? initialRecipeTags = null,
            Dictionary<int, string>? initialTagNames = null,
            string? defaultRecipe = null,
            string? initialTestFrom = null,
            string? initialTestTo = null,
            string? linkedServerName = "LnkRtDb_WinCCOLEDB",
            string? timestep = "TIMESTEP=60,2",
            int aggMode = 1)
            : this(connectionString,
                   ExtractTagIdsFromDict(initialRecipeTags),
                   initialTagNames,
                   initialTestFrom,
                   initialTestTo,
                   linkedServerName,
                   timestep,
                   aggMode)
        {
        }

        private static string ExtractTagIdsFromDict(Dictionary<string, string>? dict)
        {
            if (dict == null || dict.Count == 0) return string.Empty;
            var allIds = new HashSet<int>();
            foreach (var val in dict.Values)
            {
                if (string.IsNullOrWhiteSpace(val)) continue;
                var parts = val.Split(new[] { ';', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var p in parts)
                {
                    if (int.TryParse(p.Trim(), out var id)) allIds.Add(id);
                }
            }
            return string.Join(";", allIds.OrderBy(x => x));
        }

        private void PopulateFromInitialTagCache()
        {
            if (DiscoveredValueIdToName.Count > 0 && _tags.Count == 0)
            {
                foreach (var kv in DiscoveredValueIdToName.OrderBy(x => x.Key))
                {
                    _tags.Add(new ArchiveTagItem
                    {
                        ValueID = kv.Key,
                        ValueName = kv.Value,
                        VarType = 7,
                        CompressionMode = 0,
                        Flags = 0
                    });
                }

                foreach (var t in _tags)
                {
                    t.IsSelected = _selectedTagIds.Contains(t.ValueID);
                }

                _grid.DataSource = null;
                _grid.DataSource = _tags;
                _grid.RefreshDataSource();
                UpdateStatusText();
            }
        }

        private void InitializeComponents(string connectionString)
        {
            Text = "WinCC Archive Tag Selector - dbo.Archive Browser (CCS)";
            var workArea = Screen.PrimaryScreen?.WorkingArea ?? SystemInformation.WorkingArea;
            ClientSize = new Size(Math.Min(860, Math.Max(640, (int)(workArea.Width * 0.94))), Math.Min(580, Math.Max(400, (int)(workArea.Height * 0.92))));
            MinimumSize = new Size(Math.Min(650, workArea.Width), Math.Min(400, workArea.Height));
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;


            ShowIcon = false;

            // Top control panel
            var pnlTop = new PanelControl
            {
                Dock = DockStyle.Top,
                Height = 78
            };

            var lblConn = new LabelControl
            {
                Text = "Archive Connection:",
                Location = new Point(12, 14),
                Appearance = { Font = new Font("Segoe UI", 9F, FontStyle.Bold) }
            };
            _txtConnStr.Location = new Point(140, 11);
            _txtConnStr.Size = new Size(430, 24);
            _txtConnStr.Text = connectionString ?? string.Empty;

            _btnDetectDb.Text = "Detect CC DB";
            _btnDetectDb.Location = new Point(580, 10);
            _btnDetectDb.Size = new Size(115, 26);
            _btnDetectDb.Click += async (_, __) => await DetectDatabaseAsync();

            _btnConnect.Text = "Connect && Read";
            _btnConnect.Location = new Point(705, 10);
            _btnConnect.Size = new Size(125, 26);
            _btnConnect.Appearance.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            _btnConnect.Click += async (_, __) => await LoadTagsFromDatabaseAsync();

            // Row 2: Unified Tag Selection buttons (No recipe controls)
            _btnSelectAll.Text = "Select All";
            _btnSelectAll.Location = new Point(12, 44);
            _btnSelectAll.Size = new Size(95, 26);
            _btnSelectAll.Click += (_, __) => BulkSelect(true);

            _btnDeselectAll.Text = "Clear All";
            _btnDeselectAll.Location = new Point(115, 44);
            _btnDeselectAll.Size = new Size(95, 26);
            _btnDeselectAll.Click += (_, __) => BulkSelect(false);

            _btnSampleTags.Text = "Load Sample Tags";
            _btnSampleTags.Location = new Point(218, 44);
            _btnSampleTags.Size = new Size(130, 26);
            _btnSampleTags.Click += (_, __) => LoadSampleTags();

            var lblQuickHelp = new LabelControl
            {
                Text = "CCS Unified Tag List: Check the tags to include in trend reports. Filter or search by name or ValueID.",
                Location = new Point(360, 48),
                Appearance = { Font = new Font("Segoe UI", 8.5F, FontStyle.Italic), ForeColor = ColorTranslator.FromHtml("#64748B") }
            };

            pnlTop.Controls.AddRange(new Control[]
            {
                lblConn, _txtConnStr, _btnDetectDb, _btnConnect,
                _btnSelectAll, _btnDeselectAll, _btnSampleTags, lblQuickHelp
            });

            // Grid setup
            _grid.Dock = DockStyle.Fill;
            _view.OptionsBehavior.Editable = true;
            _view.OptionsBehavior.ReadOnly = false;
            _view.OptionsFind.AlwaysVisible = true;
            _view.OptionsFind.FindNullPrompt = "Search tag name or ValueID...";
            _view.OptionsView.ShowGroupPanel = false;
            _view.OptionsView.ShowIndicator = false;
            _view.RowHeight = 26;

            var colSel = _view.Columns.AddField("IsSelected");
            colSel.Caption = "Select";
            colSel.Visible = true;
            colSel.VisibleIndex = 0;
            colSel.Width = 60;
            colSel.OptionsColumn.AllowEdit = true;
            colSel.OptionsColumn.ReadOnly = false;

            var colId = _view.Columns.AddField("ValueID");
            colId.Caption = "ValueID";
            colId.Visible = true;
            colId.VisibleIndex = 1;
            colId.Width = 80;
            colId.OptionsColumn.AllowEdit = false;
            colId.OptionsColumn.ReadOnly = true;

            var colName = _view.Columns.AddField("ValueName");
            colName.Caption = "Archive Tag Name";
            colName.Visible = true;
            colName.VisibleIndex = 2;
            colName.Width = 340;
            colName.OptionsColumn.AllowEdit = false;
            colName.OptionsColumn.ReadOnly = true;

            var colType = _view.Columns.AddField("VarType");
            colType.Caption = "VarType";
            colType.Visible = true;
            colType.VisibleIndex = 3;
            colType.Width = 80;
            colType.OptionsColumn.AllowEdit = false;
            colType.OptionsColumn.ReadOnly = true;

            var colComp = _view.Columns.AddField("CompressionMode");
            colComp.Caption = "Compression";
            colComp.Visible = true;
            colComp.VisibleIndex = 4;
            colComp.Width = 95;
            colComp.OptionsColumn.AllowEdit = false;
            colComp.OptionsColumn.ReadOnly = true;

            var colFlags = _view.Columns.AddField("Flags");
            colFlags.Caption = "Flags";
            colFlags.Visible = true;
            colFlags.VisibleIndex = 5;
            colFlags.Width = 70;
            colFlags.OptionsColumn.AllowEdit = false;
            colFlags.OptionsColumn.ReadOnly = true;

            _view.CellValueChanging += View_CellValueChanging;

            // Bottom panel
            var pnlBottom = new PanelControl
            {
                Dock = DockStyle.Bottom,
                Height = 85
            };

            var lblTestWindow = new LabelControl
            {
                Text = "Test Window (Local):",
                Location = new Point(14, 13),
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold)
            };

            _dtTestFrom.Location = new Point(145, 10);
            _dtTestFrom.Size = new Size(165, 24);
            ConfigureDateEdit(_dtTestFrom);

            var lblTo = new LabelControl
            {
                Text = "to",
                Location = new Point(318, 13)
            };

            _dtTestTo.Location = new Point(338, 10);
            _dtTestTo.Size = new Size(165, 24);
            ConfigureDateEdit(_dtTestTo);

            _btnTestFetch.Text = "Test Fetch Selected Tags...";
            _btnTestFetch.Location = new Point(515, 9);
            _btnTestFetch.Size = new Size(210, 26);
            _btnTestFetch.Appearance.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            _btnTestFetch.Click += async (_, __) => await TestFetchSelectedTagsAsync();

            _lblStatus.Location = new Point(14, 48);
            _lblStatus.Size = new Size(540, 24);
            _lblStatus.Appearance.Font = new Font("Segoe UI", 9F, FontStyle.Bold);

            _btnOk.Text = "Save && Apply Selection";
            _btnOk.Location = new Point(560, 44);
            _btnOk.Size = new Size(185, 28);
            _btnOk.Appearance.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            _btnOk.Click += (_, __) => ApplyAndClose();

            _btnCancel.Text = "Cancel";
            _btnCancel.Location = new Point(755, 44);
            _btnCancel.Size = new Size(85, 28);
            _btnCancel.Click += (_, __) => { DialogResult = DialogResult.Cancel; Close(); };

            pnlBottom.Controls.AddRange(new Control[]
            {
                lblTestWindow, _dtTestFrom, lblTo, _dtTestTo, _btnTestFetch,
                _lblStatus, _btnOk, _btnCancel
            });

            Controls.Add(_grid);
            Controls.Add(pnlBottom);
            Controls.Add(pnlTop);

            AcceptButton = _btnOk;
            CancelButton = _btnCancel;

            UpdateStatusText();
        }

        private void View_CellValueChanging(object sender, DevExpress.XtraGrid.Views.Base.CellValueChangedEventArgs e)
        {
            if (e.Column.FieldName == "IsSelected" && e.Value is bool isChecked)
            {
                var row = _view.GetRow(e.RowHandle) as ArchiveTagItem;
                if (row != null)
                {
                    row.IsSelected = isChecked;
                    if (isChecked)
                        _selectedTagIds.Add(row.ValueID);
                    else
                        _selectedTagIds.Remove(row.ValueID);

                    UpdateStatusText();
                }
            }
        }

        private void BulkSelect(bool selectAll)
        {
            for (int i = 0; i < _view.DataRowCount; i++)
            {
                var row = _view.GetRow(i) as ArchiveTagItem;
                if (row != null)
                {
                    row.IsSelected = selectAll;
                    if (selectAll)
                        _selectedTagIds.Add(row.ValueID);
                    else
                        _selectedTagIds.Remove(row.ValueID);
                }
            }

            _grid.RefreshDataSource();
            UpdateStatusText();
        }

        private async Task DetectDatabaseAsync()
        {
            var currentConn = _txtConnStr.Text?.Trim();
            if (string.IsNullOrWhiteSpace(currentConn))
            {
                XtraMessageBox.Show("Please enter a SQL Server connection string with server and credentials first.", "Connection Required", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            _btnDetectDb.Enabled = false;
            _lblStatus.Text = "Querying sys.databases for CC_* runtime archive database...";
            Cursor = Cursors.WaitCursor;

            try
            {
                var builder = new SqlConnectionStringBuilder(currentConn);
                builder.InitialCatalog = "master";

                var detectedDb = await Task.Run(() =>
                {
                    using (var conn = new SqlConnection(builder.ConnectionString))
                    {
                        conn.Open();
                        const string sql = @"
SELECT TOP 1 name 
FROM sys.databases 
WHERE name LIKE 'CC[_]%' AND name LIKE '%R'
ORDER BY create_date DESC;";

                        using (var cmd = new SqlCommand(sql, conn))
                        {
                            var result = cmd.ExecuteScalar();
                            return result?.ToString();
                        }
                    }
                });

                if (!string.IsNullOrWhiteSpace(detectedDb))
                {
                    builder.InitialCatalog = detectedDb;
                    _txtConnStr.Text = builder.ConnectionString;
                    _lblStatus.Text = $"Found latest archive database: '{detectedDb}'. Click 'Connect & Read' to load tags.";
                    XtraMessageBox.Show($"Found latest WinCC archive database:\r\n\r\n{detectedDb}\r\n\r\nConnection string updated successfully!", "Database Detected", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    _lblStatus.Text = "No CC_* runtime archive databases found on the target server.";
                    XtraMessageBox.Show("No databases matching 'CC_*%R' pattern found on the server.\r\nPlease enter database name manually.", "Not Found", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            catch (Exception ex)
            {
                _lblStatus.Text = $"Database detection failed: {ex.Message}";
                XtraMessageBox.Show($"Unable to query sys.databases:\r\n{ex.Message}", "Detection Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _btnDetectDb.Enabled = true;
                Cursor = Cursors.Default;
            }
        }

        private void LoadSampleTags()
        {
            var sample = new List<ArchiveTagItem>
            {
                new ArchiveTagItem { ValueID = 348, ValueName = "Pressure_Bar", VarType = 7, CompressionMode = 0, Flags = 0 },
                new ArchiveTagItem { ValueID = 349, ValueName = "Inlet_Temp_RTD01", VarType = 7, CompressionMode = 0, Flags = 0 },
                new ArchiveTagItem { ValueID = 350, ValueName = "Outlet_Temp_RTD02", VarType = 7, CompressionMode = 0, Flags = 0 },
                new ArchiveTagItem { ValueID = 351, ValueName = "Chamber_Temp_RTD03", VarType = 7, CompressionMode = 0, Flags = 0 },
                new ArchiveTagItem { ValueID = 352, ValueName = "Hydraulic_Oil_Temp_RTD04", VarType = 7, CompressionMode = 0, Flags = 0 },
                new ArchiveTagItem { ValueID = 353, ValueName = "Steam_Trap_TT07", VarType = 7, CompressionMode = 0, Flags = 0 },
                new ArchiveTagItem { ValueID = 354, ValueName = "Process_Pressure_PT01", VarType = 7, CompressionMode = 0, Flags = 0 },
                new ArchiveTagItem { ValueID = 355, ValueName = "Feed_Pressure_PT03", VarType = 7, CompressionMode = 0, Flags = 0 }
            };

            _tags.Clear();
            _tags.AddRange(sample);

            foreach (var t in _tags)
            {
                DiscoveredValueIdToName[t.ValueID] = t.ValueName;
                DiscoveredTagNameToId[t.ValueName] = t.ValueID;
                t.IsSelected = _selectedTagIds.Contains(t.ValueID);
            }

            _grid.DataSource = null;
            _grid.DataSource = _tags;
            _grid.RefreshDataSource();
            UpdateStatusText();
        }

        private async Task LoadTagsFromDatabaseAsync()
        {
            var connStr = _txtConnStr.Text?.Trim();
            if (string.IsNullOrWhiteSpace(connStr))
            {
                XtraMessageBox.Show(
                    "Please enter a valid SQL connection string pointing to the WinCC Runtime archive database.",
                    "Connection Required",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            _btnConnect.Enabled = false;
            _lblStatus.Text = "Connecting to SQL Server and querying dbo.Archive...";
            Cursor = Cursors.WaitCursor;

            try
            {
                var loaded = await Task.Run(() =>
                {
                    var items = new List<ArchiveTagItem>();
                    using (var conn = new SqlConnection(connStr))
                    {
                        conn.Open();
                        const string sql = "SELECT ValueID, ValueName, VarType, CompressionMode, Flags FROM dbo.Archive ORDER BY ValueID";
                        using (var cmd = new SqlCommand(sql, conn))
                        {
                            cmd.CommandTimeout = 30;
                            using (var r = cmd.ExecuteReader())
                            {
                                while (r.Read())
                                {
                                    int valId = r["ValueID"] != DBNull.Value ? Convert.ToInt32(r["ValueID"]) : 0;
                                    string valName = r["ValueName"] != DBNull.Value ? r["ValueName"].ToString() : string.Empty;
                                    int varType = r["VarType"] != DBNull.Value ? Convert.ToInt32(r["VarType"]) : 0;
                                    int comp = r["CompressionMode"] != DBNull.Value ? Convert.ToInt32(r["CompressionMode"]) : 0;
                                    int flags = r["Flags"] != DBNull.Value ? Convert.ToInt32(r["Flags"]) : 0;

                                    items.Add(new ArchiveTagItem
                                    {
                                        ValueID = valId,
                                        ValueName = valName,
                                        VarType = varType,
                                        CompressionMode = comp,
                                        Flags = flags
                                    });
                                }
                            }
                        }
                    }
                    return items;
                });

                _tags.Clear();
                _tags.AddRange(loaded);

                // Update discovered tags cache
                foreach (var t in _tags)
                {
                    DiscoveredValueIdToName[t.ValueID] = t.ValueName;
                    if (!string.IsNullOrWhiteSpace(t.ValueName))
                    {
                        DiscoveredTagNameToId[t.ValueName] = t.ValueID;
                    }
                    t.IsSelected = _selectedTagIds.Contains(t.ValueID);
                }

                _grid.DataSource = null;
                _grid.DataSource = _tags;
                _grid.RefreshDataSource();

                UpdateStatusText();
            }
            catch (Exception ex)
            {
                _lblStatus.Text = $"Query failed: {ex.Message}";
                XtraMessageBox.Show(
                    $"Unable to query dbo.Archive:\r\n\r\n{ex.Message}\r\n\r\n" +
                    "Please check server name, database name, and credentials.\r\n" +
                    "Tip: You can also click 'Detect CC DB' to automatically find the latest WinCC archive database.",
                    "dbo.Archive Query Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            finally
            {
                _btnConnect.Enabled = true;
                Cursor = Cursors.Default;
            }
        }

        private void UpdateStatusText()
        {
            var count = _selectedTagIds.Count;
            var ids = string.Join(";", _selectedTagIds.OrderBy(x => x));
            _lblStatus.Text = $"{count} tag(s) selected [Total in archive: {_tags.Count}]  IDs: {ids}";
        }

        private void ApplyAndClose()
        {
            _view.PostEditor();
            _view.UpdateCurrentRow();

            if (_tags.Count > 0)
            {
                _selectedTagIds.Clear();
                foreach (var t in _tags.Where(x => x.IsSelected))
                {
                    _selectedTagIds.Add(t.ValueID);
                }
            }

            DialogResult = DialogResult.OK;
            Close();
        }

        private void ConfigureDateEdit(DateEdit edit)
        {
            edit.Properties.DisplayFormat.FormatType = FormatType.DateTime;
            edit.Properties.DisplayFormat.FormatString = _dateTimeFormat;
            edit.Properties.EditFormat.FormatType = FormatType.DateTime;
            edit.Properties.EditFormat.FormatString = _dateTimeFormat;
            edit.Properties.EditMask = _dateTimeFormat;
            edit.Properties.UseMaskAsDisplayFormat = true;
            edit.Properties.CalendarTimeEditing = DefaultBoolean.True;
            edit.Properties.CalendarView = DevExpress.XtraEditors.Repository.CalendarView.Classic;
        }

        private async Task TestFetchSelectedTagsAsync()
        {
            var connStr = _txtConnStr.Text?.Trim();
            if (string.IsNullOrWhiteSpace(connStr))
            {
                XtraMessageBox.Show("Please enter or detect a valid WinCC archive database connection string first.", "Connection Required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _view.PostEditor();
            _view.UpdateCurrentRow();

            var selected = _tags.Where(t => t.IsSelected).Select(t => t.ValueID).Distinct().OrderBy(x => x).ToList();
            if (selected.Count == 0)
            {
                XtraMessageBox.Show("No tags are currently selected.\r\nPlease check at least one tag in the grid before testing fetch.", "No Tags Selected", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var tagList = string.Join(";", selected);

            DateTime fromLocal = _dtTestFrom.DateTime != DateTime.MinValue ? _dtTestFrom.DateTime : DateTime.Now.AddHours(-1);
            DateTime toLocal = _dtTestTo.DateTime != DateTime.MinValue ? _dtTestTo.DateTime : DateTime.Now;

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

            _btnTestFetch.Enabled = false;
            _lblStatus.Text = $"Fetching archive data for {selected.Count} tag(s) ({timeBeginStr} to {timeEndStr} UTC)...";
            Cursor = Cursors.WaitCursor;

            var sw = Stopwatch.StartNew();

            try
            {
                var rows = await Task.Run(() =>
                {
                    var list = new List<WinCcArchiveDataPreviewForm.ArchivePreviewRow>();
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
                        using (var cmd = new SqlCommand(sql, conn))
                        {
                            cmd.CommandTimeout = 45;
                            cmd.Parameters.Add(new SqlParameter("@pList", SqlDbType.NVarChar) { Value = tagList });
                            cmd.Parameters.Add(new SqlParameter("@pTimeBegin", SqlDbType.NVarChar) { Value = timeBeginStr });
                            cmd.Parameters.Add(new SqlParameter("@pTimeEnd", SqlDbType.NVarChar) { Value = timeEndStr });
                            cmd.Parameters.Add(new SqlParameter("@pTimestep", SqlDbType.NVarChar) { Value = _timestep });
                            cmd.Parameters.Add(new SqlParameter("@pAggMode", SqlDbType.Int) { Value = _aggMode });
                            cmd.Parameters.Add(new SqlParameter("@pLsName", SqlDbType.NVarChar) { Value = _linkedServerName });

                            using (var r = cmd.ExecuteReader())
                            {
                                while (r.Read())
                                {
                                    int valId = 0;
                                    var vidObj = r["ValueID"];
                                    if (vidObj != null && vidObj != DBNull.Value)
                                        int.TryParse(vidObj.ToString(), out valId);

                                    string tagName = $"Tag_{valId}";
                                    if (DiscoveredValueIdToName.TryGetValue(valId, out var mappedName) && !string.IsNullOrWhiteSpace(mappedName))
                                        tagName = mappedName;

                                    string timeLocalStr = string.Empty;
                                    string timeUtcStr = string.Empty;
                                    var tsObj = r["Timestamp"];
                                    if (tsObj is DateTime dt)
                                    {
                                        var local = dt.Kind == DateTimeKind.Utc ? dt.ToLocalTime() : DateTime.SpecifyKind(dt, DateTimeKind.Utc).ToLocalTime();
                                        timeLocalStr = local.ToString(_dateTimeFormat, CultureInfo.InvariantCulture);
                                        timeUtcStr = dt.ToString(_dateTimeFormat, CultureInfo.InvariantCulture);
                                    }
                                    else if (tsObj != null && tsObj != DBNull.Value)
                                    {
                                        if (DateTime.TryParse(tsObj.ToString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var pDt))
                                        {
                                            timeLocalStr = pDt.ToLocalTime().ToString(_dateTimeFormat, CultureInfo.InvariantCulture);
                                            timeUtcStr = pDt.ToString(_dateTimeFormat, CultureInfo.InvariantCulture);
                                        }
                                        else
                                        {
                                            timeLocalStr = tsObj.ToString() ?? "";
                                        }
                                    }

                                    double val = 0.0;
                                    var rvObj = r["RealValue"];
                                    if (rvObj != null && rvObj != DBNull.Value)
                                        double.TryParse(rvObj.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out val);

                                    int quality = 0;
                                    var qObj = r["Quality"];
                                    if (qObj != null && qObj != DBNull.Value) int.TryParse(qObj.ToString(), out quality);

                                    int flags = 0;
                                    var fObj = r["Flags"];
                                    if (fObj != null && fObj != DBNull.Value) int.TryParse(fObj.ToString(), out flags);

                                    list.Add(new WinCcArchiveDataPreviewForm.ArchivePreviewRow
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
                    return list;
                });

                sw.Stop();

                _lblStatus.Text = $"Fetch completed in {sw.ElapsedMilliseconds}ms! {rows.Count} record(s) retrieved.";

                string header = $"Live Archive Data Fetch: {rows.Count} Samples ({sw.ElapsedMilliseconds}ms)";
                string details = $"ValueIDs: {tagList} | Local Window: {fromLocal:yyyy-MM-dd HH:mm:ss} to {toLocal:yyyy-MM-dd HH:mm:ss} | UTC Window: {timeBeginStr} to {timeEndStr}";

                using (var dlg = new WinCcArchiveDataPreviewForm("WinCC Archive Data Preview", header, details, rows))
                {
                    dlg.ShowDialog(this);
                }
            }
            catch (Exception ex)
            {
                sw.Stop();
                _lblStatus.Text = $"Fetch error: {ex.Message}";
                XtraMessageBox.Show(
                    $"Error executing dbo.CC_SP_ReadTags:\r\n\r\n{ex.Message}\r\n\r\n" +
                    $"Query: dbo.CC_SP_ReadTags\r\n" +
                    $"Linked Server: {_linkedServerName}\r\n" +
                    $"Time Window (UTC): {timeBeginStr} to {timeEndStr}\r\n" +
                    $"Tag List: {tagList}",
                    "Live Fetch Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            finally
            {
                _btnTestFetch.Enabled = true;
                Cursor = Cursors.Default;
            }
        }
    }
}
