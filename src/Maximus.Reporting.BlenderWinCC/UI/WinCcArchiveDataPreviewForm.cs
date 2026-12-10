using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using DevExpress.Data;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Grid;

namespace Maximus.Reporting.BlenderWinCC
{
    /// <summary>
    /// Preview dialog displaying real-time or historical data points retrieved from
    /// Siemens WinCC runtime stored procedure dbo.CC_SP_ReadTags.
    /// Supports both:
    /// 1. Pivoted Matrix View (Default): Time in Rows, each Tag in its own Column.
    /// 2. Flat Log View: Sequential rows with Quality codes and Flags.
    /// </summary>
    public sealed class WinCcArchiveDataPreviewForm : XtraForm
    {
        public sealed class ArchivePreviewRow
        {
            public string TimeLocal { get; set; } = string.Empty;
            public string TimeUtc { get; set; } = string.Empty;
            public int ValueID { get; set; }
            public string TagName { get; set; } = string.Empty;
            public double Value { get; set; }
            public int Quality { get; set; }
            public int Flags { get; set; }
        }

        public static bool AutoCloseForTesting { get; set; } = false;

        private readonly GridControl _grid = new GridControl();
        private readonly GridView _view;
        private readonly LabelControl _lblHeader = new LabelControl();
        private readonly LabelControl _lblDetails = new LabelControl();
        private readonly SimpleButton _btnExportCsv = new SimpleButton();
        private readonly SimpleButton _btnClose = new SimpleButton();
        private readonly SimpleButton _btnViewMatrix = new SimpleButton();
        private readonly SimpleButton _btnViewFlat = new SimpleButton();
        private readonly LabelControl _lblActiveView = new LabelControl();

        private readonly List<ArchivePreviewRow> _rows = new List<ArchivePreviewRow>();
        private DataTable? _matrixTable;
        private List<TagInfo> _distinctTags = new List<TagInfo>();
        private bool _isMatrixView = true;

        private sealed class TagInfo
        {
            public int ValueID { get; set; }
            public string TagName { get; set; } = string.Empty;
            public string DisplayCaption { get; set; } = string.Empty;
            public string ColumnFieldName => $"Tag_{ValueID}";
        }

        public WinCcArchiveDataPreviewForm(
            string title,
            string statusHeader,
            string detailsText,
            IEnumerable<ArchivePreviewRow> rows)
        {
            Text = string.IsNullOrWhiteSpace(title) ? "WinCC Archive Live Data Fetch Preview" : title;
            var workArea = Screen.PrimaryScreen?.WorkingArea ?? SystemInformation.WorkingArea;
            Size = new Size(Math.Min(1060, Math.Max(700, (int)(workArea.Width * 0.94))), Math.Min(680, Math.Max(450, (int)(workArea.Height * 0.92))));
            MinimumSize = new Size(Math.Min(700, workArea.Width), Math.Min(450, workArea.Height));
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;


            ShowIcon = true;

            if (rows != null)
            {
                _rows.AddRange(rows);
            }

            _view = new GridView(_grid);
            _grid.MainView = _view;

            BuildPivotedMatrixData();
            InitializeComponents(statusHeader, detailsText);
            ApplyCurrentView();

            if (AutoCloseForTesting)
            {
                Shown += (_, __) =>
                {
                    DialogResult = DialogResult.OK;
                    Close();
                };
            }
        }

        /// <summary>
        /// Transforms raw archive rows into a matrix table where each unique timestamp is a row
        /// and each distinct tag is a dedicated column.
        /// </summary>
        private void BuildPivotedMatrixData()
        {
            _matrixTable = new DataTable("WinCcArchiveMatrix");

            // 1. Identify distinct tags ordered by ValueID
            _distinctTags = _rows
                .GroupBy(r => r.ValueID)
                .OrderBy(g => g.Key)
                .Select(g =>
                {
                    var first = g.First();
                    string name = !string.IsNullOrWhiteSpace(first.TagName) ? first.TagName : $"Tag_{g.Key}";
                    string caption = name == $"Tag_{g.Key}" ? $"Tag {g.Key}" : $"{name} [Tag {g.Key}]";
                    return new TagInfo
                    {
                        ValueID = g.Key,
                        TagName = name,
                        DisplayCaption = caption
                    };
                })
                .ToList();

            // 2. Add fixed timestamp columns
            _matrixTable.Columns.Add("TimeLocal", typeof(string));
            _matrixTable.Columns.Add("TimeUtc", typeof(string));

            // 3. Add one column per distinct tag
            foreach (var tag in _distinctTags)
            {
                var col = _matrixTable.Columns.Add(tag.ColumnFieldName, typeof(double));
                col.Caption = tag.DisplayCaption;
                col.AllowDBNull = true;
            }

            // 4. Group rows by timestamp (chronologically sorted)
            var timeGroups = _rows
                .GroupBy(r => r.TimeLocal)
                .OrderBy(g => ParseTimestamp(g.Key))
                .ToList();

            foreach (var group in timeGroups)
            {
                var dr = _matrixTable.NewRow();
                dr["TimeLocal"] = group.Key;
                dr["TimeUtc"] = group.First().TimeUtc;

                foreach (var item in group)
                {
                    dr[$"Tag_{item.ValueID}"] = item.Value;
                }

                _matrixTable.Rows.Add(dr);
            }
        }

        private static DateTime ParseTimestamp(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return DateTime.MinValue;
            if (DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt)) return dt;
            if (DateTime.TryParse(s, out var dt2)) return dt2;
            return DateTime.MinValue;
        }

        private void InitializeComponents(string statusHeader, string detailsText)
        {
            // Top panel
            var pnlTop = new PanelControl
            {
                Dock = DockStyle.Top,
                Height = 76,
                Padding = new Padding(12)
            };

            _lblHeader.Text = statusHeader;
            _lblHeader.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
            _lblHeader.Location = new Point(14, 10);
            _lblHeader.Size = new Size(620, 24);
            _lblHeader.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            _lblDetails.Text = detailsText;
            _lblDetails.Font = new Font("Segoe UI", 8.5F);
            _lblDetails.Location = new Point(14, 38);
            _lblDetails.Size = new Size(620, 28);
            _lblDetails.Appearance.ForeColor = ColorTranslator.FromHtml("#475569");
            _lblDetails.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            // View toggle buttons on the right side of header
            var pnlViewSwitch = new PanelControl
            {
                Dock = DockStyle.Right,
                Width = 370,
                BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder
            };

            var lblViewLabel = new LabelControl
            {
                Text = "Display Mode:",
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                Location = new Point(10, 12)
            };

            _btnViewMatrix.Text = "Matrix (Tag in Col, Time in Row)";
            _btnViewMatrix.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            _btnViewMatrix.Location = new Point(95, 8);
            _btnViewMatrix.Size = new Size(265, 28);
            _btnViewMatrix.Click += (_, _) =>
            {
                _isMatrixView = true;
                ApplyCurrentView();
            };

            _btnViewFlat.Text = "Flat Raw Log (Time, Tag, Quality)";
            _btnViewFlat.Font = new Font("Segoe UI", 8.5F, FontStyle.Regular);
            _btnViewFlat.Location = new Point(95, 40);
            _btnViewFlat.Size = new Size(265, 26);
            _btnViewFlat.Click += (_, _) =>
            {
                _isMatrixView = false;
                ApplyCurrentView();
            };

            pnlViewSwitch.Controls.AddRange(new Control[] { lblViewLabel, _btnViewMatrix, _btnViewFlat });
            pnlTop.Controls.AddRange(new Control[] { _lblHeader, _lblDetails, pnlViewSwitch });

            // Grid setup
            _grid.Dock = DockStyle.Fill;
            _view.OptionsBehavior.Editable = false;
            _view.OptionsBehavior.ReadOnly = true;
            _view.OptionsFind.AlwaysVisible = true;
            _view.OptionsFind.FindNullPrompt = "Type here to search timestamps, tags or values…";
            _view.OptionsView.ShowAutoFilterRow = false;
            _view.OptionsView.ShowGroupPanel = false;
            _view.OptionsView.ShowFooter = true;
            _view.OptionsView.EnableAppearanceEvenRow = true;
            _view.Appearance.EvenRow.BackColor = Color.FromArgb(248, 250, 252);
            _view.Appearance.HeaderPanel.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            _view.Appearance.HeaderPanel.ForeColor = Color.FromArgb(30, 41, 59);

            // Bottom panel
            var pnlBottom = new PanelControl
            {
                Dock = DockStyle.Bottom,
                Height = 48
            };

            _btnExportCsv.Text = "Export to CSV…";
            _btnExportCsv.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            _btnExportCsv.Location = new Point(14, 10);
            _btnExportCsv.Size = new Size(150, 28);
            _btnExportCsv.Click += (_, __) => ExportToCsv();

            _lblActiveView.Location = new Point(180, 15);
            _lblActiveView.Size = new Size(500, 20);
            _lblActiveView.Font = new Font("Segoe UI", 8.5F, FontStyle.Italic);
            _lblActiveView.Appearance.ForeColor = ColorTranslator.FromHtml("#475569");

            _btnClose.Text = "Close";
            _btnClose.DialogResult = DialogResult.OK;
            _btnClose.Location = new Point(940, 10);
            _btnClose.Size = new Size(100, 28);
            _btnClose.Anchor = AnchorStyles.Top | AnchorStyles.Right;

            pnlBottom.Controls.AddRange(new Control[] { _btnExportCsv, _lblActiveView, _btnClose });

            Controls.Add(_grid);
            Controls.Add(pnlTop);
            Controls.Add(pnlBottom);
        }

        /// <summary>
        /// Switches between Pivoted Matrix View (Time in Rows, Tags in Columns) and Flat Log View.
        /// </summary>
        private void ApplyCurrentView()
        {
            _view.BeginUpdate();
            try
            {
                _view.OptionsBehavior.AutoPopulateColumns = false;
                _view.Columns.Clear();

                if (_isMatrixView)
                {
                    // -------------------------------------------------------------
                    // Matrix View: Timestamps in Rows, Each Tag in its own Column
                    // -------------------------------------------------------------
                    _btnViewMatrix.Appearance.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
                    _btnViewFlat.Appearance.Font = new Font("Segoe UI", 8.5F, FontStyle.Regular);
                    _lblActiveView.Text = $"Active View: Pivoted Matrix ({_matrixTable?.Rows.Count ?? 0} timestamp rows × {_distinctTags.Count} tag columns, {_rows.Count} total samples)";

                    _grid.DataSource = _matrixTable;
                    _view.OptionsView.ColumnAutoWidth = false;

                    int visibleIdx = 0;

                    var colTimeLocal = _view.Columns.AddField("TimeLocal");
                    colTimeLocal.Caption = "Timestamp (Local)";
                    colTimeLocal.Visible = true;
                    colTimeLocal.VisibleIndex = visibleIdx++;
                    colTimeLocal.Width = 160;
                    colTimeLocal.Fixed = FixedStyle.Left;
                    colTimeLocal.AppearanceCell.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
                    colTimeLocal.AppearanceCell.ForeColor = Color.FromArgb(15, 23, 42);
                    colTimeLocal.SummaryItem.SummaryType = SummaryItemType.Count;
                    colTimeLocal.SummaryItem.DisplayFormat = "{0} Timestamps";

                    var colTimeUtc = _view.Columns.AddField("TimeUtc");
                    colTimeUtc.Caption = "Timestamp (UTC)";
                    colTimeUtc.Visible = true;
                    colTimeUtc.VisibleIndex = visibleIdx++;
                    colTimeUtc.Width = 155;
                    colTimeUtc.AppearanceCell.ForeColor = Color.FromArgb(100, 116, 139);

                    // Add dynamic tag columns in ascending ValueID order
                    foreach (var tag in _distinctTags)
                    {
                        var colTag = _view.Columns.AddField(tag.ColumnFieldName);
                        colTag.Caption = tag.DisplayCaption;
                        colTag.Visible = true;
                        colTag.VisibleIndex = visibleIdx++;
                        colTag.Width = Math.Max(140, tag.DisplayCaption.Length * 8 + 30);
                        colTag.DisplayFormat.FormatType = FormatType.Numeric;
                        colTag.DisplayFormat.FormatString = "0.0000";
                        colTag.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Far;
                        colTag.AppearanceHeader.TextOptions.HAlignment = HorzAlignment.Far;
                        colTag.AppearanceCell.Font = new Font("Consolas", 9F);
                        colTag.SummaryItem.SummaryType = SummaryItemType.Average;
                        colTag.SummaryItem.DisplayFormat = "Avg: {0:0.00}";
                    }
                }
                else
                {
                    // -------------------------------------------------------------
                    // Flat Log View: Sequential rows with Quality and Flags
                    // -------------------------------------------------------------
                    _btnViewMatrix.Appearance.Font = new Font("Segoe UI", 8.5F, FontStyle.Regular);
                    _btnViewFlat.Appearance.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
                    _lblActiveView.Text = $"Active View: Flat Raw Log ({_rows.Count} sequential samples with Quality & Flags)";

                    _grid.DataSource = _rows;
                    _view.OptionsView.ColumnAutoWidth = true;

                    int visibleIdx = 0;

                    var colTimeLocal = _view.Columns.AddField("TimeLocal");
                    colTimeLocal.Caption = "Timestamp (Local)";
                    colTimeLocal.Visible = true;
                    colTimeLocal.VisibleIndex = visibleIdx++;
                    colTimeLocal.Width = 155;
                    colTimeLocal.SummaryItem.SummaryType = SummaryItemType.Count;
                    colTimeLocal.SummaryItem.DisplayFormat = "{0} Rows";

                    var colTimeUtc = _view.Columns.AddField("TimeUtc");
                    colTimeUtc.Caption = "Timestamp (UTC)";
                    colTimeUtc.Visible = true;
                    colTimeUtc.VisibleIndex = visibleIdx++;
                    colTimeUtc.Width = 155;

                    var colValId = _view.Columns.AddField("ValueID");
                    colValId.Caption = "ValueID";
                    colValId.Visible = true;
                    colValId.VisibleIndex = visibleIdx++;
                    colValId.Width = 75;

                    var colTagName = _view.Columns.AddField("TagName");
                    colTagName.Caption = "Tag Name";
                    colTagName.Visible = true;
                    colTagName.VisibleIndex = visibleIdx++;
                    colTagName.Width = 240;

                    var colValue = _view.Columns.AddField("Value");
                    colValue.Caption = "Value";
                    colValue.Visible = true;
                    colValue.VisibleIndex = visibleIdx++;
                    colValue.Width = 110;
                    colValue.DisplayFormat.FormatType = FormatType.Numeric;
                    colValue.DisplayFormat.FormatString = "0.0000";
                    colValue.AppearanceCell.TextOptions.HAlignment = HorzAlignment.Far;
                    colValue.AppearanceHeader.TextOptions.HAlignment = HorzAlignment.Far;
                    colValue.AppearanceCell.Font = new Font("Consolas", 9F);
                    colValue.SummaryItem.SummaryType = SummaryItemType.Average;
                    colValue.SummaryItem.DisplayFormat = "Avg: {0:0.00}";

                    var colQuality = _view.Columns.AddField("Quality");
                    colQuality.Caption = "Quality";
                    colQuality.Visible = true;
                    colQuality.VisibleIndex = visibleIdx++;
                    colQuality.Width = 80;

                    var colFlags = _view.Columns.AddField("Flags");
                    colFlags.Caption = "Flags";
                    colFlags.Visible = true;
                    colFlags.VisibleIndex = visibleIdx++;
                    colFlags.Width = 75;
                }
            }
            finally
            {
                _view.EndUpdate();
            }
        }

        private static string SanitizeCsvCell(string? value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            var s = value!;
            if (!double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
            {
                var trimmedStart = s.TrimStart();
                if (trimmedStart.Length > 0 && (trimmedStart[0] == '=' || trimmedStart[0] == '+' || trimmedStart[0] == '-' || trimmedStart[0] == '@' || trimmedStart[0] == '\t' || trimmedStart[0] == '\r'))
                {
                    s = "'" + s;
                }
            }
            return s.Replace("\"", "\"\"");
        }

        private void ExportToCsv()
        {
            if (_rows.Count == 0)
            {
                XtraMessageBox.Show("No data rows available to export.", "Export Empty", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string defaultFileName = _isMatrixView
                ? $"WinCC_Archive_Matrix_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
                : $"WinCC_Archive_Raw_{DateTime.Now:yyyyMMdd_HHmmss}.csv";

            using (var sfd = new SaveFileDialog
            {
                Title = _isMatrixView
                    ? "Export Pivoted Matrix (Tags in Columns, Time in Rows) to CSV"
                    : "Export Flat Raw Archive Log to CSV",
                Filter = "CSV Files (*.csv)|*.csv|All Files (*.*)|*.*",
                FileName = defaultFileName
            })
            {
                if (sfd.ShowDialog(this) == DialogResult.OK)
                {
                    try
                    {
                        using (var sw = new StreamWriter(sfd.FileName))
                        {
                            if (_isMatrixView && _matrixTable != null)
                            {
                                // Export Matrix: Timestamp_Local, Timestamp_UTC, Tag1, Tag2...
                                var headers = new List<string> { "Timestamp_Local", "Timestamp_UTC" };
                                foreach (var t in _distinctTags)
                                {
                                    headers.Add($"\"{SanitizeCsvCell(t.DisplayCaption)}\"");
                                }
                                sw.WriteLine(string.Join(",", headers));

                                foreach (DataRow r in _matrixTable.Rows)
                                {
                                    var fields = new List<string>
                                    {
                                        $"\"{SanitizeCsvCell(Convert.ToString(r["TimeLocal"]))}\"",
                                        $"\"{SanitizeCsvCell(Convert.ToString(r["TimeUtc"]))}\""
                                    };

                                    foreach (var t in _distinctTags)
                                    {
                                        var val = r[t.ColumnFieldName];
                                        if (val != null && val != DBNull.Value && double.TryParse(val.ToString(), out var d))
                                        {
                                            fields.Add(d.ToString("F4", CultureInfo.InvariantCulture));
                                        }
                                        else
                                        {
                                            fields.Add(string.Empty);
                                        }
                                    }
                                    sw.WriteLine(string.Join(",", fields));
                                }
                            }
                            else
                            {
                                // Export Flat
                                sw.WriteLine("Timestamp_Local,Timestamp_UTC,ValueID,TagName,Value,Quality,Flags");
                                foreach (var r in _rows)
                                {
                                    sw.WriteLine($"\"{SanitizeCsvCell(Convert.ToString(r.TimeLocal))}\",\"{SanitizeCsvCell(Convert.ToString(r.TimeUtc))}\",{r.ValueID},\"{SanitizeCsvCell(r.TagName)}\",{r.Value.ToString("F4", CultureInfo.InvariantCulture)},{r.Quality},\"{SanitizeCsvCell(Convert.ToString(r.Flags))}\"");
                                }
                            }
                        }

                        int rowCount = _isMatrixView ? (_matrixTable?.Rows.Count ?? 0) : _rows.Count;
                        XtraMessageBox.Show(
                            $"Successfully exported {rowCount} rows to:" + Environment.NewLine + sfd.FileName,
                            "Export Complete",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information);
                    }
                    catch (Exception ex)
                    {
                        XtraMessageBox.Show("Failed to export CSV file:" + Environment.NewLine + ex.Message, "Export Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }
        }
    }
}
