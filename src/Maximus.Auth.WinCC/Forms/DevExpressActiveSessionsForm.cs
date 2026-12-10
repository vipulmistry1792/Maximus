using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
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
/// Modern DevExpress Active SCADA Sessions Form with GridControl, GridView,
/// and SimpleButton to view and force logout operator sessions.
/// </summary>
public sealed class DevExpressActiveSessionsForm : XtraForm
{
    private readonly IAuthRepository _repository;
    private readonly string _currentUser;
    private readonly string? _station;

    private GridControl _grid = null!;
    private GridView _view = null!;
    private SimpleButton _btnForceLogout = null!;
    private SimpleButton _btnRefresh = null!;
    private SimpleButton _btnClose = null!;
    private LabelControl _lblStatus = null!;

    private List<ActiveSessionEntry> _sessions = new();

    public DevExpressActiveSessionsForm(
        IAuthRepository repository,
        string currentUser = "Administrator",
        string? station = null)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _currentUser = string.IsNullOrWhiteSpace(currentUser) ? "Administrator" : currentUser;
        _station = station;

        DevExpressThemeHelper.ApplyFormStyle(this, "Active SCADA Sessions — WinCC SCADA", 840, 520);
        InitializeUi();
        LoadData();
    }

    private void InitializeUi()
    {
        SuspendLayout();

        // Top Toolbar
        var pnlToolbar = new PanelControl
        {
            Dock = DockStyle.Top,
            Height = 55,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(12, 10, 12, 10)
        };

        _btnForceLogout = new SimpleButton
        {
            Text = "Force Logout Session",
            Location = new Point(12, 10),
            Size = new Size(160, 34),
            Parent = pnlToolbar,
            Cursor = Cursors.Hand
        };
        _btnForceLogout.Appearance.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
        _btnForceLogout.Click += OnForceLogoutClicked;

        _btnRefresh = new SimpleButton
        {
            Text = "Refresh",
            Location = new Point(180, 10),
            Size = new Size(90, 34),
            Parent = pnlToolbar,
            Cursor = Cursors.Hand
        };
        _btnRefresh.Click += (s, e) => LoadData();

        _btnClose = new SimpleButton
        {
            Text = "Close",
            Location = new Point(280, 10),
            Size = new Size(80, 34),
            Parent = pnlToolbar,
            Cursor = Cursors.Hand
        };
        _btnClose.Click += (s, e) => Close();

        Controls.Add(pnlToolbar);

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
        _lblStatus.Text = "Querying active SCADA sessions...";
        _lblStatus.ForeColor = Color.White;

        try
        {
            var rawSessions = await _repository.GetActiveSessionsAsync().ConfigureAwait(true);
            _sessions = rawSessions.ToList();
            _grid.DataSource = new BindingList<ActiveSessionEntry>(_sessions);

            _lblStatus.Text = $"Total Active Operator Sessions: {_sessions.Count}";
            _lblStatus.ForeColor = Color.LimeGreen;
        }
        catch (Exception ex)
        {
            _lblStatus.Text = "Error loading sessions: " + ex.Message;
            _lblStatus.ForeColor = Color.OrangeRed;
        }
    }

    private ActiveSessionEntry? GetSelectedSession()
    {
        int rowHandle = _view.FocusedRowHandle;
        if (rowHandle >= 0 && rowHandle < _sessions.Count)
        {
            return _view.GetRow(rowHandle) as ActiveSessionEntry;
        }
        return null;
    }

    private async void OnForceLogoutClicked(object? sender, EventArgs e)
    {
        var sel = GetSelectedSession();
        if (sel == null)
        {
            XtraMessageBox.Show(this, "Please select an active session to terminate.", "Active Sessions", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (XtraMessageBox.Show(this, $"Are you sure you want to force logout user '{sel.Username}' on station '{sel.IpAddress}'?", "Confirm Session Termination", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
        {
            try
            {
                await _repository.ForceLogoutUserAsync(sel.Username, _currentUser).ConfigureAwait(true);
                _lblStatus.Text = $"✓ Session for '{sel.Username}' terminated and audit logged.";
                _lblStatus.ForeColor = Color.LimeGreen;
                LoadData();
            }
            catch (Exception ex)
            {
                _lblStatus.Text = "Termination failed: " + ex.Message;
                _lblStatus.ForeColor = Color.OrangeRed;
            }
        }
    }
}
