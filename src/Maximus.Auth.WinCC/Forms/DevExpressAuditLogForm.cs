using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Maximus.Auth.Core.Models;
using Maximus.Auth.Infrastructure;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace Maximus.Auth.WinCC.Forms;

/// <summary>
/// Modern DevExpress 21 CFR Part 11 Audit Trail Form with GridControl,
/// GridView, DateEdit filters, and native DevExpress Excel / PDF export.
/// </summary>
public sealed class DevExpressAuditLogForm : XtraForm
{
    private readonly IAuditLoggerService _auditService;

    private GridControl _grid = null!;
    private GridView _view = null!;
    private DateEdit _dtFrom = null!;
    private DateEdit _dtTo = null!;
    private TextEdit _txtSearch = null!;
    private SimpleButton _btnFilter = null!;
    private SimpleButton _btnRefresh = null!;
    private SimpleButton _btnExportXlsx = null!;
    private SimpleButton _btnExportPdf = null!;
    private LabelControl _lblStatus = null!;

    private List<AuditLogEntry> _logs = new();

    public DevExpressAuditLogForm(IAuditLoggerService auditService)
    {
        _auditService = auditService ?? throw new ArgumentNullException(nameof(auditService));

        DevExpressThemeHelper.ApplyFormStyle(this, "21 CFR Part 11 Electronic Audit Trail — WinCC SCADA", 1080, 640);
        InitializeUi();
        LoadData();
    }

    private void InitializeUi()
    {
        SuspendLayout();

        // Top Filter Bar
        var pnlFilter = new PanelControl
        {
            Dock = DockStyle.Top,
            Height = 65,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(12, 12, 12, 12)
        };

        var lblFrom = new LabelControl { Text = "From:", Location = new Point(15, 20), Parent = pnlFilter };
        _dtFrom = new DateEdit { Location = new Point(55, 17), Width = 115, Parent = pnlFilter };
        _dtFrom.DateTime = DateTime.Today.AddDays(-7);

        var lblTo = new LabelControl { Text = "To:", Location = new Point(180, 20), Parent = pnlFilter };
        _dtTo = new DateEdit { Location = new Point(205, 17), Width = 115, Parent = pnlFilter };
        _dtTo.DateTime = DateTime.Today.AddDays(1);

        var lblSearch = new LabelControl { Text = "Search:", Location = new Point(335, 20), Parent = pnlFilter };
        _txtSearch = new TextEdit { Location = new Point(385, 17), Width = 150, Parent = pnlFilter };
        _txtSearch.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) LoadData(); };

        _btnFilter = new SimpleButton { Text = "Filter", Location = new Point(545, 16), Size = new Size(80, 30), Parent = pnlFilter, Cursor = Cursors.Hand };
        _btnFilter.Click += (s, e) => LoadData();

        _btnRefresh = new SimpleButton { Text = "Refresh", Location = new Point(635, 16), Size = new Size(80, 30), Parent = pnlFilter, Cursor = Cursors.Hand };
        _btnRefresh.Click += (s, e) => LoadData();

        _btnExportXlsx = new SimpleButton { Text = "Export Excel", Location = new Point(735, 16), Size = new Size(105, 30), Parent = pnlFilter, Cursor = Cursors.Hand };
        _btnExportXlsx.Click += OnExportXlsxClicked;

        _btnExportPdf = new SimpleButton { Text = "Export PDF", Location = new Point(850, 16), Size = new Size(100, 30), Parent = pnlFilter, Cursor = Cursors.Hand };
        _btnExportPdf.Click += OnExportPdfClicked;

        Controls.Add(pnlFilter);

        // Bottom Status Panel
        var pnlBottom = new PanelControl
        {
            Dock = DockStyle.Bottom,
            Height = 40,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(15, 8, 15, 8)
        };
        _lblStatus = new LabelControl
        {
            Text = "Ready",
            Dock = DockStyle.Fill,
            Parent = pnlBottom,
            Font = new Font("Segoe UI", 9f, FontStyle.Regular)
        };
        Controls.Add(pnlBottom);

        // Center GridControl
        _grid = new GridControl { Dock = DockStyle.Fill };
        _view = new GridView(_grid);
        _grid.MainView = _view;
        _grid.ViewCollection.Add(_view);

        // Grid Settings
        _view.OptionsBehavior.Editable = false;
        _view.OptionsBehavior.ReadOnly = true;
        _view.OptionsSelection.EnableAppearanceFocusedRow = true;
        _view.OptionsView.ShowAutoFilterRow = true;
        _view.OptionsFind.AlwaysVisible = true;
        _view.RowHeight = 28;

        Controls.Add(_grid);
        _grid.BringToFront();

        ResumeLayout(false);
    }

    private async void LoadData()
    {
        _lblStatus.Text = "Querying 21 CFR Part 11 audit records...";
        _lblStatus.ForeColor = Color.White;

        try
        {
            DateTime? from = _dtFrom.DateTime > DateTime.MinValue ? _dtFrom.DateTime : null;
            DateTime? to = _dtTo.DateTime > DateTime.MinValue ? _dtTo.DateTime : null;
            string? search = string.IsNullOrWhiteSpace(_txtSearch.Text) ? null : _txtSearch.Text.Trim();

            var rawLogs = await _auditService.GetAuditLogsAsync(from, to, search, null).ConfigureAwait(true);
            _logs = rawLogs.ToList();

            _grid.DataSource = new BindingList<AuditLogEntry>(_logs);

            // Format timestamp column if present
            var colTime = _view.Columns["Timestamp"];
            if (colTime != null)
            {
                colTime.DisplayFormat.FormatType = DevExpress.Utils.FormatType.DateTime;
                colTime.DisplayFormat.FormatString = "yyyy-MM-dd HH:mm:ss.fff";
            }

            _lblStatus.Text = $"Audit records loaded: {_logs.Count} (Period: {_dtFrom.DateTime:yyyy-MM-dd} to {_dtTo.DateTime:yyyy-MM-dd})";
            _lblStatus.ForeColor = Color.LimeGreen;
        }
        catch (Exception ex)
        {
            _lblStatus.Text = "Error loading audit records: " + ex.Message;
            _lblStatus.ForeColor = Color.OrangeRed;
        }
    }

    private void OnExportXlsxClicked(object? sender, EventArgs e)
    {
        using var sfd = new SaveFileDialog
        {
            Filter = "Excel Workbook (*.xlsx)|*.xlsx",
            FileName = $"AuditTrail_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx"
        };
        if (sfd.ShowDialog(this) == DialogResult.OK)
        {
            try
            {
                _view.ExportToXlsx(sfd.FileName);
                XtraMessageBox.Show(this, "Audit trail exported successfully to Excel.", "Export Successful", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                XtraMessageBox.Show(this, "Export failed: " + ex.Message, "Export Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    private void OnExportPdfClicked(object? sender, EventArgs e)
    {
        using var sfd = new SaveFileDialog
        {
            Filter = "PDF Document (*.pdf)|*.pdf",
            FileName = $"AuditTrail_{DateTime.Now:yyyyMMdd_HHmmss}.pdf"
        };
        if (sfd.ShowDialog(this) == DialogResult.OK)
        {
            try
            {
                _view.ExportToPdf(sfd.FileName);
                XtraMessageBox.Show(this, "Audit trail exported successfully to PDF.", "Export Successful", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                XtraMessageBox.Show(this, "Export failed: " + ex.Message, "Export Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}

