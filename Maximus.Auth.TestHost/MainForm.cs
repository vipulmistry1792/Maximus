using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Maximus.Auth.WinCC;

namespace Maximus.Auth.TestHost;

public class MainForm : Form
{
    private readonly CcsAuthControl _authControl;
    private readonly SplitContainer _split;
    private readonly TextBox _txtLog;
    private readonly TextBox _txtVbsUser;
    private readonly TextBox _txtVbsPass;
    private readonly TextBox _txtVbsNewPass;
    private readonly Label _lblTagUser;
    private readonly Label _lblTagDisplayName;
    private readonly Label _lblTagGroupId;
    private readonly Label _lblTagIsLogin;
    private readonly Label _lblTagError;

    public MainForm()
    {
        Text = "Siemens WinCC SCADA Authentication Control — Standalone Test Harness";
        Size = new Size(1366, 820);
        MinimumSize = new Size(1100, 700);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(15, 23, 42); // #0F172A Dark Slate
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);

        // Header Panel
        var pnlHeader = new Panel
        {
            Dock = DockStyle.Top,
            Height = 52,
            BackColor = Color.FromArgb(30, 41, 59), // #1E293B
            Padding = new Padding(16, 6, 16, 6)
        };

        var lblBadge = new Label
        {
            Text = "● WinCC Host Emulation Active (Local SQL Server)",
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            ForeColor = Color.FromArgb(52, 211, 153), // Emerald Green
            AutoSize = false,
            Dock = DockStyle.Right,
            Width = 320,
            TextAlign = ContentAlignment.MiddleRight,
            UseMnemonic = false
        };
        pnlHeader.Controls.Add(lblBadge);

        var lblTitle = new Label
        {
            Text = "WinCC SCADA Authentication & Password Control — Standalone Host",
            Font = new Font("Segoe UI Semibold", 12f, FontStyle.Bold),
            ForeColor = Color.FromArgb(56, 189, 248), // Sky Blue
            AutoSize = false,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false
        };
        pnlHeader.Controls.Add(lblTitle);
        Controls.Add(pnlHeader);

        // Main Container Splitter: Left = 460px (Embedded preview), Right = Rest (Harness)
        _split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Vertical,
            FixedPanel = FixedPanel.Panel1,
            SplitterWidth = 6,
            BackColor = Color.FromArgb(51, 65, 85) // #334155
        };
        Controls.Add(_split);
        _split.BringToFront();

        // =====================================================================
        // Left Panel: Host the embedded CcsAuthControl (exact WinCC @Login.pdl look)
        // =====================================================================
        var pnlLeftHeader = new Panel
        {
            Dock = DockStyle.Top,
            Height = 36,
            BackColor = Color.FromArgb(24, 33, 47),
            Padding = new Padding(12, 6, 12, 6)
        };
        var lblLeftTitle = new Label
        {
            Text = "Embedded WinCC Screen Object (@Login.pdl Preview)",
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(148, 163, 184),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false
        };
        pnlLeftHeader.Controls.Add(lblLeftTitle);

        var pnlLeftBody = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(15, 23, 42)
        };

        _authControl = new CcsAuthControl
        {
            Dock = DockStyle.Fill
        };
        _authControl.LoginCompleted += (s, e) =>
        {
            Log($"[Automatic Action] User successfully logged in: {_authControl.CurrentUser} ({_authControl.CurrentDisplayName})");
            RefreshTags();
        };
        _authControl.SessionExpired += (s, e) =>
        {
            Log("[Automatic Action] Inactivity timeout reached! Session automatically closed and tags reset.");
            RefreshTags();
        };
        _authControl.RequestClose += () =>
        {
            Log("[Automatic Action] RequestClose received from authentication control.");
            RefreshTags();
        };
        pnlLeftBody.Controls.Add(_authControl);

        _split.Panel1.Controls.Add(pnlLeftBody);
        _split.Panel1.Controls.Add(pnlLeftHeader);
        pnlLeftHeader.BringToFront();

        // =====================================================================
        // Right Panel: Interactive Test Controls & Tag Monitor (Responsive Layout)
        // =====================================================================
        var pnlRight = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = Color.FromArgb(15, 23, 42),
            Padding = new Padding(12, 8, 12, 8)
        };
        _split.Panel2.Controls.Add(pnlRight);

        // Panel holding the top 3 cards with fixed total height
        var pnlCardsTop = new Panel
        {
            Dock = DockStyle.Top,
            Height = 445,
            BackColor = Color.Transparent,
            Padding = new Padding(0)
        };
        pnlRight.Controls.Add(pnlCardsTop);

        // --- Card 1: Modern Modal WinCC Dialogs (Height ~140) ---
        var grpDialogs = new GroupBox
        {
            Text = "1. Modern Modal WinCC Dialogs",
            Dock = DockStyle.Top,
            Height = 135,
            ForeColor = Color.FromArgb(56, 189, 248),
            Font = new Font("Segoe UI Semibold", 9.5f, FontStyle.Bold),
            Padding = new Padding(8, 10, 8, 8)
        };
        pnlCardsTop.Controls.Add(grpDialogs);

        var tblDialogs = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 2,
            ColumnCount = 3
        };
        tblDialogs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
        tblDialogs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
        tblDialogs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.34f));
        tblDialogs.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
        tblDialogs.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));

        var btnShowLogin = CreateButton("Show Login Dialog", Color.FromArgb(14, 165, 233));
        btnShowLogin.Click += (s, e) =>
        {
            Log("Opening ShowLoginDialog()...");
            int code = _authControl.ShowLoginDialog();
            Log($"ShowLoginDialog() returned status code: {code} ({GetStatusCodeDescription(code)})");
            RefreshTags();
        };
        tblDialogs.Controls.Add(btnShowLogin, 0, 0);

        var btnShowChangePass = CreateButton("Show Change Password Dialog", Color.FromArgb(79, 70, 229));
        btnShowChangePass.Click += (s, e) =>
        {
            string targetUser = string.IsNullOrWhiteSpace(_authControl.CurrentUser) ? "Administrator" : _authControl.CurrentUser;
            Log($"Opening ShowChangePasswordDialog('{targetUser}')...");
            int res = _authControl.ShowChangePasswordDialog(targetUser);
            Log($"ShowChangePasswordDialog returned: {res} ({(res == 1 ? "Success" : "Cancelled/Failed")})");
            RefreshTags();
        };
        tblDialogs.Controls.Add(btnShowChangePass, 1, 0);

        var btnShowAudit = CreateButton("Audit Trail Viewer", Color.FromArgb(168, 85, 247));
        btnShowAudit.Click += (s, e) =>
        {
            Log("Opening ShowAuditLogDialog()...");
            _authControl.ShowAuditLogDialog();
            Log("AuditLogDialog closed.");
            RefreshTags();
        };
        tblDialogs.Controls.Add(btnShowAudit, 2, 0);

        var btnShowUserMgmt = CreateButton("User Administration (CRUD)", Color.FromArgb(16, 185, 129));
        btnShowUserMgmt.Click += (s, e) =>
        {
            Log("Opening ShowUserManagementDialog()...");
            _authControl.ShowUserManagementDialog();
            Log("UserManagementDialog closed.");
            RefreshTags();
        };
        tblDialogs.Controls.Add(btnShowUserMgmt, 0, 1);

        var btnShowGroupMgmt = CreateButton("Group Permissions (L1-L6)", Color.FromArgb(13, 148, 136));
        btnShowGroupMgmt.Click += (s, e) =>
        {
            Log("Opening ShowGroupManagementDialog()...");
            _authControl.ShowGroupManagementDialog();
            Log("GroupManagementDialog closed.");
            RefreshTags();
        };
        tblDialogs.Controls.Add(btnShowGroupMgmt, 1, 1);

        var btnShowSecSettings = CreateButton("Security Policies Settings", Color.FromArgb(245, 158, 11));
        btnShowSecSettings.Click += (s, e) =>
        {
            Log("Opening ShowSecuritySettingsDialog()...");
            _authControl.ShowSecuritySettingsDialog();
            Log("SecuritySettingsDialog closed.");
            RefreshTags();
        };
        tblDialogs.Controls.Add(btnShowSecSettings, 2, 1);

        grpDialogs.Controls.Add(tblDialogs);

        // --- Card 2: WinCC VBScript Headless API Simulation (Height ~170) ---
        var grpVbs = new GroupBox
        {
            Text = "2. WinCC VBScript Headless API Simulation (LOGIN_CHECK & Tags)",
            Dock = DockStyle.Top,
            Height = 170,
            ForeColor = Color.FromArgb(56, 189, 248),
            Font = new Font("Segoe UI Semibold", 9.5f, FontStyle.Bold),
            Padding = new Padding(8, 10, 8, 8)
        };
        pnlCardsTop.Controls.Add(grpVbs);
        grpVbs.BringToFront();

        // Row 1: Credentials inputs
        var tblVbsInputs = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 44,
            RowCount = 1,
            ColumnCount = 6,
            Padding = new Padding(4)
        };
        tblVbsInputs.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 85f));
        tblVbsInputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
        tblVbsInputs.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 85f));
        tblVbsInputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
        tblVbsInputs.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 85f));
        tblVbsInputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.34f));

        var lblUser = new Label { Text = "Username:", AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight, ForeColor = Color.FromArgb(203, 213, 225) };
        _txtVbsUser = new TextBox { Text = "Administrator", Dock = DockStyle.Fill, BackColor = Color.FromArgb(30, 41, 59), ForeColor = Color.White, Font = new Font("Segoe UI", 9.5f) };
        var lblPass = new Label { Text = "Password:", AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight, ForeColor = Color.FromArgb(203, 213, 225) };
        _txtVbsPass = new TextBox { Text = "Admin#123", Dock = DockStyle.Fill, PasswordChar = '*', BackColor = Color.FromArgb(30, 41, 59), ForeColor = Color.White, Font = new Font("Segoe UI", 9.5f) };
        var lblNewPass = new Label { Text = "New Pass:", AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight, ForeColor = Color.FromArgb(203, 213, 225) };
        _txtVbsNewPass = new TextBox { Text = "NewPassword#123", Dock = DockStyle.Fill, PasswordChar = '*', BackColor = Color.FromArgb(30, 41, 59), ForeColor = Color.White, Font = new Font("Segoe UI", 9.5f) };

        tblVbsInputs.Controls.Add(lblUser, 0, 0);
        tblVbsInputs.Controls.Add(_txtVbsUser, 1, 0);
        tblVbsInputs.Controls.Add(lblPass, 2, 0);
        tblVbsInputs.Controls.Add(_txtVbsPass, 3, 0);
        tblVbsInputs.Controls.Add(lblNewPass, 4, 0);
        tblVbsInputs.Controls.Add(_txtVbsNewPass, 5, 0);

        // Row 2: VBScript action buttons (4 buttons)
        var tblVbsButtons = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 44,
            RowCount = 1,
            ColumnCount = 4,
            Padding = new Padding(4)
        };
        tblVbsButtons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
        tblVbsButtons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
        tblVbsButtons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
        tblVbsButtons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));

        var btnVbsLogin = CreateButton("▶ LoginCheck()", Color.FromArgb(14, 165, 233));
        btnVbsLogin.Click += (s, e) =>
        {
            string u = _txtVbsUser.Text.Trim();
            string p = _txtVbsPass.Text;
            Log($"Calling VBScript method: objAuth.LoginCheck('{u}', '***')...");
            int code = _authControl.LoginCheck(u, p);
            Log($"-> Return Code: {code} ({GetStatusCodeDescription(code)})");
            if (!string.IsNullOrEmpty(_authControl.LastErrorMessage))
            {
                Log($"-> LastErrorMessage: {_authControl.LastErrorMessage}");
            }
            RefreshTags();
        };
        tblVbsButtons.Controls.Add(btnVbsLogin, 0, 0);

        var btnVbsChangePass = CreateButton("🔄 ChangePassword()", Color.FromArgb(79, 70, 229));
        btnVbsChangePass.Click += (s, e) =>
        {
            string u = _txtVbsUser.Text.Trim();
            string oldP = _txtVbsPass.Text;
            string newP = _txtVbsNewPass.Text;
            Log($"Calling VBScript method: objAuth.ChangePassword('{u}', '***', '***')...");
            int res = _authControl.ChangePassword(u, oldP, newP);
            Log($"-> ChangePassword result: {res} ({(res == 1 ? "Success" : "Failed")})");
            if (!string.IsNullOrEmpty(_authControl.LastErrorMessage))
            {
                Log($"-> LastErrorMessage: {_authControl.LastErrorMessage}");
            }
            RefreshTags();
        };
        tblVbsButtons.Controls.Add(btnVbsChangePass, 1, 0);

        var btnVbsSyncSec = CreateButton("⚡ SyncSecurityTags()", Color.FromArgb(16, 185, 129));
        btnVbsSyncSec.Click += (s, e) =>
        {
            Log("Calling VBScript method: objAuth.SyncSecurityTags()...");
            _authControl.SyncSecurityTags();
            Log("-> Successfully wrote back active Security Settings & Policy tags to WinCC HMIRuntime.Tags('Sec_*')!");
            RefreshTags();
        };
        tblVbsButtons.Controls.Add(btnVbsSyncSec, 2, 0);

        var btnVbsLogout = CreateButton("⏹ Logout()", Color.FromArgb(239, 68, 68));
        btnVbsLogout.Click += (s, e) =>
        {
            Log("Calling VBScript method: objAuth.Logout()...");
            _authControl.Logout();
            Log("Logged out.");
            RefreshTags();
        };
        tblVbsButtons.Controls.Add(btnVbsLogout, 3, 0);

        grpVbs.Controls.Add(tblVbsButtons);
        grpVbs.Controls.Add(tblVbsInputs);
        tblVbsInputs.BringToFront();

        // --- Card 3: Simulated WinCC Internal Tags & Session State (Height ~110) ---
        var grpTags = new GroupBox
        {
            Text = "3. Simulated WinCC Internal Tags & Session State",
            Dock = DockStyle.Top,
            Height = 110,
            ForeColor = Color.FromArgb(56, 189, 248),
            Font = new Font("Segoe UI Semibold", 9.5f, FontStyle.Bold),
            Padding = new Padding(8, 10, 8, 8)
        };
        pnlCardsTop.Controls.Add(grpTags);
        grpTags.BringToFront();

        var tblTags = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 2,
            ColumnCount = 3,
            Padding = new Padding(4)
        };
        tblTags.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32f));
        tblTags.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33f));
        tblTags.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35f));
        tblTags.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
        tblTags.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));

        _lblTagUser = CreateTagLabel("@CurrentUser: <none>");
        _lblTagIsLogin = CreateTagLabel("Is_Login: 0");
        _lblTagDisplayName = CreateTagLabel("DisplayName: <none>");
        _lblTagGroupId = CreateTagLabel("Group_Id: 0");
        _lblTagError = CreateTagLabel("LastErrorMessage: <none>");

        var btnRefreshTags = new Button
        {
            Text = "⟳ Refresh State",
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(51, 65, 85),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(4)
        };
        btnRefreshTags.FlatAppearance.BorderSize = 0;
        btnRefreshTags.Click += (s, e) => RefreshTags();

        tblTags.Controls.Add(_lblTagUser, 0, 0);
        tblTags.Controls.Add(_lblTagDisplayName, 1, 0);
        tblTags.Controls.Add(_lblTagError, 2, 0);
        tblTags.Controls.Add(_lblTagIsLogin, 0, 1);
        tblTags.Controls.Add(_lblTagGroupId, 1, 1);
        tblTags.Controls.Add(btnRefreshTags, 2, 1);

        grpTags.Controls.Add(tblTags);

        // --- Card 4: Activity Log Console (Dock = Fill, takes rest of height) ---
        var grpLog = new GroupBox
        {
            Text = "4. Activity & Diagnostics Log Console",
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(56, 189, 248),
            Font = new Font("Segoe UI Semibold", 9.5f, FontStyle.Bold),
            Padding = new Padding(10, 12, 10, 10)
        };
        pnlRight.Controls.Add(grpLog);
        grpLog.BringToFront();

        _txtLog = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            ReadOnly = true,
            BackColor = Color.FromArgb(10, 15, 29),
            ForeColor = Color.FromArgb(226, 232, 240),
            Font = new Font("Consolas", 9f)
        };
        grpLog.Controls.Add(_txtLog);

        Log("===============================================================================");
        Log("WinCC SCADA Authentication Test Host initialized successfully.");
        Log("Configuration loaded from Maximus.Auth.WinCC.ini.");
        Log("Ready to test Embedded Login, Dialogs, User Management, and VBScript Automation.");
        Log("===============================================================================");

        RefreshTags();
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        ApplySplitterDistance();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        ApplySplitterDistance();
    }

    private void ApplySplitterDistance()
    {
        try
        {
            int targetDist = 460;
            int totalWidth = _split.Width > 0 ? _split.Width : ClientSize.Width;
            if (totalWidth > 700)
            {
                _split.Panel1MinSize = 250;
                _split.Panel2MinSize = 350;
                int maxDist = totalWidth - _split.Panel2MinSize;
                if (targetDist >= _split.Panel1MinSize && targetDist <= maxDist)
                {
                    _split.SplitterDistance = targetDist;
                }
            }
        }
        catch { }
    }

    private static Button CreateButton(string text, Color backColor)
    {
        var btn = new Button
        {
            Text = text,
            Dock = DockStyle.Fill,
            BackColor = backColor,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(4)
        };
        btn.FlatAppearance.BorderSize = 0;
        return btn;
    }

    private static Label CreateTagLabel(string text)
    {
        return new Label
        {
            Text = text,
            Dock = DockStyle.Fill,
            Font = new Font("Consolas", 9.5f, FontStyle.Regular),
            ForeColor = Color.FromArgb(226, 232, 240),
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false
        };
    }

    private void RefreshTags()
    {
        _lblTagUser.Text = $"@CurrentUser: {(_authControl.IsLoggedIn ? _authControl.CurrentUser : "<none>")}";
        _lblTagDisplayName.Text = $"DisplayName: {(_authControl.IsLoggedIn ? _authControl.CurrentDisplayName : "<none>")}";
        _lblTagGroupId.Text = $"Group_Id: {_authControl.CurrentGroupId}";
        _lblTagIsLogin.Text = $"Is_Login: {(_authControl.IsLoggedIn ? 1 : 0)}";
        _lblTagError.Text = $"LastErrorMessage: {(string.IsNullOrEmpty(_authControl.LastErrorMessage) ? "<none>" : _authControl.LastErrorMessage)}";

        _lblTagIsLogin.ForeColor = _authControl.IsLoggedIn ? Color.FromArgb(52, 211, 153) : Color.FromArgb(248, 113, 113);
    }

    private void Log(string message)
    {
        string entry = $"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}";
        _txtLog.AppendText(entry);
    }

    private static string GetStatusCodeDescription(int code) => code switch
    {
        1 => "1: Authentication Success",
        2 => "2: Password Expired or Password Change Required",
        3 => "3: Account Blocked or Locked",
        4 => "4: Invalid Credentials or Inactive Account",
        _ => $"{code}: Unknown Status"
    };
}
