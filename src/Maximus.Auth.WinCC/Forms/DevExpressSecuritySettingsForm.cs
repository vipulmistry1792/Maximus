using System;
using System.Drawing;
using System.Windows.Forms;
using Maximus.Auth.Core.Models;
using Maximus.Auth.Infrastructure;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace Maximus.Auth.WinCC.Forms;

/// <summary>
/// Modern DevExpress dialog for 21 CFR Part 11 Security Policy Configuration.
/// Replaces legacy/WPF controls with pure DevExpress CheckEdit, SpinEdit, SimpleButton controls.
/// </summary>
public sealed class DevExpressSecuritySettingsForm : XtraForm
{
    private readonly ISecuritySettingsService _settingsService;
    private readonly string _currentUser;
    private readonly string? _station;

    // Controls
    private SpinEdit _spnMinLength = null!;
    private SpinEdit _spnMaxLength = null!;
    private CheckEdit _chkUppercase = null!;
    private SpinEdit _spnUppercase = null!;
    private CheckEdit _chkLowercase = null!;
    private SpinEdit _spnLowercase = null!;
    private CheckEdit _chkNumeric = null!;
    private SpinEdit _spnNumeric = null!;
    private CheckEdit _chkSymbols = null!;
    private SpinEdit _spnSymbols = null!;
    private SpinEdit _spnExpiryDays = null!;
    private SpinEdit _spnWarningDays = null!;

    private SpinEdit _spnFailedAttempts = null!;
    private SpinEdit _spnLockoutMinutes = null!;
    private SpinEdit _spnHistoryCount = null!;
    private SpinEdit _spnAutoLogout = null!;

    private LabelControl _lblStatus = null!;
    private SimpleButton _btnSave = null!;
    private SimpleButton _btnCancel = null!;

    public SecuritySettings? SavedSettings { get; private set; }

    public DevExpressSecuritySettingsForm(
        ISecuritySettingsService settingsService,
        string currentUser = "Administrator",
        string? station = null)
    {
        _settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));
        _currentUser = string.IsNullOrWhiteSpace(currentUser) ? "Administrator" : currentUser;
        _station = station;

        DevExpressThemeHelper.ApplyFormStyle(this, "Security Policy Configuration — WinCC SCADA", 860, 640);
        InitializeUi();
        LoadSettings();
    }

    private void InitializeUi()
    {
        SuspendLayout();

        // Header Panel
        var pnlHeader = new PanelControl
        {
            Dock = DockStyle.Top,
            Height = 60,
            BorderStyle = BorderStyles.NoBorder
        };
        var lblTitle = new LabelControl
        {
            Text = "SECURITY POLICY CONFIGURATION",
            Font = new Font("Segoe UI", 13f, FontStyle.Bold),
            Location = new Point(20, 10),
            Parent = pnlHeader
        };
        var lblSubtitle = new LabelControl
        {
            Text = "Configure FDA 21 CFR Part 11 password complexity, expiration, account lockout and session policies.",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
            Location = new Point(20, 36),
            Parent = pnlHeader
        };
        Controls.Add(pnlHeader);

        // Footer / Button Panel
        var pnlFooter = new PanelControl
        {
            Dock = DockStyle.Bottom,
            Height = 65,
            BorderStyle = BorderStyles.NoBorder
        };

        _lblStatus = new LabelControl
        {
            Text = "",
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Location = new Point(20, 22),
            Parent = pnlFooter,
            AutoSizeMode = LabelAutoSizeMode.None,
            Width = 480
        };

        _btnSave = new SimpleButton
        {
            Text = "Save Security Policy",
            Size = new Size(160, 36),
            Location = new Point(510, 14),
            Parent = pnlFooter,
            Cursor = Cursors.Hand
        };
        _btnSave.Appearance.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        _btnSave.Click += OnSaveClicked;

        _btnCancel = new SimpleButton
        {
            Text = "Cancel",
            Size = new Size(110, 36),
            Location = new Point(680, 14),
            Parent = pnlFooter,
            Cursor = Cursors.Hand
        };
        _btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

        Controls.Add(pnlFooter);

        // Body Content (Two Cards side-by-side)
        var pnlBody = new PanelControl
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(15, 0, 15, 0)
        };
        Controls.Add(pnlBody);

        // Left Card: Password Complexity & Expiry
        var grpComplexity = new GroupControl
        {
            Text = "Password Complexity & Expiry Policy",
            Location = new Point(15, 5),
            Size = new Size(405, 495),
            Parent = pnlBody
        };
        grpComplexity.AppearanceCaption.Font = new Font("Segoe UI", 10f, FontStyle.Bold);

        int leftX = 15;
        int curY = 32;

        // Min Length
        CreateLabel(grpComplexity, "Minimum Password Length:", leftX, curY);
        _spnMinLength = CreateSpinEdit(grpComplexity, 250, curY - 2, 80, 4, 128);
        curY += 34;

        // Max Length
        CreateLabel(grpComplexity, "Maximum Password Length (0 = unlimited):", leftX, curY);
        _spnMaxLength = CreateSpinEdit(grpComplexity, 250, curY - 2, 80, 0, 128);
        curY += 38;

        // Uppercase Requirement + Min Count
        _chkUppercase = CreateCheckEdit(grpComplexity, "Require uppercase letters (A-Z)", leftX, curY, 230);
        CreateLabel(grpComplexity, "Min:", 250, curY + 2);
        _spnUppercase = CreateSpinEdit(grpComplexity, 285, curY, 60, 1, 32);
        _chkUppercase.CheckedChanged += (s, e) =>
        {
            _spnUppercase.Enabled = _chkUppercase.Checked;
            if (_chkUppercase.Checked && _spnUppercase.Value < 1) _spnUppercase.Value = 1;
            else if (!_chkUppercase.Checked) _spnUppercase.Value = 0;
        };
        curY += 34;

        // Lowercase Requirement + Min Count
        _chkLowercase = CreateCheckEdit(grpComplexity, "Require lowercase letters (a-z)", leftX, curY, 230);
        CreateLabel(grpComplexity, "Min:", 250, curY + 2);
        _spnLowercase = CreateSpinEdit(grpComplexity, 285, curY, 60, 1, 32);
        _chkLowercase.CheckedChanged += (s, e) =>
        {
            _spnLowercase.Enabled = _chkLowercase.Checked;
            if (_chkLowercase.Checked && _spnLowercase.Value < 1) _spnLowercase.Value = 1;
            else if (!_chkLowercase.Checked) _spnLowercase.Value = 0;
        };
        curY += 34;

        // Numeric Requirement + Min Count
        _chkNumeric = CreateCheckEdit(grpComplexity, "Require numeric digits (0-9)", leftX, curY, 230);
        CreateLabel(grpComplexity, "Min:", 250, curY + 2);
        _spnNumeric = CreateSpinEdit(grpComplexity, 285, curY, 60, 1, 32);
        _chkNumeric.CheckedChanged += (s, e) =>
        {
            _spnNumeric.Enabled = _chkNumeric.Checked;
            if (_chkNumeric.Checked && _spnNumeric.Value < 1) _spnNumeric.Value = 1;
            else if (!_chkNumeric.Checked) _spnNumeric.Value = 0;
        };
        curY += 34;

        // Symbols Requirement + Min Count
        _chkSymbols = CreateCheckEdit(grpComplexity, "Require special symbols (!@#$...)", leftX, curY, 230);
        CreateLabel(grpComplexity, "Min:", 250, curY + 2);
        _spnSymbols = CreateSpinEdit(grpComplexity, 285, curY, 60, 1, 32);
        _chkSymbols.CheckedChanged += (s, e) =>
        {
            _spnSymbols.Enabled = _chkSymbols.Checked;
            if (_chkSymbols.Checked && _spnSymbols.Value < 1) _spnSymbols.Value = 1;
            else if (!_chkSymbols.Checked) _spnSymbols.Value = 0;
        };
        curY += 40;

        // Password Expiry Days
        CreateLabel(grpComplexity, "Password Expiry (Days, 0 = never expires):", leftX, curY);
        _spnExpiryDays = CreateSpinEdit(grpComplexity, 250, curY - 2, 80, 0, 3650);
        curY += 34;

        // Expiry Warning Window
        CreateLabel(grpComplexity, "Expiry Warning Window (Days before expiry):", leftX, curY);
        _spnWarningDays = CreateSpinEdit(grpComplexity, 250, curY - 2, 80, 0, 90);

        // Right Card: Account Lockout & SCADA Session
        var grpLockout = new GroupControl
        {
            Text = "Account Lockout & SCADA Session",
            Location = new Point(430, 5),
            Size = new Size(395, 495),
            Parent = pnlBody
        };
        grpLockout.AppearanceCaption.Font = new Font("Segoe UI", 10f, FontStyle.Bold);

        int rightX = 15;
        curY = 32;

        // Failed Login Attempts
        CreateLabel(grpLockout, "Failed Login Threshold (Attempts):", rightX, curY);
        _spnFailedAttempts = CreateSpinEdit(grpLockout, 250, curY - 2, 80, 1, 20);
        curY += 36;

        // Lockout Duration
        CreateLabel(grpLockout, "Lockout Duration (Minutes):", rightX, curY);
        _spnLockoutMinutes = CreateSpinEdit(grpLockout, 250, curY - 2, 80, 1, 1440);
        curY += 36;

        // Password History Count
        CreateLabel(grpLockout, "Password History (Prevent reuse of last N):", rightX, curY);
        _spnHistoryCount = CreateSpinEdit(grpLockout, 250, curY - 2, 80, 0, 24);
        curY += 36;

        // Auto Logout Minutes
        CreateLabel(grpLockout, "Automatic SCADA Inactivity Logout (Min):", rightX, curY);
        _spnAutoLogout = CreateSpinEdit(grpLockout, 250, curY - 2, 80, 1, 240);
        curY += 50;

        // 21 CFR Part 11 Notice
        var pnlNotice = new PanelControl
        {
            Location = new Point(rightX, curY),
            Size = new Size(360, 100),
            Parent = grpLockout
        };
        var lblNotice = new LabelControl
        {
            Text = "Compliance Notice:\n\nAll changes to security policy parameters are strictly tracked with operator credentials, timestamp, old and new values in the 21 CFR Part 11 audit log.",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
            Dock = DockStyle.Fill,
            Parent = pnlNotice
        };

        ResumeLayout(false);
    }

    private static LabelControl CreateLabel(Control parent, string text, int x, int y)
    {
        return new LabelControl
        {
            Text = text,
            Location = new Point(x, y),
            Parent = parent,
            Font = new Font("Segoe UI", 9f, FontStyle.Regular)
        };
    }

    private static SpinEdit CreateSpinEdit(Control parent, int x, int y, int width, int min, int max)
    {
        var spin = new SpinEdit
        {
            Location = new Point(x, y),
            Width = width,
            Parent = parent
        };
        spin.Properties.MinValue = min;
        spin.Properties.MaxValue = max;
        spin.Properties.IsFloatValue = false;
        spin.Properties.TextEditStyle = TextEditStyles.Standard;
        return spin;
    }

    private static CheckEdit CreateCheckEdit(Control parent, string text, int x, int y, int width)
    {
        var chk = new CheckEdit
        {
            Text = text,
            Location = new Point(x, y),
            Width = width,
            Parent = parent
        };
        chk.Properties.Appearance.Font = new Font("Segoe UI", 9f, FontStyle.Regular);
        return chk;
    }

    private async void LoadSettings()
    {
        try
        {
            var s = await _settingsService.GetSettingsAsync().ConfigureAwait(true);
            _spnMinLength.Value = s.MinPasswordLength;
            _spnMaxLength.Value = s.MaxPasswordLength;

            _chkUppercase.Checked = s.RequireUppercase;
            _spnUppercase.Value = s.MinUppercaseChars > 0 ? s.MinUppercaseChars : 1;
            _spnUppercase.Enabled = s.RequireUppercase;

            _chkLowercase.Checked = s.RequireLowercase;
            _spnLowercase.Value = s.MinLowercaseChars > 0 ? s.MinLowercaseChars : 1;
            _spnLowercase.Enabled = s.RequireLowercase;

            _chkNumeric.Checked = s.MinNumericChars > 0;
            _spnNumeric.Value = s.MinNumericChars > 0 ? s.MinNumericChars : 1;
            _spnNumeric.Enabled = _chkNumeric.Checked;

            _chkSymbols.Checked = s.MinSymbolChars > 0;
            _spnSymbols.Value = s.MinSymbolChars > 0 ? s.MinSymbolChars : 1;
            _spnSymbols.Enabled = _chkSymbols.Checked;

            _spnExpiryDays.Value = s.PasswordExpiryDays;
            _spnWarningDays.Value = s.ExpiryNotificationDays;

            _spnFailedAttempts.Value = s.FailedLoginAttempts;
            _spnLockoutMinutes.Value = s.LockoutDurationMinutes;
            _spnHistoryCount.Value = s.PasswordHistoryCount;
            _spnAutoLogout.Value = s.AutoLogoutMinutes;
        }
        catch (Exception ex)
        {
            _lblStatus.Text = "Error loading settings: " + ex.Message;
            _lblStatus.ForeColor = Color.Red;
        }
    }

    private async void OnSaveClicked(object? sender, EventArgs e)
    {
        _btnSave.Enabled = false;
        _lblStatus.Text = "Saving configuration...";
        _lblStatus.ForeColor = Color.White;

        try
        {
            var settings = new SecuritySettings
            {
                MinPasswordLength = (int)_spnMinLength.Value,
                MaxPasswordLength = (int)_spnMaxLength.Value,
                RequireUppercase = _chkUppercase.Checked,
                MinUppercaseChars = _chkUppercase.Checked ? (int)_spnUppercase.Value : 0,
                RequireLowercase = _chkLowercase.Checked,
                MinLowercaseChars = _chkLowercase.Checked ? (int)_spnLowercase.Value : 0,
                MinNumericChars = _chkNumeric.Checked ? (int)_spnNumeric.Value : 0,
                MinSymbolChars = _chkSymbols.Checked ? (int)_spnSymbols.Value : 0,
                MinAlphaChars = (_chkUppercase.Checked ? 1 : 0) + (_chkLowercase.Checked ? 1 : 0),
                PasswordExpiryDays = (int)_spnExpiryDays.Value,
                ExpiryNotificationDays = (int)_spnWarningDays.Value,
                FailedLoginAttempts = (int)_spnFailedAttempts.Value,
                LockoutDurationMinutes = (int)_spnLockoutMinutes.Value,
                PasswordHistoryCount = (int)_spnHistoryCount.Value,
                AutoLogoutMinutes = (int)_spnAutoLogout.Value,
                LastUpdated = DateTime.Now
            };

            var res = await _settingsService.SaveSettingsAsync(settings, _currentUser, _station).ConfigureAwait(true);
            if (res.Success)
            {
                SavedSettings = settings;
                _lblStatus.Text = "✓ Security policy saved and audit logged successfully.";
                _lblStatus.ForeColor = Color.LimeGreen;
                DialogResult = DialogResult.OK;
                Close();
            }
            else
            {
                _lblStatus.Text = res.Message;
                _lblStatus.ForeColor = Color.Red;
                _btnSave.Enabled = true;
            }
        }
        catch (Exception ex)
        {
            _lblStatus.Text = "Save failed: " + ex.Message;
            _lblStatus.ForeColor = Color.Red;
            _btnSave.Enabled = true;
        }
    }
}

