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
/// Modern DevExpress User Administration Form with GridControl, GridView,
/// FindPanel, sorting, filtering, and DevExpress SimpleButtons.
/// </summary>
public sealed class DevExpressUserManagementForm : XtraForm
{
    private readonly IUserManagementService _userService;
    private readonly string _currentUser;
    private readonly string? _station;

    private GridControl _grid = null!;
    private GridView _view = null!;
    private SimpleButton _btnAdd = null!;
    private SimpleButton _btnEdit = null!;
    private SimpleButton _btnResetPwd = null!;
    private SimpleButton _btnBlock = null!;
    private SimpleButton _btnDelete = null!;
    private SimpleButton _btnRefresh = null!;
    private LabelControl _lblStatus = null!;

    private List<UserDisplayItem> _users = new();
    private IReadOnlyList<GroupPermission> _groups = new List<GroupPermission>();

    public DevExpressUserManagementForm(
        IUserManagementService userService,
        string currentUser = "Administrator",
        string? station = null)
    {
        _userService = userService ?? throw new ArgumentNullException(nameof(userService));
        _currentUser = string.IsNullOrWhiteSpace(currentUser) ? "Administrator" : currentUser;
        _station = station;

        DevExpressThemeHelper.ApplyFormStyle(this, "User Administration — WinCC SCADA", 980, 620);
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

        _btnAdd = CreateButton(pnlToolbar, "Add User", 12, OnAddUserClicked);
        _btnEdit = CreateButton(pnlToolbar, "Edit User", 125, OnEditUserClicked);
        _btnResetPwd = CreateButton(pnlToolbar, "Reset Password", 238, OnResetPasswordClicked);
        _btnBlock = CreateButton(pnlToolbar, "Block / Unblock", 365, OnToggleBlockClicked);
        _btnDelete = CreateButton(pnlToolbar, "Delete User", 492, OnDeleteUserClicked);
        _btnRefresh = CreateButton(pnlToolbar, "Refresh", 610, (s, e) => LoadData());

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

        // GridView Settings
        _view.OptionsBehavior.Editable = false;
        _view.OptionsBehavior.ReadOnly = true;
        _view.OptionsSelection.EnableAppearanceFocusedRow = true;
        _view.OptionsSelection.MultiSelect = false;
        _view.OptionsView.ShowGroupPanel = false;
        _view.OptionsView.ShowAutoFilterRow = true;
        _view.OptionsFind.AlwaysVisible = true;
        _view.OptionsFind.FindFilterColumns = "Username;DisplayName;GroupName";
        _view.RowHeight = 28;
        _view.DoubleClick += (s, e) => OnEditUserClicked(s, e);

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
        _lblStatus.Text = "Loading users...";
        _lblStatus.ForeColor = Color.White;

        try
        {
            _groups = await _userService.GetGroupsAsync().ConfigureAwait(true);
            var groupDict = _groups.ToDictionary(g => g.GroupId, g => g.GroupName);

            var rawUsers = await _userService.GetUsersAsync().ConfigureAwait(true);
            _users = rawUsers.Select(u => new UserDisplayItem
            {
                UserId = u.UserId,
                Username = u.Username,
                DisplayName = u.DisplayName,
                GroupId = u.GroupId,
                GroupName = groupDict.TryGetValue(u.GroupId, out var gn) ? gn : $"Group {u.GroupId}",
                IsActive = u.Is_Active == 0,
                IsBlocked = u.IsBlocked == 1,
                IsNew = u.IsNew == 1 || u.IsNew == 3,
                FailedAttempts = u.FailedAttempts,
                PasswordExpiryDate = u.PasswordExpiryDate?.ToString("yyyy-MM-dd HH:mm") ?? "Never",
                CreatedAt = u.CreatedAt.ToString("yyyy-MM-dd HH:mm"),
                LastLoginAt = u.LastLoginDate?.ToString("yyyy-MM-dd HH:mm") ?? "Never"
            }).ToList();

            _grid.DataSource = new BindingList<UserDisplayItem>(_users);
            _lblStatus.Text = $"Total users: {_users.Count} | Active: {_users.Count(u => u.IsActive && !u.IsBlocked)}";
            _lblStatus.ForeColor = Color.LimeGreen;
        }
        catch (Exception ex)
        {
            _lblStatus.Text = "Error loading users: " + ex.Message;
            _lblStatus.ForeColor = Color.OrangeRed;
        }
    }

    private UserDisplayItem? GetSelectedUser()
    {
        int rowHandle = _view.FocusedRowHandle;
        if (rowHandle >= 0 && rowHandle < _users.Count)
        {
            return _view.GetRow(rowHandle) as UserDisplayItem;
        }
        return null;
    }

    private async void OnAddUserClicked(object? sender, EventArgs e)
    {
        using var dlg = new DevExpressUserEditForm(_groups, isNew: true);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            _lblStatus.Text = "Creating user...";
            var res = await _userService.CreateUserAsync(
                dlg.Username,
                dlg.DisplayName,
                dlg.Password,
                dlg.GroupId,
                dlg.ForceChangeOnFirstLogin,
                _currentUser,
                _station).ConfigureAwait(true);

            if (res.Success)
            {
                _lblStatus.Text = $"✓ User '{dlg.Username}' created successfully.";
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

    private async void OnEditUserClicked(object? sender, EventArgs e)
    {
        var sel = GetSelectedUser();
        if (sel == null)
        {
            XtraMessageBox.Show(this, "Please select a user to edit.", "User Administration", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var dlg = new DevExpressUserEditForm(_groups, isNew: false, sel);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            _lblStatus.Text = $"Updating user '{sel.Username}'...";
            var res = await _userService.UpdateUserAsync(
                sel.UserId,
                dlg.DisplayName,
                dlg.GroupId,
                dlg.IsAccountActive,
                dlg.IsBlocked,
                dlg.ForceChangeOnFirstLogin,
                _currentUser,
                _station).ConfigureAwait(true);

            if (res.Success)
            {
                _lblStatus.Text = $"✓ User '{sel.Username}' updated successfully.";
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

    private async void OnResetPasswordClicked(object? sender, EventArgs e)
    {
        var sel = GetSelectedUser();
        if (sel == null)
        {
            XtraMessageBox.Show(this, "Please select a user to reset password.", "User Administration", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var promptForm = new XtraForm();
        DevExpressThemeHelper.ApplyFormStyle(promptForm, $"Reset Password: {sel.Username}", 420, 240);

        var lbl1 = new LabelControl { Text = "New Temporary Password:", Location = new Point(24, 20), Parent = promptForm };
        var txtPwd = new TextEdit { Location = new Point(24, 44), Width = 350, Parent = promptForm };
        txtPwd.Properties.UseSystemPasswordChar = true;

        var lbl2 = new LabelControl { Text = "Confirm Password:", Location = new Point(24, 80), Parent = promptForm };
        var txtConfirm = new TextEdit { Location = new Point(24, 104), Width = 350, Parent = promptForm };
        txtConfirm.Properties.UseSystemPasswordChar = true;

        var btnOk = new SimpleButton { Text = "Reset Password", Location = new Point(160, 150), Size = new Size(120, 32), Parent = promptForm, DialogResult = DialogResult.OK };
        var btnCan = new SimpleButton { Text = "Cancel", Location = new Point(290, 150), Size = new Size(84, 32), Parent = promptForm, DialogResult = DialogResult.Cancel };

        if (promptForm.ShowDialog(this) == DialogResult.OK)
        {
            string newPwd = txtPwd.Text;
            string conf = txtConfirm.Text;
            if (string.IsNullOrEmpty(newPwd))
            {
                XtraMessageBox.Show(this, "Password cannot be empty.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var res = await _userService.ResetPasswordAsync(sel.UserId, sel.Username, newPwd, conf, _currentUser, _station).ConfigureAwait(true);
            if (res.Success)
            {
                _lblStatus.Text = $"✓ Password for '{sel.Username}' reset successfully.";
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

    private async void OnToggleBlockClicked(object? sender, EventArgs e)
    {
        var sel = GetSelectedUser();
        if (sel == null)
        {
            XtraMessageBox.Show(this, "Please select a user to block/unblock.", "User Administration", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        bool newBlocked = !sel.IsBlocked;
        string action = newBlocked ? "block" : "unblock";
        if (XtraMessageBox.Show(this, $"Are you sure you want to {action} user '{sel.Username}'?", "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
        {
            var res = await _userService.ToggleBlockUserAsync(sel.UserId, sel.Username, newBlocked, _currentUser, _station).ConfigureAwait(true);
            if (res.Success)
            {
                _lblStatus.Text = $"✓ User '{sel.Username}' {(newBlocked ? "blocked" : "unblocked")} successfully.";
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

    private async void OnDeleteUserClicked(object? sender, EventArgs e)
    {
        var sel = GetSelectedUser();
        if (sel == null)
        {
            XtraMessageBox.Show(this, "Please select a user to delete.", "User Administration", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (XtraMessageBox.Show(this, $"Are you sure you want to delete user '{sel.Username}'?\nThis will logically remove the account per 21 CFR Part 11 records retention.", "Confirm Deletion", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
        {
            var res = await _userService.DeleteUserAsync(sel.UserId, sel.Username, _currentUser, _station).ConfigureAwait(true);
            if (res.Success)
            {
                _lblStatus.Text = $"✓ User '{sel.Username}' deleted.";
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

    public sealed class UserDisplayItem
    {
        public int UserId { get; set; }
        public string Username { get; set; } = "";
        public string DisplayName { get; set; } = "";
        public int GroupId { get; set; }
        public string GroupName { get; set; } = "";
        public bool IsActive { get; set; }
        public bool IsBlocked { get; set; }
        public bool IsNew { get; set; }
        public int FailedAttempts { get; set; }
        public string PasswordExpiryDate { get; set; } = "";
        public string CreatedAt { get; set; } = "";
        public string LastLoginAt { get; set; } = "";
    }
}

/// <summary>
/// Modal dialog for adding or editing a User Account using DevExpress controls.
/// </summary>
public sealed class DevExpressUserEditForm : XtraForm
{
    private readonly bool _isNew;
    private readonly IReadOnlyList<GroupPermission> _groups;

    private TextEdit _txtUsername = null!;
    private TextEdit _txtDisplayName = null!;
    private ComboBoxEdit _cmbGroup = null!;
    private TextEdit _txtPassword = null!;
    private CheckEdit _chkForceChange = null!;
    private CheckEdit _chkActive = null!;
    private CheckEdit _chkBlocked = null!;

    public string Username => _txtUsername.Text.Trim();
    public string DisplayName => _txtDisplayName.Text.Trim();
    public string Password => _txtPassword.Text;
    public int GroupId { get; private set; }
    public bool ForceChangeOnFirstLogin => _chkForceChange.Checked;
    public bool IsAccountActive => _chkActive.Checked;
    public bool IsBlocked => _chkBlocked.Checked;

    public DevExpressUserEditForm(
        IReadOnlyList<GroupPermission> groups,
        bool isNew,
        DevExpressUserManagementForm.UserDisplayItem? existing = null)
    {
        _groups = groups ?? new List<GroupPermission>();
        _isNew = isNew;

        DevExpressThemeHelper.ApplyFormStyle(this, isNew ? "Add New User" : $"Edit User: {existing?.Username}", 460, isNew ? 440 : 380);
        InitializeUi(existing);
    }

    private void InitializeUi(DevExpressUserManagementForm.UserDisplayItem? existing)
    {
        SuspendLayout();

        int curY = 20;
        int inputX = 150;
        int inputWidth = 260;

        // Username
        var lblUser = new LabelControl { Text = "Username:", Location = new Point(24, curY + 4), Parent = this };
        _txtUsername = new TextEdit
        {
            Text = existing?.Username ?? "",
            Location = new Point(inputX, curY),
            Width = inputWidth,
            Parent = this,
            ReadOnly = !_isNew
        };
        curY += 40;

        // Full / Display Name
        var lblName = new LabelControl { Text = "Display Name:", Location = new Point(24, curY + 4), Parent = this };
        _txtDisplayName = new TextEdit
        {
            Text = existing?.DisplayName ?? "",
            Location = new Point(inputX, curY),
            Width = inputWidth,
            Parent = this
        };
        curY += 40;

        // Group / Role
        var lblGrp = new LabelControl { Text = "Group / Role:", Location = new Point(24, curY + 4), Parent = this };
        _cmbGroup = new ComboBoxEdit
        {
            Location = new Point(inputX, curY),
            Width = inputWidth,
            Parent = this
        };
        _cmbGroup.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        foreach (var g in _groups)
        {
            _cmbGroup.Properties.Items.Add(g.GroupName);
        }
        if (existing != null)
        {
            _cmbGroup.SelectedItem = existing.GroupName;
        }
        else if (_cmbGroup.Properties.Items.Count > 0)
        {
            _cmbGroup.SelectedIndex = 0;
        }
        curY += 40;

        // Password (only for new users)
        if (_isNew)
        {
            var lblPwd = new LabelControl { Text = "Initial Password:", Location = new Point(24, curY + 4), Parent = this };
            _txtPassword = new TextEdit
            {
                Location = new Point(inputX, curY),
                Width = inputWidth,
                Parent = this
            };
            _txtPassword.Properties.UseSystemPasswordChar = true;
            curY += 40;
        }
        else
        {
            _txtPassword = new TextEdit { Visible = false, Parent = this };
        }

        // Checkboxes
        _chkForceChange = new CheckEdit
        {
            Text = "Require password change on next login",
            Location = new Point(inputX, curY),
            Width = inputWidth,
            Checked = _isNew || (existing?.IsNew ?? false),
            Parent = this
        };
        curY += 32;

        _chkActive = new CheckEdit
        {
            Text = "Account is Active",
            Location = new Point(inputX, curY),
            Width = inputWidth,
            Checked = existing?.IsActive ?? true,
            Parent = this
        };
        curY += 32;

        _chkBlocked = new CheckEdit
        {
            Text = "Account is Blocked",
            Location = new Point(inputX, curY),
            Width = inputWidth,
            Checked = existing?.IsBlocked ?? false,
            Parent = this
        };
        curY += 44;

        // Buttons
        var btnSave = new SimpleButton
        {
            Text = _isNew ? "Create User" : "Save Changes",
            Location = new Point(190, curY),
            Size = new Size(120, 34),
            Parent = this,
            Cursor = Cursors.Hand
        };
        btnSave.Appearance.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        btnSave.Click += (s, e) =>
        {
            if (string.IsNullOrWhiteSpace(_txtUsername.Text))
            {
                XtraMessageBox.Show(this, "Username is required.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (_isNew && string.IsNullOrEmpty(_txtPassword.Text))
            {
                XtraMessageBox.Show(this, "Initial password is required.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string grpName = _cmbGroup.SelectedItem?.ToString() ?? "";
            var matched = _groups.FirstOrDefault(g => g.GroupName == grpName);
            GroupId = matched?.GroupId ?? 1;

            DialogResult = DialogResult.OK;
            Close();
        };

        var btnCancel = new SimpleButton
        {
            Text = "Cancel",
            Location = new Point(325, curY),
            Size = new Size(85, 34),
            Parent = this,
            Cursor = Cursors.Hand,
            DialogResult = DialogResult.Cancel
        };

        ResumeLayout(false);
    }
}
