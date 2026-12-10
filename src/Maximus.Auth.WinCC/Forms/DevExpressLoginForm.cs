using System;
using System.Drawing;
using System.Windows.Forms;
using Maximus.Auth.Core.Models;
using Maximus.Auth.Infrastructure;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace Maximus.Auth.WinCC.Forms;

/// <summary>
/// Modern DevExpress dialog for WinCC SCADA Operator Authentication.
/// Clean industrial layout with zero redundant banner text, properly aligned controls.
/// </summary>
public sealed class DevExpressLoginForm : XtraForm
{
    private readonly IAuthenticationService _authService;
    private readonly string _defaultStation;
    private readonly int _autoCloseSeconds;

    private TextEdit _txtUsername = null!;
    private TextEdit _txtPassword = null!;
    private TextEdit _txtStation = null!;
    private LabelControl _lblStatus = null!;
    private LabelControl _lblCountdown = null!;
    private SimpleButton _btnLogin = null!;
    private SimpleButton _btnCancel = null!;
    private System.Windows.Forms.Timer? _autoCloseTimer;
    private int _remainingSeconds;

    public AuthenticationResult? AuthResult { get; private set; }

    public DevExpressLoginForm(
        IAuthenticationService authService,
        string defaultStation = "LOCAL",
        int autoCloseSeconds = 60)
    {
        _authService = authService ?? throw new ArgumentNullException(nameof(authService));
        _defaultStation = string.IsNullOrWhiteSpace(defaultStation) ? "LOCAL" : defaultStation;
        _autoCloseSeconds = autoCloseSeconds > 0 ? autoCloseSeconds : 60;
        _remainingSeconds = _autoCloseSeconds;

        DevExpressThemeHelper.ApplyFormStyle(this, "Operator Login — WinCC SCADA", 440, 360);
        InitializeUi();
        StartTimer();
    }

    private void InitializeUi()
    {
        SuspendLayout();

        var pnlMain = new PanelControl
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(24, 18, 24, 18)
        };
        Controls.Add(pnlMain);

        int curY = 16;
        int fieldWidth = 380;
        int fieldHeight = 32;

        // Top Header Row with Countdown
        _lblCountdown = new LabelControl
        {
            Text = $"Auto-close in {_remainingSeconds}s",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
            ForeColor = Color.FromArgb(148, 163, 184),
            Location = new Point(24, curY),
            Parent = pnlMain
        };
        curY += 26;

        // Operator Username
        var lblUser = new LabelControl
        {
            Text = "Operator Username",
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Location = new Point(24, curY),
            Parent = pnlMain
        };
        curY += 22;

        _txtUsername = new TextEdit
        {
            Location = new Point(24, curY),
            Size = new Size(fieldWidth, fieldHeight),
            Parent = pnlMain
        };
        _txtUsername.Properties.Appearance.Font = new Font("Segoe UI", 10f, FontStyle.Regular);
        curY += 40;

        // Password
        var lblPwd = new LabelControl
        {
            Text = "Password",
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Location = new Point(24, curY),
            Parent = pnlMain
        };
        curY += 22;

        _txtPassword = new TextEdit
        {
            Location = new Point(24, curY),
            Size = new Size(fieldWidth, fieldHeight),
            Parent = pnlMain
        };
        _txtPassword.Properties.UseSystemPasswordChar = true;
        _txtPassword.Properties.Appearance.Font = new Font("Segoe UI", 10f, FontStyle.Regular);
        _txtPassword.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter) OnLoginClicked(this, EventArgs.Empty);
        };
        curY += 40;

        // Station / IP Address
        var lblStation = new LabelControl
        {
            Text = "Station / IP Address",
            Font = new Font("Segoe UI", 9f, FontStyle.Regular),
            ForeColor = Color.FromArgb(148, 163, 184),
            Location = new Point(24, curY),
            Parent = pnlMain
        };
        curY += 20;

        _txtStation = new TextEdit
        {
            Text = _defaultStation,
            Location = new Point(24, curY),
            Size = new Size(fieldWidth, 28),
            Parent = pnlMain
        };
        _txtStation.Properties.Appearance.Font = new Font("Segoe UI", 9f, FontStyle.Regular);
        curY += 38;

        // Status Label
        _lblStatus = new LabelControl
        {
            Text = "",
            Location = new Point(24, curY),
            AutoSizeMode = LabelAutoSizeMode.None,
            Size = new Size(fieldWidth, 30),
            Parent = pnlMain
        };
        _lblStatus.Appearance.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
        _lblStatus.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        curY += 34;

        // Bottom Action Buttons
        _btnLogin = new SimpleButton
        {
            Text = "Login",
            Location = new Point(160, curY),
            Size = new Size(120, 36),
            Parent = pnlMain,
            Cursor = Cursors.Hand
        };
        _btnLogin.Appearance.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        _btnLogin.Click += OnLoginClicked;

        _btnCancel = new SimpleButton
        {
            Text = "Cancel",
            Location = new Point(290, curY),
            Size = new Size(114, 36),
            Parent = pnlMain,
            Cursor = Cursors.Hand
        };
        _btnCancel.Appearance.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
        _btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

        _txtUsername.EditValueChanged += (s, e) => ResetTimer();
        _txtPassword.EditValueChanged += (s, e) => ResetTimer();

        // Adjust form client size to fit content perfectly
        ClientSize = new Size(430, curY + 54);

        ResumeLayout(false);
    }

    private void StartTimer()
    {
        _autoCloseTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        _autoCloseTimer.Tick += (s, e) =>
        {
            _remainingSeconds--;
            if (_lblCountdown != null && !_lblCountdown.IsDisposed)
            {
                _lblCountdown.Text = $"Auto-close in {_remainingSeconds}s";
            }
            if (_remainingSeconds <= 0)
            {
                _autoCloseTimer.Stop();
                DialogResult = DialogResult.Cancel;
                Close();
            }
        };
        _autoCloseTimer.Start();
    }

    private void ResetTimer()
    {
        _remainingSeconds = _autoCloseSeconds;
        if (_lblCountdown != null && !_lblCountdown.IsDisposed)
        {
            _lblCountdown.Text = $"Auto-close in {_remainingSeconds}s";
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _autoCloseTimer?.Stop();
        _autoCloseTimer?.Dispose();
        base.OnFormClosed(e);
    }

    private async void OnLoginClicked(object? sender, EventArgs e)
    {
        string username = _txtUsername.Text.Trim();
        string password = _txtPassword.Text;
        string station = string.IsNullOrWhiteSpace(_txtStation.Text) ? _defaultStation : _txtStation.Text.Trim();

        if (string.IsNullOrEmpty(username))
        {
            _lblStatus.Text = "Please enter an operator username.";
            _lblStatus.ForeColor = Color.OrangeRed;
            return;
        }

        if (string.IsNullOrEmpty(password))
        {
            _lblStatus.Text = "Please enter a password.";
            _lblStatus.ForeColor = Color.OrangeRed;
            return;
        }

        _btnLogin.Enabled = false;
        _lblStatus.Text = "Authenticating operator...";
        _lblStatus.ForeColor = Color.White;

        try
        {
            var res = await _authService.AuthenticateAsync(username, password, station).ConfigureAwait(true);
            if (res.IsSuccess)
            {
                // Check if user requires password change (first login or expired)
                if (res.StatusCode == 2 || (res.User != null && (res.User.IsNew == 1 || res.User.IsNew == 3)))
                {
                    bool isFirst = res.User != null && (res.User.IsNew == 1 || res.User.IsNew == 3);
                    string title = isFirst ? "First Login - Password Change Required" : "Password Expired - Change Password";
                    string instruction = isFirst
                        ? "First login detected. You must change your temporary password to continue."
                        : "Your password has expired. Please set a new password to continue.";

                    using var changeForm = new DevExpressChangePasswordForm(_authService, username, title, instruction, station);
                    var changeResult = changeForm.ShowDialog(this);
                    if (changeResult != DialogResult.OK || !changeForm.PasswordChangedSuccessfully)
                    {
                        _lblStatus.Text = "Password change was canceled. Login aborted.";
                        _lblStatus.ForeColor = Color.OrangeRed;
                        _btnLogin.Enabled = true;
                        return;
                    }
                }

                AuthResult = res;
                _lblStatus.Text = "✓ Authentication successful.";
                _lblStatus.ForeColor = Color.LimeGreen;
                DialogResult = DialogResult.OK;
                Close();
            }
            else
            {
                _lblStatus.Text = !string.IsNullOrEmpty(res.Message) ? res.Message : "Invalid username or password.";
                _lblStatus.ForeColor = Color.OrangeRed;
                _btnLogin.Enabled = true;
            }
        }
        catch (Exception ex)
        {
            _lblStatus.Text = "Authentication error: " + ex.Message;
            _lblStatus.ForeColor = Color.OrangeRed;
            _btnLogin.Enabled = true;
        }
    }
}
