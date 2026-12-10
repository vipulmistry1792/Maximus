using System;
using System.Drawing;
using System.Windows.Forms;
using Maximus.Auth.Core.Models;
using Maximus.Auth.Infrastructure;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace Maximus.Auth.WinCC.Forms;

/// <summary>
/// Modern DevExpress Embedded Login UserControl for embedding directly inside
/// Siemens WinCC Graphics Designer (@Login.pdl) without WPF ElementHost.
/// </summary>
public sealed class DevExpressLoginPanel : XtraUserControl
{
    private readonly IAuthenticationService _authService;
    private readonly string _defaultStation;
    private readonly int _autoCloseSeconds;

    private TextEdit _txtUsername = null!;
    private TextEdit _txtPassword = null!;
    private LabelControl _lblStatus = null!;
    private LabelControl _lblCountdown = null!;
    private SimpleButton _btnLogin = null!;
    private SimpleButton _btnCancel = null!;
    private System.Windows.Forms.Timer? _autoCloseTimer;
    private int _remainingSeconds;

    public event Action<AuthenticationResult>? LoginSuccess;
    public event Action<UserAccount, string>? PasswordChangeRequired;
    public event Action? RequestClose;

    public DevExpressLoginPanel(
        IAuthenticationService authService,
        string defaultStation = "LOCAL",
        int autoCloseSeconds = 60)
    {
        _authService = authService ?? throw new ArgumentNullException(nameof(authService));
        _defaultStation = string.IsNullOrWhiteSpace(defaultStation) ? "LOCAL" : defaultStation;
        _autoCloseSeconds = autoCloseSeconds > 0 ? autoCloseSeconds : 60;
        _remainingSeconds = _autoCloseSeconds;

        DevExpressThemeHelper.InitializeTheme();
        InitializeUi();
        StartTimer();
    }

    private void InitializeUi()
    {
        SuspendLayout();
        Dock = DockStyle.Fill;
        BackColor = Color.FromArgb(15, 23, 42); // #0F172A

        var pnlCard = new PanelControl
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(20)
        };
        Controls.Add(pnlCard);

        int curY = 15;

        // Header Title
        var lblTitle = new LabelControl
        {
            Text = "SCADA USER AUTHENTICATION",
            Font = new Font("Segoe UI", 12f, FontStyle.Bold),
            Location = new Point(20, curY),
            Parent = pnlCard
        };

        _lblCountdown = new LabelControl
        {
            Text = $"{_remainingSeconds}s",
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Location = new Point(370, curY + 2),
            Parent = pnlCard
        };
        curY += 28;

        var lblSub = new LabelControl
        {
            Text = "FDA 21 CFR Part 11 Electronic Signature & Access Control",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
            Location = new Point(20, curY),
            Parent = pnlCard
        };
        curY += 38;

        // Username
        var lblUser = new LabelControl { Text = "Operator Username", Location = new Point(20, curY), Parent = pnlCard };
        lblUser.Font = new Font("Segoe UI", 9f, FontStyle.Regular);
        curY += 22;

        _txtUsername = new TextEdit
        {
            Location = new Point(20, curY),
            Width = 380,
            Height = 32,
            Parent = pnlCard
        };
        _txtUsername.Properties.Appearance.Font = new Font("Segoe UI", 10f, FontStyle.Regular);
        curY += 42;

        // Password
        var lblPwd = new LabelControl { Text = "Password", Location = new Point(20, curY), Parent = pnlCard };
        lblPwd.Font = new Font("Segoe UI", 9f, FontStyle.Regular);
        curY += 22;

        _txtPassword = new TextEdit
        {
            Location = new Point(20, curY),
            Width = 380,
            Height = 32,
            Parent = pnlCard
        };
        _txtPassword.Properties.UseSystemPasswordChar = true;
        _txtPassword.Properties.Appearance.Font = new Font("Segoe UI", 10f, FontStyle.Regular);
        _txtPassword.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter) OnLoginClicked(this, EventArgs.Empty);
        };
        curY += 46;

        // Action Buttons
        _btnLogin = new SimpleButton
        {
            Text = "Login",
            Location = new Point(20, curY),
            Size = new Size(185, 38),
            Parent = pnlCard,
            Cursor = Cursors.Hand
        };
        _btnLogin.Appearance.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
        _btnLogin.Click += OnLoginClicked;

        _btnCancel = new SimpleButton
        {
            Text = "Cancel",
            Location = new Point(215, curY),
            Size = new Size(185, 38),
            Parent = pnlCard,
            Cursor = Cursors.Hand
        };
        _btnCancel.Appearance.Font = new Font("Segoe UI", 10f, FontStyle.Regular);
        _btnCancel.Click += (s, e) => RequestClose?.Invoke();
        curY += 50;

        // Status Message
        _lblStatus = new LabelControl
        {
            Text = "",
            Location = new Point(20, curY),
            AutoSizeMode = LabelAutoSizeMode.None,
            Width = 380,
            Height = 44,
            Parent = pnlCard
        };
        _lblStatus.Appearance.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
        _lblStatus.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;

        _txtUsername.EditValueChanged += (s, e) => ResetTimer();
        _txtPassword.EditValueChanged += (s, e) => ResetTimer();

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
                _lblCountdown.Text = $"{_remainingSeconds}s";
            }
            if (_remainingSeconds <= 0)
            {
                _autoCloseTimer.Stop();
                RequestClose?.Invoke();
            }
        };
        _autoCloseTimer.Start();
    }

    private void ResetTimer()
    {
        _remainingSeconds = _autoCloseSeconds;
        if (_lblCountdown != null && !_lblCountdown.IsDisposed)
        {
            _lblCountdown.Text = $"{_remainingSeconds}s";
        }
    }

    public void StopTimer()
    {
        _autoCloseTimer?.Stop();
        _autoCloseTimer?.Dispose();
    }

    private async void OnLoginClicked(object? sender, EventArgs e)
    {
        string username = _txtUsername.Text.Trim();
        string password = _txtPassword.Text;

        if (string.IsNullOrEmpty(username))
        {
            _lblStatus.Text = "Please enter your operator username.";
            _lblStatus.ForeColor = Color.OrangeRed;
            return;
        }

        if (string.IsNullOrEmpty(password))
        {
            _lblStatus.Text = "Please enter your password.";
            _lblStatus.ForeColor = Color.OrangeRed;
            return;
        }

        _btnLogin.Enabled = false;
        _lblStatus.Text = "Authenticating operator...";
        _lblStatus.ForeColor = Color.White;

        try
        {
            var res = await _authService.AuthenticateAsync(username, password, _defaultStation).ConfigureAwait(true);
            if (res.IsSuccess)
            {
                StopTimer();
                if (res.StatusCode == 2 || (res.User != null && (res.User.IsNew == 1 || res.User.IsNew == 3)))
                {
                    PasswordChangeRequired?.Invoke(res.User!, !string.IsNullOrEmpty(res.Message) ? res.Message : "Password change required.");
                }
                else
                {
                    _lblStatus.Text = "✓ Authentication successful.";
                    _lblStatus.ForeColor = Color.LimeGreen;
                    LoginSuccess?.Invoke(res);
                }
            }
            else
            {
                _lblStatus.Text = !string.IsNullOrEmpty(res.Message) ? res.Message : "Invalid credentials.";
                _lblStatus.ForeColor = Color.OrangeRed;
                _btnLogin.Enabled = true;
            }
        }
        catch (Exception ex)
        {
            _lblStatus.Text = "Login error: " + ex.Message;
            _lblStatus.ForeColor = Color.OrangeRed;
            _btnLogin.Enabled = true;
        }
    }
}
