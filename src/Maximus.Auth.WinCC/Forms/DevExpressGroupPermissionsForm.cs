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
using DevExpress.XtraEditors.Repository;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace Maximus.Auth.WinCC.Forms;

/// <summary>
/// Modern DevExpress Group Permissions & Role Matrix Form with GridControl,
/// GridView, repository checkboxes for Level 1..6 permissions, and SimpleButtons.
/// </summary>
public sealed class DevExpressGroupPermissionsForm : XtraForm
{
    private readonly IUserManagementService _userService;
    private readonly string _currentUser;
    private readonly string? _station;

    private GridControl _grid = null!;
    private GridView _view = null!;
    private SimpleButton _btnAdd = null!;
    private SimpleButton _btnEdit = null!;
    private SimpleButton _btnDelete = null!;
    private SimpleButton _btnRefresh = null!;
    private LabelControl _lblStatus = null!;

    private List<GroupPermission> _groups = new();

    public DevExpressGroupPermissionsForm(
        IUserManagementService userService,
        string currentUser = "Administrator",
        string? station = null)
    {
        _userService = userService ?? throw new ArgumentNullException(nameof(userService));
        _currentUser = string.IsNullOrWhiteSpace(currentUser) ? "Administrator" : currentUser;
        _station = station;

        DevExpressThemeHelper.ApplyFormStyle(this, "Group Permissions & Role Matrix — WinCC SCADA", 980, 580);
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

        _btnAdd = CreateButton(pnlToolbar, "Add Group", 12, OnAddGroupClicked);
        _btnEdit = CreateButton(pnlToolbar, "Edit Group", 125, OnEditGroupClicked);
        _btnDelete = CreateButton(pnlToolbar, "Delete Group", 238, OnDeleteGroupClicked);
        _btnRefresh = CreateButton(pnlToolbar, "Refresh", 355, (s, e) => LoadData());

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
        _view.OptionsSelection.MultiSelect = false;
        _view.OptionsView.ShowGroupPanel = false;
        _view.OptionsView.ShowAutoFilterRow = true;
        _view.OptionsFind.AlwaysVisible = true;
        _view.RowHeight = 28;
        _view.DoubleClick += (s, e) => OnEditGroupClicked(s, e);

        // Custom RepositoryItemCheckEdit for boolean columns
        var repCheck = new RepositoryItemCheckEdit();
        _grid.RepositoryItems.Add(repCheck);

        Controls.Add(_grid);
        _grid.BringToFront();

        ResumeLayout(false);
    }

    private static SimpleButton CreateButton(Control parent, string text, int x, EventHandler handler)
    {
        var btn = new SimpleButton
        {
            Text = text,
            Location = new Point(x, 10),
            Size = new Size(105, 34),
            Parent = parent,
            Cursor = Cursors.Hand
        };
        btn.Appearance.Font = new Font("Segoe UI", 9f, FontStyle.Regular);
        btn.Click += handler;
        return btn;
    }

    private async void LoadData()
    {
        _lblStatus.Text = "Loading group permissions matrix...";
        _lblStatus.ForeColor = Color.White;

        try
        {
            var rawGroups = await _userService.GetGroupsAsync().ConfigureAwait(true);
            _groups = rawGroups.ToList();
            _grid.DataSource = new BindingList<GroupPermission>(_groups);
            _lblStatus.Text = $"Total Security Groups: {_groups.Count}";
            _lblStatus.ForeColor = Color.LimeGreen;
        }
        catch (Exception ex)
        {
            _lblStatus.Text = "Error loading groups: " + ex.Message;
            _lblStatus.ForeColor = Color.OrangeRed;
        }
    }

    private GroupPermission? GetSelectedGroup()
    {
        int rowHandle = _view.FocusedRowHandle;
        if (rowHandle >= 0 && rowHandle < _groups.Count)
        {
            return _view.GetRow(rowHandle) as GroupPermission;
        }
        return null;
    }

    private async void OnAddGroupClicked(object? sender, EventArgs e)
    {
        using var dlg = new DevExpressGroupEditForm(isNew: true);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            _lblStatus.Text = "Creating security group...";
            var res = await _userService.CreateGroupAsync(dlg.Group, _currentUser, _station).ConfigureAwait(true);
            if (res.Success)
            {
                _lblStatus.Text = $"✓ Group '{dlg.Group.GroupName}' created successfully.";
                _lblStatus.ForeColor = Color.LimeGreen;
                LoadData();
            }
            else
            {
                _lblStatus.Text = res.Message;
                _lblStatus.ForeColor = Color.OrangeRed;
            }
        }
    }

    private async void OnEditGroupClicked(object? sender, EventArgs e)
    {
        var sel = GetSelectedGroup();
        if (sel == null)
        {
            XtraMessageBox.Show(this, "Please select a group to edit.", "Group Permissions", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var dlg = new DevExpressGroupEditForm(isNew: false, existing: sel);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            _lblStatus.Text = $"Updating group '{sel.GroupName}'...";
            var res = await _userService.UpdateGroupAsync(dlg.Group, _currentUser, _station).ConfigureAwait(true);
            if (res.Success)
            {
                _lblStatus.Text = $"✓ Group '{sel.GroupName}' updated successfully.";
                _lblStatus.ForeColor = Color.LimeGreen;
                LoadData();
            }
            else
            {
                _lblStatus.Text = res.Message;
                _lblStatus.ForeColor = Color.OrangeRed;
            }
        }
    }

    private async void OnDeleteGroupClicked(object? sender, EventArgs e)
    {
        var sel = GetSelectedGroup();
        if (sel == null)
        {
            XtraMessageBox.Show(this, "Please select a group to delete.", "Group Permissions", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (XtraMessageBox.Show(this, $"Are you sure you want to delete group '{sel.GroupName}' (ID: {sel.GroupId})?", "Confirm Deletion", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
        {
            var res = await _userService.DeleteGroupAsync(sel.GroupId, sel.GroupName, _currentUser, _station).ConfigureAwait(true);
            if (res.Success)
            {
                _lblStatus.Text = $"✓ Group '{sel.GroupName}' deleted.";
                _lblStatus.ForeColor = Color.LimeGreen;
                LoadData();
            }
            else
            {
                _lblStatus.Text = res.Message;
                _lblStatus.ForeColor = Color.OrangeRed;
            }
        }
    }
}

/// <summary>
/// Modal dialog for adding or editing a Group Permission Matrix entry using DevExpress controls.
/// </summary>
public sealed class DevExpressGroupEditForm : XtraForm
{
    private readonly bool _isNew;
    private TextEdit _txtName = null!;
    private TextEdit _txtPurpose = null!;
    private SpinEdit _spnTimeout = null!;
    private CheckEdit _chkL1 = null!;
    private CheckEdit _chkL2 = null!;
    private CheckEdit _chkL3 = null!;
    private CheckEdit _chkL4 = null!;
    private CheckEdit _chkL5 = null!;
    private CheckEdit _chkL6 = null!;
    private CheckEdit _chkActive = null!;

    public GroupPermission Group { get; }

    public DevExpressGroupEditForm(bool isNew, GroupPermission? existing = null)
    {
        _isNew = isNew;
        Group = existing != null ? new GroupPermission
        {
            GroupId = existing.GroupId,
            GroupName = existing.GroupName,
            Purpose = existing.Purpose,
            LoginTimeout = existing.LoginTimeout,
            LoginType = existing.LoginType,
            Permission1 = existing.Permission1,
            Permission2 = existing.Permission2,
            Permission3 = existing.Permission3,
            Permission4 = existing.Permission4,
            Permission5 = existing.Permission5,
            Permission6 = existing.Permission6,
            Is_Active = existing.Is_Active
        } : new GroupPermission { LoginTimeout = 15, Is_Active = 0 };

        DevExpressThemeHelper.ApplyFormStyle(this, isNew ? "Add Security Group" : $"Edit Group: {Group.GroupName}", 480, 480);
        InitializeUi();
    }

    private void InitializeUi()
    {
        SuspendLayout();

        int curY = 20;
        int inputX = 140;
        int inputWidth = 290;

        // Group Name
        var lblName = new LabelControl { Text = "Group Name:", Location = new Point(24, curY + 4), Parent = this };
        _txtName = new TextEdit { Text = Group.GroupName, Location = new Point(inputX, curY), Width = inputWidth, Parent = this };
        curY += 38;

        // Purpose / Description
        var lblDesc = new LabelControl { Text = "Description:", Location = new Point(24, curY + 4), Parent = this };
        _txtPurpose = new TextEdit { Text = Group.Purpose ?? "", Location = new Point(inputX, curY), Width = inputWidth, Parent = this };
        curY += 38;

        // Session Timeout
        var lblTimeout = new LabelControl { Text = "Timeout (Min):", Location = new Point(24, curY + 4), Parent = this };
        _spnTimeout = new SpinEdit { Location = new Point(inputX, curY), Width = 100, Parent = this };
        _spnTimeout.Properties.MinValue = 1;
        _spnTimeout.Properties.MaxValue = 480;
        _spnTimeout.Properties.IsFloatValue = false;
        _spnTimeout.Value = Group.LoginTimeout > 0 ? Group.LoginTimeout : 15;
        curY += 45;

        // Permission Levels Group
        var grpLevels = new GroupControl
        {
            Text = "WinCC SCADA Permission Level Matrix (LEVEL_1 .. LEVEL_6)",
            Location = new Point(24, curY),
            Size = new Size(410, 160),
            Parent = this
        };
        grpLevels.AppearanceCaption.Font = new Font("Segoe UI", 9f, FontStyle.Bold);

        _chkL1 = new CheckEdit { Text = "Level 1 (View / Operator)", Location = new Point(15, 30), Width = 180, Checked = Group.Permission1, Parent = grpLevels };
        _chkL2 = new CheckEdit { Text = "Level 2 (Process Control)", Location = new Point(210, 30), Width = 180, Checked = Group.Permission2, Parent = grpLevels };
        _chkL3 = new CheckEdit { Text = "Level 3 (Setpoint Edit)", Location = new Point(15, 65), Width = 180, Checked = Group.Permission3, Parent = grpLevels };
        _chkL4 = new CheckEdit { Text = "Level 4 (Recipe / Batch)", Location = new Point(210, 65), Width = 180, Checked = Group.Permission4, Parent = grpLevels };
        _chkL5 = new CheckEdit { Text = "Level 5 (Supervisor)", Location = new Point(15, 100), Width = 180, Checked = Group.Permission5, Parent = grpLevels };
        _chkL6 = new CheckEdit { Text = "Level 6 (Administrator)", Location = new Point(210, 100), Width = 180, Checked = Group.Permission6, Parent = grpLevels };

        _chkActive = new CheckEdit { Text = "Group is Active", Location = new Point(15, 130), Width = 180, Checked = Group.Is_Active == 0, Parent = grpLevels };

        curY += 175;

        // Buttons
        var btnSave = new SimpleButton
        {
            Text = _isNew ? "Create Group" : "Save Changes",
            Location = new Point(200, curY),
            Size = new Size(130, 34),
            Parent = this,
            Cursor = Cursors.Hand
        };
        btnSave.Appearance.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        btnSave.Click += (s, e) =>
        {
            if (string.IsNullOrWhiteSpace(_txtName.Text))
            {
                XtraMessageBox.Show(this, "Group name is required.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            Group.GroupName = _txtName.Text.Trim();
            Group.Purpose = _txtPurpose.Text.Trim();
            Group.LoginTimeout = (int)_spnTimeout.Value;
            Group.Permission1 = _chkL1.Checked;
            Group.Permission2 = _chkL2.Checked;
            Group.Permission3 = _chkL3.Checked;
            Group.Permission4 = _chkL4.Checked;
            Group.Permission5 = _chkL5.Checked;
            Group.Permission6 = _chkL6.Checked;
            Group.Is_Active = _chkActive.Checked ? 0 : 1;

            DialogResult = DialogResult.OK;
            Close();
        };

        var btnCancel = new SimpleButton
        {
            Text = "Cancel",
            Location = new Point(345, curY),
            Size = new Size(85, 34),
            Parent = this,
            Cursor = Cursors.Hand,
            DialogResult = DialogResult.Cancel
        };

        ResumeLayout(false);
    }
}

