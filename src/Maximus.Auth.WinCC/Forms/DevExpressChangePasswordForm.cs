using System;
using System.Drawing;
using System.Windows.Forms;
using Maximus.Auth.Infrastructure;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace Maximus.Auth.WinCC.Forms;

/// <summary>
/// Modern DevExpress dialog for Password Change (First login, Expiry, or Manual change).
/// Uses DevExpress TextEdit and SimpleButton controls.
/// </summary>
public sealed class DevExpressChangePasswordForm : XtraForm
{
    private readonly IAuthenticationService _authService;
    private readonly string _username;
    private readonly string? _station;

    private TextEdit _txtUsername = null!;
    private TextEdit _txtCurrentPassword = null!;
    private TextEdit _txtNewPassword = null!;
    private TextEdit _txtConfirmPassword = null!;
    private LabelControl _lblStatus = null!;
    private SimpleButton _btnUpdate = null!;
    private SimpleButton _btnCancel = null!;

    public bool PasswordChangedSuccessfully { get; private set; }

    public DevExpressChangePasswordForm(
        IAuthenticationService authService,
        string username,
        string title = "Change Password — WinCC SCADA",
        string instruction = "Please enter your current password and choose a new secure password.",
        string? station = null)
    {
        _authService = authService ?? throw new ArgumentNullException(nameof(authService));
        _username = username ?? "";
        _station = station;

        DevExpressThemeHelper.ApplyFormStyle(this, title, 500, 480);
        InitializeUi(title, instruction);
    }

    private void InitializeUi(string title, string instruction)
    {
        SuspendLayout();

        // Header Panel
        var pnlHeader = new PanelControl
        {
            Dock = DockStyle.Top,
            Height = 65,
            BorderStyle = BorderStyles.NoBorder
        };
        var lblTitle = new LabelControl
        {
            Text = title.ToUpperInvariant(),
            Font = new Font("Segoe UI", 12f, FontStyle.Bold),
            Location = new Point(24, 12),
            Parent = pnlHeader
        };
        var lblSubtitle = new LabelControl
        {
            Text = instruction,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
            Location = new Point(24, 38),
            AutoSizeMode = LabelAutoSizeMode.None,
            Width = 450,
            Height = 22,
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

        _btnUpdate = new SimpleButton
        {
            Text = "Update Password",
            Size = new Size(150, 36),
            Location = new Point(210, 14),
            Parent = pnlFooter,
            Cursor = Cursors.Hand
        };
        _btnUpdate.Appearance.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        _btnUpdate.Click += OnUpdateClicked;

        _btnCancel = new SimpleButton
        {
            Text = "Cancel",
            Size = new Size(100, 36),
            Location = new Point(370, 14),
            Parent = pnlFooter,
            Cursor = Cursors.Hand
        };
        _btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

        Controls.Add(pnlFooter);

        // Body Panel
        var pnlBody = new PanelControl
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(24, 10, 24, 10)
        };
        Controls.Add(pnlBody);

        int curY = 15;
        int labelWidth = 140;
        int inputX = 170;
        int inputWidth = 280;

        // Username
        var lblUser = new LabelControl { Text = "Username:", Location = new Point(24, curY + 4), Parent = pnlBody };
        lblUser.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
        _txtUsername = new TextEdit
        {
            Text = _username,
            Location = new Point(inputX, curY),
            Width = inputWidth,
            Parent = pnlBody,
            ReadOnly = true
        };
        _txtUsername.Properties.Appearance.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        curY += 40;

        // Current Password
        var lblCurrent = new LabelControl { Text = "Current Password:", Location = new Point(24, curY + 4), Parent = pnlBody };
        lblCurrent.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
        _txtCurrentPassword = new TextEdit
        {
            Location = new Point(inputX, curY),
            Width = inputWidth,
            Parent = pnlBody
        };
        _txtCurrentPassword.Properties.UseSystemPasswordChar = true;
        _txtCurrentPassword.Properties.Appearance.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
        curY += 40;

        // New Password
        var lblNew = new LabelControl { Text = "New Password:", Location = new Point(24, curY + 4), Parent = pnlBody };
        lblNew.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
        _txtNewPassword = new TextEdit
        {
            Location = new Point(inputX, curY),
            Width = inputWidth,
            Parent = pnlBody
        };
        _txtNewPassword.Properties.UseSystemPasswordChar = true;
        _txtNewPassword.Properties.Appearance.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
        curY += 40;

        // Confirm Password
        var lblConfirm = new LabelControl { Text = "Confirm New Password:", Location = new Point(24, curY + 4), Parent = pnlBody };
        lblConfirm.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
        _txtConfirmPassword = new TextEdit
        {
            Location = new Point(inputX, curY),
            Width = inputWidth,
            Parent = pnlBody
        };
        _txtConfirmPassword.Properties.UseSystemPasswordChar = true;
        _txtConfirmPassword.Properties.Appearance.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
        curY += 48;

        // Status Label
        _lblStatus = new LabelControl
        {
            Text = "",
            Location = new Point(24, curY),
            AutoSizeMode = LabelAutoSizeMode.None,
            Width = 430,
            Height = 45,
            Parent = pnlBody
        };
        _lblStatus.Appearance.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
        _lblStatus.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;

        ResumeLayout(false);
    }

    private async void OnUpdateClicked(object? sender, EventArgs e)
    {
        string currentPwd = _txtCurrentPassword.Text;
        string newPwd = _txtNewPassword.Text;
        string confirmPwd = _txtConfirmPassword.Text;

        if (string.IsNullOrEmpty(currentPwd))
        {
            _lblStatus.Text = "Please enter your current password.";
            _lblStatus.ForeColor = Color.OrangeRed;
            return;
        }

        if (string.IsNullOrEmpty(newPwd))
        {
            _lblStatus.Text = "Please enter a new password.";
            _lblStatus.ForeColor = Color.OrangeRed;
            return;
        }

        if (newPwd != confirmPwd)
        {
            _lblStatus.Text = "New password and confirmation do not match.";
            _lblStatus.ForeColor = Color.OrangeRed;
            return;
        }

        _btnUpdate.Enabled = false;
        _lblStatus.Text = "Validating password against 21 CFR Part 11 policy...";
        _lblStatus.ForeColor = Color.White;

        try
        {
            var res = await _authService.ChangePasswordAsync(_username, currentPwd, newPwd, confirmPwd, _station).ConfigureAwait(true);
            if (res.IsValid)
            {
                PasswordChangedSuccessfully = true;
                _lblStatus.Text = "✓ Password successfully changed and audit logged.";
                _lblStatus.ForeColor = Color.LimeGreen;
                DialogResult = DialogResult.OK;
                Close();
            }
            else
            {
                _lblStatus.Text = string.Join("\n", res.Errors);
                _lblStatus.ForeColor = Color.OrangeRed;
                _btnUpdate.Enabled = true;
            }
        }
        catch (Exception ex)
        {
            _lblStatus.Text = "Error updating password: " + ex.Message;
            _lblStatus.ForeColor = Color.OrangeRed;
            _btnUpdate.Enabled = true;
        }
    }
}

