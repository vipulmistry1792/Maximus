using System;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Forms.Integration;
using Maximus.Auth.Core.Models;
using Maximus.Auth.Core.Services;
using Maximus.Auth.Infrastructure;
using Maximus.Auth.WinCC.Configuration;
using Maximus.Auth.WinCC.Forms;
using Maximus.Auth.Wpf.ViewModels;
using Maximus.Auth.Wpf.Views;

namespace Maximus.Auth.WinCC;

[ComVisible(true)]
[Guid("43435341-0001-0001-0001-417574684374")]
[ProgId("CCS.Auth.WinCC.CcsAuthControl")]
[ClassInterface(ClassInterfaceType.AutoDual)]
[ToolboxItem(true)]
[Description("CCS User Authentication & Password Management Control for Siemens WinCC SCADA")]
public class CcsAuthControl : UserControl
{
    private Control? _activeEmbeddedPanel;
    private AuthConfig _config = new();
    private string _configPath = string.Empty;

    // Services
    private IAuthRepository? _repository;
    private IPasswordHasher? _hasher;
    private IPasswordPolicyValidator? _policyValidator;
    private IPasswordExpiryService? _expiryService;
    private IAccountLockoutService? _lockoutService;
    private IAuthenticationService? _authService;
    private IUserManagementService? _userService;
    private ISecuritySettingsService? _settingsService;
    private IAuditLoggerService? _auditService;

    // Active Session State
    private string _currentUser = string.Empty;
    private string _currentDisplayName = string.Empty;
    private int _currentGroupId = 0;
    private bool _isLoggedIn = false;
    private string _lastErrorMessage = string.Empty;

    // Events
    [Category("WinCC Events")]
    [Description("Fires when the authentication dialog or view requests closing.")]
    public event Action? RequestClose;

    [Category("WinCC Events")]
    [Description("Fires when a user successfully authenticates.")]
    public event EventHandler? LoginCompleted;

    [Category("WinCC Events")]
    [Description("Fires when an active session expires due to inactivity timeout.")]
    public event EventHandler? SessionExpired;

    // Session Inactivity Monitoring
    private System.Windows.Forms.Timer? _sessionInactivityTimer;
    private DateTime _lastActivity = DateTime.Now;
    private int _sessionTimeoutMinutes = 15;

    private static void EnsureWpfApplication()
    {
        try
        {
            if (System.Windows.Application.Current == null)
            {
                new System.Windows.Application
                {
                    ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown
                };
            }
            else
            {
                System.Windows.Application.Current.ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown;
            }
        }
        catch { }
    }

    public CcsAuthControl()
    {
        InitializeComponent();
        DevExpressThemeHelper.InitializeTheme();

        if (!DesignMode)
        {
            InitializeServices();
            ShowEmbeddedLogin();
        }
    }

    private void InitializeComponent()
    {
        SuspendLayout();
        AutoScaleDimensions = new SizeF(6F, 13F);
        AutoScaleMode = AutoScaleMode.Font;
        BackColor = Color.FromArgb(15, 23, 42);
        Name = "CcsAuthControl";
        Size = new Size(440, 520);
        ResumeLayout(false);
    }

    // ------------------------------------------------------------------------
    // COM / WinCC Properties
    // ------------------------------------------------------------------------

    [Category("WinCC Authentication")]
    [Description("Gets the currently authenticated WinCC operator username.")]
    public string CurrentUser => _currentUser;

    [Category("WinCC Authentication")]
    [Description("Gets the currently authenticated operator display name.")]
    public string CurrentDisplayName => _currentDisplayName;

    [Category("WinCC Authentication")]
    [Description("Gets the user group permission ID of the currently logged in operator.")]
    public int CurrentGroupId => _currentGroupId;

    [Category("WinCC Authentication")]
    [Description("Indicates whether an operator session is currently active.")]
    public bool IsLoggedIn => _isLoggedIn;

    [Category("WinCC Authentication")]
    [Description("Gets the automatic inactivity timeout in minutes.")]
    public int AutoLogoutMinutes => _config.WinCC.AutoLogoutMinutes;

    [Category("WinCC Authentication")]
    [Description("Gets the last error message encountered during authentication or password operations.")]
    public string LastErrorMessage => _lastErrorMessage;

    [Category("WinCC Configuration")]
    [Description("Gets or sets the custom path to Maximus.Auth.WinCC.ini.")]
    public string ConfigPath
    {
        get => _configPath;
        set
        {
            _configPath = value;
            InitializeServices();
        }
    }

    // ------------------------------------------------------------------------
    // Initialization & Service Wiring
    // ------------------------------------------------------------------------

    private void InitializeServices()
    {
        try
        {
            _configPath = AuthIniConfigReader.ResolveConfigPath(_configPath);
            _config = AuthIniConfigReader.Load(_configPath);

            var connStr = _config.Database.ConnectionString;
            var auditTrailRepo = new WinCcAuditTrailRepository(_config.AuditDatabase);
            _repository = new SqlAuthRepository(connStr, auditTrailRepo);
            bool useCapicom = !string.Equals(_config.Security.HashAlgorithm, "PBKDF2", StringComparison.OrdinalIgnoreCase);
            _hasher = new PasswordHasher(useCapicom);
            _policyValidator = new PasswordPolicyValidator();
            _expiryService = new PasswordExpiryService();
            _lockoutService = new AccountLockoutService();

            _authService = new AuthenticationService(
                _repository,
                _hasher,
                _policyValidator,
                _expiryService,
                _lockoutService);

            _userService = new UserManagementService(_repository, _hasher, _policyValidator);
            _settingsService = new SecuritySettingsService(_repository);
            _auditService = new AuditLoggerService(_repository);

            // Synchronize active database security policy directly to WinCC tags on startup
            Task.Run(async () =>
            {
                try
                {
                    var s = await _settingsService.GetSettingsAsync();
                    SyncWinCcSecurityTags(s);
                }
                catch { }
            });
        }
        catch (Exception ex)
        {
            _lastErrorMessage = $"Init failed: {ex.Message}";
        }
    }

    private void ShowEmbeddedLogin()
    {
        if (_activeEmbeddedPanel != null)
        {
            Controls.Remove(_activeEmbeddedPanel);
            _activeEmbeddedPanel.Dispose();
            _activeEmbeddedPanel = null;
        }

        if (_authService == null) return;

        int autoCloseSecs = _config.WinCC.LoginDialogAutoCloseSeconds > 0 ? _config.WinCC.LoginDialogAutoCloseSeconds : 60;
        var loginPanel = new DevExpressLoginPanel(_authService, _config.WinCC.Station, autoCloseSecs);
        loginPanel.LoginSuccess += OnSessionLoginSuccess;
        loginPanel.PasswordChangeRequired += OnSessionPasswordChangeRequired;
        loginPanel.RequestClose += () => RequestClose?.Invoke();

        _activeEmbeddedPanel = loginPanel;
        Controls.Add(loginPanel);
        loginPanel.BringToFront();
    }

    private void ShowActiveSession(UserAccount user)
    {
        try
        {
            if (_activeEmbeddedPanel != null)
            {
                Controls.Remove(_activeEmbeddedPanel);
                _activeEmbeddedPanel.Dispose();
                _activeEmbeddedPanel = null;
            }

            var sessionPanel = new DevExpressActiveSessionPanel();
            sessionPanel.SetSession(user.Username, user.DisplayName, user.GroupName, DateTime.Now);
            sessionPanel.LogoutRequested += () => Logout();
            sessionPanel.ChangePasswordRequested += () => ShowChangePasswordDialog(_currentUser);
            sessionPanel.UserManagementRequested += () => ShowUserManagementDialog();
            sessionPanel.GroupManagementRequested += () => ShowGroupManagementDialog();
            sessionPanel.SecuritySettingsRequested += () => ShowSecuritySettingsDialog();
            sessionPanel.AuditLogRequested += () => ShowAuditLogDialog();

            _activeEmbeddedPanel = sessionPanel;
            Controls.Add(sessionPanel);
            sessionPanel.BringToFront();
        }
        catch { }
    }

    private void OnSessionLoginSuccess(AuthenticationResult result)
    {
        if (result.User == null) return;

        _currentUser = result.User.Username;
        _currentDisplayName = result.User.DisplayName;
        _currentGroupId = result.User.GroupId;
        _isLoggedIn = true;
        _lastActivity = DateTime.Now;

        SyncWinCcTagsOnLogin();

        // 1. If configured, automatically hide/close the WinCC picture window / screen item
        if (_config.WinCC.AutoCloseOnLogin)
        {
            try
            {
                Type? rtType = Type.GetTypeFromProgID("CCHMIRuntime.HMIRuntime");
                if (rtType != null)
                {
                    object? hmiRuntime = Activator.CreateInstance(rtType);
                    if (hmiRuntime != null)
                    {
                        object? screens = rtType.InvokeMember("Screens", System.Reflection.BindingFlags.GetProperty, null, hmiRuntime, new object[] { _config.WinCC.LoginScreenName });
                        if (screens != null)
                        {
                            object? screenItems = screens.GetType().InvokeMember("ScreenItems", System.Reflection.BindingFlags.GetProperty, null, screens, new object[] { _config.WinCC.LoginScreenItemName });
                            if (screenItems != null)
                            {
                                screenItems.GetType().InvokeMember("Visible", System.Reflection.BindingFlags.SetProperty, null, screenItems, new object[] { false });
                            }
                        }
                    }
                }
            }
            catch { }
        }

        // 2. Display the Active Session View in the embedded preview
        ShowActiveSession(result.User);

        // 3. Fire events to host container
        LoginCompleted?.Invoke(this, EventArgs.Empty);

        // 4. Start background session inactivity timer
        StartSessionInactivityTimer();
    }

    /// <summary>
    /// Records user interaction/activity to reset the inactivity timeout counter.
    /// </summary>
    public void RecordActivity()
    {
        _lastActivity = DateTime.Now;
    }

    private void StartSessionInactivityTimer()
    {
        StopSessionInactivityTimer();
        _lastActivity = DateTime.Now;
        _sessionTimeoutMinutes = _config.WinCC.AutoLogoutMinutes > 0 ? _config.WinCC.AutoLogoutMinutes : 15;

        if (_currentGroupId > 0 && _repository != null)
        {
            Task.Run(async () =>
            {
                try
                {
                    var groups = await _repository.GetGroupPermissionsAsync();
                    var grp = groups.FirstOrDefault(g => g.GroupId == _currentGroupId);
                    if (grp != null && grp.LoginTimeout > 0)
                    {
                        _sessionTimeoutMinutes = grp.LoginTimeout;
                    }
                }
                catch { }
            });
        }

        _sessionInactivityTimer = new System.Windows.Forms.Timer
        {
            Interval = 1000
        };
        _sessionInactivityTimer.Tick += SessionInactivityTimer_Tick;
        _sessionInactivityTimer.Start();
    }

    private void StopSessionInactivityTimer()
    {
        if (_sessionInactivityTimer != null)
        {
            _sessionInactivityTimer.Stop();
            _sessionInactivityTimer.Tick -= SessionInactivityTimer_Tick;
            _sessionInactivityTimer.Dispose();
            _sessionInactivityTimer = null;
        }
    }

    private void SessionInactivityTimer_Tick(object? sender, EventArgs e)
    {
        if (!_isLoggedIn)
        {
            StopSessionInactivityTimer();
            return;
        }

        if ((DateTime.Now - _lastActivity).TotalMinutes >= _sessionTimeoutMinutes)
        {
            StopSessionInactivityTimer();
            ForceLogout($"Inactivity timeout after {_sessionTimeoutMinutes} minutes");
        }
    }

    /// <summary>
    /// Forcibly logs out user (e.g. on inactivity timeout or admin action), writes audit, and resets tags.
    /// </summary>
    public void ForceLogout(string reason)
    {
        StopSessionInactivityTimer();
        if (_isLoggedIn && _repository != null)
        {
            _ = _repository.LogAuditAsync(
                _currentUser,
                "AUTO_LOGOUT",
                $"User {_currentUser} automatically logged out. Reason: {reason}",
                null, null, reason, "SUCCESS", "WinCC SCADA", _config.WinCC.Station);
        }

        _currentUser = string.Empty;
        _currentDisplayName = string.Empty;
        _currentGroupId = 0;
        _isLoggedIn = false;

        SyncWinCcTagsOnLogout();
        ShowEmbeddedLogin();
        SessionExpired?.Invoke(this, EventArgs.Empty);
    }

    private void OnSessionPasswordChangeRequired(UserAccount user, string reason)
    {
        bool isFirstLogin = user.IsNew == 1 || user.IsNew == 3;
        bool isExpired = reason != null && reason.IndexOf("expire", StringComparison.OrdinalIgnoreCase) >= 0;

        string title = isFirstLogin ? "FIRST LOGIN - CHANGE PASSWORD" : (isExpired ? "PASSWORD EXPIRED - CHANGE PASSWORD" : "CHANGE PASSWORD");
        string instruction = isFirstLogin
            ? "First login detected. You must change your temporary password to continue."
            : (isExpired ? "Your password has expired. Please create a new password to continue." : "Please choose a strong password adhering to security policy.");

        int changeResult = ShowChangePasswordDialog(user.Username, title, instruction);
        if (changeResult == 1)
        {
            // Successfully changed password! Proceed with session login
            _currentUser = user.Username;
            _currentDisplayName = user.DisplayName;
            _currentGroupId = user.GroupId;
            _isLoggedIn = true;
            _lastActivity = DateTime.Now;

            _ = Task.Run(async () =>
            {
                try
                {
                    if (_repository != null)
                    {
                        await _repository.RecordLoginSuccessAsync(user.UserId, _config.WinCC.Station, user.Username).ConfigureAwait(false);
                    }
                }
                catch { }
            });

            SyncWinCcTagsOnLogin();
            ShowActiveSession(user);
            LoginCompleted?.Invoke(this, EventArgs.Empty);
            StartSessionInactivityTimer();
        }
        else
        {
            // Cancelled or closed without changing password: restore embedded login view
            ShowEmbeddedLogin();
        }
    }

    // ------------------------------------------------------------------------
    // COM / VBScript Callable Methods
    // ------------------------------------------------------------------------

    /// <summary>
    /// Authenticates credentials for WinCC VBScript callers.
    /// Returns:
    /// 1 = Successful login
    /// 2 = Password expired or change required
    /// 3 = Account blocked or locked
    /// 4 = Invalid credentials or inactive
    /// </summary>
    public int LoginCheck(string username, string password)
    {
        if (_authService == null) InitializeServices();
        if (_authService == null) return 4;

        try
        {
            var task = Task.Run(() => _authService.AuthenticateAsync(username, password, _config.WinCC.Station));
            var result = task.GetAwaiter().GetResult();

            if (result.StatusCode == 1 && result.User != null)
            {
                _currentUser = result.User.Username;
                _currentDisplayName = result.User.DisplayName;
                _currentGroupId = result.User.GroupId;
                _isLoggedIn = true;
                _lastActivity = DateTime.Now;
                SyncWinCcTagsOnLogin();
                StartSessionInactivityTimer();
            }
            else if (result.StatusCode == 2 && result.User != null)
            {
                // First login or password expired: automatically display change password modal
                bool isFirst = result.User.IsNew == 1 || result.User.IsNew == 3;
                string title = isFirst ? "FIRST LOGIN - CHANGE PASSWORD" : "PASSWORD EXPIRED - CHANGE PASSWORD";
                string instruction = isFirst
                    ? "First login detected. You must change your temporary password to continue."
                    : "Your password has expired. Please set a new password to continue.";

                int changeRes = ShowChangePasswordDialog(result.User.Username, title, instruction);
                if (changeRes == 1)
                {
                    _currentUser = result.User.Username;
                    _currentDisplayName = result.User.DisplayName;
                    _currentGroupId = result.User.GroupId;
                    _isLoggedIn = true;
                    _lastActivity = DateTime.Now;

                    _ = Task.Run(async () =>
                    {
                        try
                        {
                            if (_repository != null)
                            {
                                await _repository.RecordLoginSuccessAsync(result.User.UserId, _config.WinCC.Station, result.User.Username).ConfigureAwait(false);
                            }
                        }
                        catch { }
                    });

                    SyncWinCcTagsOnLogin();
                    StartSessionInactivityTimer();
                    return 1; // Successfully logged in after password change
                }
                return 2;
            }

            return result.StatusCode;
        }
        catch (Exception ex)
        {
            _lastErrorMessage = ex.Message;
            return 4;
        }
    }

    /// <summary>
    /// Changes password for WinCC VBScript callers. Returns 1 on success, 0 on failure.
    /// </summary>
    public int ChangePassword(string username, string currentPassword, string newPassword)
    {
        if (_authService == null) InitializeServices();
        if (_authService == null) return 0;

        try
        {
            var task = Task.Run(() => _authService.ChangePasswordAsync(
                username, currentPassword, newPassword, newPassword, _config.WinCC.Station));
            var result = task.GetAwaiter().GetResult();
            return result.IsValid ? 1 : 0;
        }
        catch (Exception ex)
        {
            _lastErrorMessage = ex.Message;
            return 0;
        }
    }

    /// <summary>
    /// Computes uppercase hash identically to WinCC CAPICOM.HashedData (Algorithm=1).
    /// Can be called directly from WinCC VBScript as a 100% compatible drop-in replacement for CAPICOM.
    /// </summary>
    [Category("WinCC Cryptography")]
    [Description("Computes hash identically to CAPICOM.HashedData (Algorithm=1).")]
    public string GetSHA1Hash(string plainText)
    {
        return PasswordHasher.ComputeCapicomHash(plainText, 1);
    }

    /// <summary>
    /// Displays modern modal WPF login window over WinCC.
    /// Returns authentication status code (1, 2, 3, 4).
    /// </summary>
    /// <summary>
    /// Displays modern modal DevExpress user authentication dialog.
    /// Returns authentication status code (1, 2, 3, 4).
    /// </summary>
    public int ShowLoginDialog()
    {
        if (_authService == null) InitializeServices();
        if (_authService == null) return 4;

        int autoCloseSecs = _config.WinCC.LoginDialogAutoCloseSeconds > 0 ? _config.WinCC.LoginDialogAutoCloseSeconds : 60;
        using var form = new DevExpressLoginForm(_authService, _config.WinCC.Station, autoCloseSecs);
        var dlgResult = form.ShowDialog();

        if (dlgResult == DialogResult.OK && form.AuthResult != null)
        {
            var res = form.AuthResult;
            OnSessionLoginSuccess(res);
            LoginCompleted?.Invoke(this, EventArgs.Empty);
            return res.StatusCode;
        }

        return 4;
    }

    /// <summary>
    /// Displays modern modal DevExpress password change dialog.
    /// </summary>
    public int ShowChangePasswordDialog(string username, string? customTitle = null, string? customInstruction = null)
    {
        if (_authService == null) InitializeServices();
        if (_authService == null) return 0;

        using var form = new DevExpressChangePasswordForm(
            _authService,
            username,
            customTitle ?? "Change Password — WinCC SCADA",
            customInstruction ?? "Please enter your current password and choose a new secure password.",
            _config.WinCC.Station);

        var dlgResult = form.ShowDialog();
        return (dlgResult == DialogResult.OK && form.PasswordChangedSuccessfully) ? 1 : 0;
    }

    /// <summary>
    /// Displays modern modal DevExpress user administration dialog.
    /// </summary>
    public void ShowUserManagementDialog()
    {
        if (_userService == null) InitializeServices();
        if (_userService == null) return;

        using var form = new DevExpressUserManagementForm(_userService, _currentUser, _config.WinCC.Station);
        form.ShowDialog();
    }

    /// <summary>
    /// Displays modern modal DevExpress Group Permissions &amp; Role Matrix management dialog.
    /// Exposes CRUD for permission levels (L1-L6), group purpose, and session inactivity timeout.
    /// </summary>
    public void ShowGroupManagementDialog()
    {
        if (_userService == null) InitializeServices();
        if (_userService == null) return;

        using var form = new DevExpressGroupPermissionsForm(_userService, _currentUser, _config.WinCC.Station);
        form.ShowDialog();
    }

    /// <summary>
    /// Alias for ShowGroupManagementDialog.
    /// </summary>
    public void ShowGroupPermissionsDialog() => ShowGroupManagementDialog();

    /// <summary>
    /// Displays modern modal DevExpress security policy configuration dialog.
    /// </summary>
    public void ShowSecuritySettingsDialog()
    {
        if (_settingsService == null) InitializeServices();
        if (_settingsService == null) return;

        using var form = new DevExpressSecuritySettingsForm(_settingsService, _currentUser, _config.WinCC.Station);
        if (form.ShowDialog() == DialogResult.OK && form.SavedSettings != null)
        {
            SyncWinCcSecurityTags(form.SavedSettings);
        }
    }

    /// <summary>
    /// Displays modern modal DevExpress 21 CFR Part 11 audit log trail dialog with Excel and PDF export.
    /// </summary>
    public void ShowAuditLogDialog()
    {
        if (_auditService == null) InitializeServices();
        if (_auditService == null) return;

        using var form = new DevExpressAuditLogForm(_auditService);
        form.ShowDialog();
    }

    /// <summary>
    /// Displays modern modal DevExpress active SCADA sessions dialog.
    /// </summary>
    public void ShowActiveSessionsDialog()
    {
        if (_repository == null) InitializeServices();
        if (_repository == null) return;

        using var form = new DevExpressActiveSessionsForm(_repository, _currentUser, _config.WinCC.Station);
        form.ShowDialog();
    }

    /// <summary>
    /// Logs out current user and resets WinCC tags.
    /// </summary>
    public void Logout()
    {
        StopSessionInactivityTimer();
        if (_isLoggedIn && _repository != null)
        {
            _ = _repository.LogAuditAsync(
                _currentUser,
                "Logout",
                $"Operator {_currentUser} logged out",
                null, null, "Session End", "SUCCESS", "WinCC SCADA", _config.WinCC.Station);
        }

        _currentUser = string.Empty;
        _currentDisplayName = string.Empty;
        _currentGroupId = 0;
        _isLoggedIn = false;

        SyncWinCcTagsOnLogout();
        ShowEmbeddedLogin();
    }

    /// <summary>
    /// Explicitly synchronizes security policy settings directly to WinCC internal tags.
    /// Can be called from WinCC VBScript (e.g. objAuth.SyncSecurityTags).
    /// </summary>
    public void SyncSecurityTags()
    {
        SyncWinCcSecurityTags();
    }

    // =========================================================================
    // Direct Stored Procedure Methods (WinCC VBScript & C-Script Full Parity)
    // =========================================================================

    [Category("WinCC Stored Procedures")]
    [Description("Calls dbo.LOGIN_CHECK directly for legacy WinCC VBScript compatibility.")]
    public int LOGIN_CHECK(string username, string password, string? ipAddress = null)
    {
        if (_repository == null) InitializeServices();
        if (_repository == null) return 4;
        try
        {
            var task = Task.Run(() => _repository.ExecuteLoginCheckSpAsync(username, password, ipAddress ?? _config.WinCC.Station));
            var res = task.GetAwaiter().GetResult();
            if (res.Status == 1)
            {
                _currentUser = username;
                _currentDisplayName = res.DisplayName ?? username;
                _currentGroupId = res.GroupId;
                _isLoggedIn = true;
                _lastActivity = DateTime.Now;
                SyncWinCcTagsOnLogin();
                StartSessionInactivityTimer();
            }
            return res.Status;
        }
        catch (Exception ex)
        {
            _lastErrorMessage = ex.Message;
            return 4;
        }
    }

    [Category("WinCC Stored Procedures")]
    [Description("Calls dbo.usp_LoginUser directly with output parameters for WinCC VBScript ADODB parity.")]
    public int usp_LoginUser(string username, string passwordHash, string? ipAddress, string updatedBy, out int groupId, out int daysToExpire, out bool showExpiryWarning)
    {
        groupId = 0;
        daysToExpire = 0;
        showExpiryWarning = false;

        if (_repository == null) InitializeServices();
        if (_repository == null) return 4;
        try
        {
            var task = Task.Run(() => _repository.ExecuteLoginUserSpAsync(username, passwordHash, ipAddress ?? _config.WinCC.Station, updatedBy));
            var res = task.GetAwaiter().GetResult();
            groupId = res.GroupId;
            daysToExpire = res.DaysToExpire;
            showExpiryWarning = res.ShowExpiryWarning;

            if (res.Status == 1)
            {
                _currentUser = username;
                _currentGroupId = res.GroupId;
                _isLoggedIn = true;
                _lastActivity = DateTime.Now;
                SyncWinCcTagsOnLogin();
                StartSessionInactivityTimer();
            }
            return res.Status;
        }
        catch (Exception ex)
        {
            _lastErrorMessage = ex.Message;
            return 4;
        }
    }

    [Category("WinCC Stored Procedures")]
    [Description("Calls dbo.usp_BlockUser to lock an account.")]
    public bool usp_BlockUser(int userId, string updatedBy)
    {
        if (_repository == null) InitializeServices();
        if (_repository == null) return false;
        try
        {
            Task.Run(() => _repository.BlockUserAsync(userId, updatedBy)).GetAwaiter().GetResult();
            return true;
        }
        catch (Exception ex)
        {
            _lastErrorMessage = ex.Message;
            return false;
        }
    }

    [Category("WinCC Stored Procedures")]
    [Description("Calls dbo.usp_UnblockUser to unlock an account.")]
    public bool usp_UnblockUser(int userId, string updatedBy)
    {
        if (_repository == null) InitializeServices();
        if (_repository == null) return false;
        try
        {
            Task.Run(() => _repository.UnblockUserAsync(userId, updatedBy)).GetAwaiter().GetResult();
            return true;
        }
        catch (Exception ex)
        {
            _lastErrorMessage = ex.Message;
            return false;
        }
    }

    [Category("WinCC Stored Procedures")]
    [Description("Calls dbo.usp_ReenableUser to restore an inactive/deleted/blocked account.")]
    public bool usp_ReenableUser(int userId, string updatedBy = "SYSTEM")
    {
        if (_repository == null) InitializeServices();
        if (_repository == null) return false;
        try
        {
            Task.Run(() => _repository.ReenableUserAsync(userId, updatedBy)).GetAwaiter().GetResult();
            return true;
        }
        catch (Exception ex)
        {
            _lastErrorMessage = ex.Message;
            return false;
        }
    }

    [Category("WinCC Stored Procedures")]
    [Description("Calls dbo.usp_ResetPasswordByAdmin to override password history and assign a temporary password.")]
    public bool usp_ResetPasswordByAdmin(string username, string tempPasswordHash, string updatedBy = "SYSTEM", string? reason = null)
    {
        if (_repository == null) InitializeServices();
        if (_repository == null) return false;
        try
        {
            Task.Run(() => _repository.ResetPasswordByAdminAsync(username, tempPasswordHash, updatedBy, reason)).GetAwaiter().GetResult();
            return true;
        }
        catch (Exception ex)
        {
            _lastErrorMessage = ex.Message;
            return false;
        }
    }

    [Category("WinCC Stored Procedures")]
    [Description("Calls dbo.usp_SetPasswordNewLogin to set permanent password upon first login.")]
    public bool usp_SetPasswordNewLogin(string username, string newPasswordHash, int passwordExpiryDays = 90, string updatedBy = "SYSTEM", string? reason = null)
    {
        if (_repository == null) InitializeServices();
        if (_repository == null) return false;
        try
        {
            Task.Run(() => _repository.SetPasswordNewLoginAsync(username, newPasswordHash, passwordExpiryDays, updatedBy, reason)).GetAwaiter().GetResult();
            return true;
        }
        catch (Exception ex)
        {
            _lastErrorMessage = ex.Message;
            return false;
        }
    }

    [Category("WinCC Stored Procedures")]
    [Description("Calls dbo.usp_EditGroup for direct WinCC group permission updates.")]
    public bool usp_EditGroup(int groupId, string groupName, string? groupDesc, int loginTimeout, int loginType, int l1, int l2, int l3, int l4, int l5, int l6, string updatedBy)
    {
        if (_repository == null) InitializeServices();
        if (_repository == null) return false;
        try
        {
            Task.Run(() => _repository.EditGroupAsync(groupId, groupName, groupDesc, loginTimeout, loginType, l1, l2, l3, l4, l5, l6, updatedBy)).GetAwaiter().GetResult();
            return true;
        }
        catch (Exception ex)
        {
            _lastErrorMessage = ex.Message;
            return false;
        }
    }

    [Category("WinCC Stored Procedures")]
    [Description("Calls dbo.usp_UpdateUserGroup to move a user to a different group.")]
    public bool usp_UpdateUserGroup(int userId, int groupId, string updatedBy)
    {
        if (_repository == null) InitializeServices();
        if (_repository == null) return false;
        try
        {
            Task.Run(() => _repository.UpdateUserGroupAsync(userId, groupId, updatedBy)).GetAwaiter().GetResult();
            return true;
        }
        catch (Exception ex)
        {
            _lastErrorMessage = ex.Message;
            return false;
        }
    }

    [Category("WinCC Stored Procedures")]
    [Description("Calls dbo.usp_GetUserPermissions and updates WinCC permission tags directly.")]
    public bool usp_GetUserPermissions(string username, string? updatedBy = null)
    {
        if (_repository == null) InitializeServices();
        if (_repository == null) return false;
        try
        {
            var task = Task.Run(() => _repository.GetUserPermissionsAsync(username, updatedBy));
            var grp = task.GetAwaiter().GetResult();
            if (grp != null)
            {
                SyncGroupPermissionTags(grp);
                return true;
            }
            return false;
        }
        catch (Exception ex)
        {
            _lastErrorMessage = ex.Message;
            return false;
        }
    }

    [Category("WinCC Stored Procedures")]
    [Description("Calls dbo.usp_GetActiveSessions and returns active session count.")]
    public int usp_GetActiveSessions()
    {
        if (_repository == null) InitializeServices();
        if (_repository == null) return 0;
        try
        {
            var task = Task.Run(() => _repository.GetActiveSessionsAsync());
            var list = task.GetAwaiter().GetResult();
            return list.Count;
        }
        catch (Exception ex)
        {
            _lastErrorMessage = ex.Message;
            return 0;
        }
    }

    [Category("WinCC Stored Procedures")]
    [Description("Calls dbo.usp_ForceLogoutUser to forcibly log out an operator session.")]
    public bool usp_ForceLogoutUser(string username, string updatedBy)
    {
        if (_repository == null) InitializeServices();
        if (_repository == null) return false;
        try
        {
            Task.Run(() => _repository.ForceLogoutUserAsync(username, updatedBy)).GetAwaiter().GetResult();
            if (string.Equals(_currentUser, username, StringComparison.OrdinalIgnoreCase))
            {
                Logout();
            }
            return true;
        }
        catch (Exception ex)
        {
            _lastErrorMessage = ex.Message;
            return false;
        }
    }

    [Category("WinCC Stored Procedures")]
    [Description("Calls dbo.usp_LogUnauthorizedAccess for 21 CFR Part 11 security violations.")]
    public void usp_LogUnauthorizedAccess(string username, string screen, string permission, string? station = null)
    {
        if (_repository == null) InitializeServices();
        if (_repository == null) return;
        try
        {
            _ = _repository.LogUnauthorizedAccessAsync(username, screen, permission, station ?? _config.WinCC.Station);
        }
        catch { }
    }

    [Category("WinCC Stored Procedures")]
    [Description("Calls dbo.usp_LogAudit for dual audit logging in AuditLog and CL_TRAILDATA.")]
    public void usp_LogAudit(string username, string action, string? details = null, string? oldValue = null, string? newValue = null, string? reason = null, string? result = null, string? screen = null, string? station = null)
    {
        if (_repository == null) InitializeServices();
        if (_repository == null) return;
        try
        {
            _ = _repository.LogAuditAsync(username, action, details, oldValue, newValue, reason, result, screen, station ?? _config.WinCC.Station);
        }
        catch { }
    }

    // ------------------------------------------------------------------------
    // WinCC Tag Synchronization Engine
    // ------------------------------------------------------------------------

    /// <summary>
    /// Writes all active security policy parameters directly to WinCC internal tags (Sec_* and LOGOUT_TIME).
    /// </summary>
    public void SyncWinCcSecurityTags(SecuritySettings? settings = null)
    {
        if (!_config.WinCC.SyncWinCcTags) return;

        try
        {
            if (settings == null && _settingsService != null)
            {
                var task = Task.Run(async () => await _settingsService.GetSettingsAsync());
                settings = task.GetAwaiter().GetResult();
            }

            if (settings == null) return;

            dynamic hmiRuntime = Activator.CreateInstance(Type.GetTypeFromProgID("CCHMIRuntime.HMIRuntime"));
            if (hmiRuntime != null)
            {
                hmiRuntime.Tags("Sec_MinPasswordLength").Write(settings.MinPasswordLength);
                hmiRuntime.Tags("Sec_MaxPasswordLength").Write(settings.MaxPasswordLength);
                hmiRuntime.Tags("Sec_MinSymbolChars").Write(settings.MinSymbolChars);
                hmiRuntime.Tags("Sec_MinNumericChars").Write(settings.MinNumericChars);
                hmiRuntime.Tags("Sec_MinAlphaChars").Write(settings.MinAlphaChars);
                hmiRuntime.Tags("Sec_PasswordExpiryDays").Write(settings.PasswordExpiryDays);
                hmiRuntime.Tags("Sec_ExpiryNotificationDays").Write(settings.ExpiryNotificationDays);
                hmiRuntime.Tags("Sec_FailedLoginAttempts").Write(settings.FailedLoginAttempts);
                hmiRuntime.Tags("Sec_AutoLogoutMinutes").Write(settings.AutoLogoutMinutes);
                hmiRuntime.Tags("Sec_PasswordHistoryCount").Write(settings.PasswordHistoryCount);
                hmiRuntime.Tags("Sec_RequireUppercase").Write(settings.RequireUppercase ? 1 : 0);
                hmiRuntime.Tags("Sec_RequireLowercase").Write(settings.RequireLowercase ? 1 : 0);
                hmiRuntime.Tags("Sec_MinUppercaseChars").Write(settings.MinUppercaseChars);
                hmiRuntime.Tags("Sec_MinLowercaseChars").Write(settings.MinLowercaseChars);
                hmiRuntime.Tags("Sec_LockoutDurationMinutes").Write(settings.LockoutDurationMinutes);

                // Update LOGOUT_TIME if no specific group timeout was set
                hmiRuntime.Tags("LOGOUT_TIME").Write(settings.AutoLogoutMinutes);
            }
        }
        catch
        {
            // Fallback when outside active WinCC RT environment
        }
    }

    /// <summary>
    /// Synchronizes group permission bits (LEVEL_1..LEVEL_6, Current_group, LOGOUT_TIME, LOGOUT_TYPE) to WinCC.
    /// </summary>
    public void SyncGroupPermissionTags(GroupPermission? group)
    {
        if (!_config.WinCC.SyncWinCcTags || group == null) return;

        try
        {
            dynamic hmiRuntime = Activator.CreateInstance(Type.GetTypeFromProgID("CCHMIRuntime.HMIRuntime"));
            if (hmiRuntime != null)
            {
                hmiRuntime.Tags("Current_group").Write(group.GroupName ?? string.Empty);
                hmiRuntime.Tags("LEVEL_1").Write(group.Permission1 ? 1 : 0);
                hmiRuntime.Tags("LEVEL_2").Write(group.Permission2 ? 1 : 0);
                hmiRuntime.Tags("LEVEL_3").Write(group.Permission3 ? 1 : 0);
                hmiRuntime.Tags("LEVEL_4").Write(group.Permission4 ? 1 : 0);
                hmiRuntime.Tags("LEVEL_5").Write(group.Permission5 ? 1 : 0);
                hmiRuntime.Tags("LEVEL_6").Write(group.Permission6 ? 1 : 0);
                if (group.LoginTimeout > 0)
                {
                    hmiRuntime.Tags("LOGOUT_TIME").Write(group.LoginTimeout);
                }
                hmiRuntime.Tags("LOGOUT_TYPE").Write(group.LoginType);
            }
        }
        catch
        {
            // Fallback when outside active WinCC RT environment
        }
    }

    private void SyncWinCcTagsOnLogin()
    {
        if (!_config.WinCC.SyncWinCcTags) return;

        int loginTimeout = 15;
        int loginType = 1;
        GroupPermission? grp = null;

        // Fetch user group permissions first to obtain loginTimeout, loginType, and permission levels
        if (_repository != null && _currentGroupId > 0)
        {
            try
            {
                var task = Task.Run(async () => await _repository.GetGroupPermissionsAsync());
                var groups = task.GetAwaiter().GetResult();
                grp = groups.FirstOrDefault(g => g.GroupId == _currentGroupId);
                if (grp != null)
                {
                    loginTimeout = grp.LoginTimeout > 0 ? grp.LoginTimeout : 15;
                    loginType = grp.LoginType;
                }
            }
            catch { }
        }

        try
        {
            dynamic hmiRuntime = Activator.CreateInstance(Type.GetTypeFromProgID("CCHMIRuntime.HMIRuntime"));
            if (hmiRuntime != null)
            {
                // Current user & operator identity
                hmiRuntime.Tags("@CurrentUser").Write(_currentUser);
                hmiRuntime.Tags("OPERATOR_NAME").Write(_currentUser);

                // Group ID & Group Name
                hmiRuntime.Tags("Group_Id").Write((int)_currentGroupId);
                if (grp != null)
                {
                    hmiRuntime.Tags("Current_group").Write(grp.GroupName ?? string.Empty);
                    hmiRuntime.Tags("LEVEL_1").Write(grp.Permission1 ? 1 : 0);
                    hmiRuntime.Tags("LEVEL_2").Write(grp.Permission2 ? 1 : 0);
                    hmiRuntime.Tags("LEVEL_3").Write(grp.Permission3 ? 1 : 0);
                    hmiRuntime.Tags("LEVEL_4").Write(grp.Permission4 ? 1 : 0);
                    hmiRuntime.Tags("LEVEL_5").Write(grp.Permission5 ? 1 : 0);
                    hmiRuntime.Tags("LEVEL_6").Write(grp.Permission6 ? 1 : 0);
                }

                // Set login status
                hmiRuntime.Tags("Is_Login").Write(1);

                // Initialize session timestamps (Now() in WinCC VBScript)
                hmiRuntime.Tags("LOGIN_TIME").Write(DateTime.Now);
                hmiRuntime.Tags("LAST_ACTIVITY_TIME").Write(DateTime.Now);

                // Initialize logout configuration
                hmiRuntime.Tags("LOGOUT_TIME").Write(loginTimeout);
                hmiRuntime.Tags("LOGOUT_TYPE").Write(loginType);

                // Reset activity flags and legacy counters
                hmiRuntime.Tags("MOUSE").Write(0);
                hmiRuntime.Tags("T200").Write(0);
                hmiRuntime.Tags("T201").Write(0);
            }
        }
        catch
        {
            // Fallback when running outside active WinCC RT environment
        }

        // Also synchronize all security settings tags (Sec_*) on login
        SyncWinCcSecurityTags();
    }

    private void SyncWinCcTagsOnLogout()
    {
        if (!_config.WinCC.SyncWinCcTags) return;

        try
        {
            dynamic hmiRuntime = Activator.CreateInstance(Type.GetTypeFromProgID("CCHMIRuntime.HMIRuntime"));
            if (hmiRuntime != null)
            {
                hmiRuntime.Tags("@CurrentUser").Write("");
                hmiRuntime.Tags("OPERATOR_NAME").Write("");
                hmiRuntime.Tags("Current_group").Write("");
                hmiRuntime.Tags("Is_Login").Write(0);
                hmiRuntime.Tags("Group_Id").Write(0);
                hmiRuntime.Tags("LEVEL_1").Write(0);
                hmiRuntime.Tags("LEVEL_2").Write(0);
                hmiRuntime.Tags("LEVEL_3").Write(0);
                hmiRuntime.Tags("LEVEL_4").Write(0);
                hmiRuntime.Tags("LEVEL_5").Write(0);
                hmiRuntime.Tags("LEVEL_6").Write(0);
                hmiRuntime.Tags("LOGOUT_TIME").Write(0);
                hmiRuntime.Tags("LOGOUT_TYPE").Write("USER");
                hmiRuntime.Tags("MOUSE").Write(0);
                hmiRuntime.Tags("T200").Write(0);
                hmiRuntime.Tags("T201").Write(0);
                hmiRuntime.Tags("LOGIN_TIME").Write("");
                hmiRuntime.Tags("LAST_ACTIVITY_TIME").Write("");
            }
        }
        catch
        {
            // Fallback when running outside active WinCC RT environment
        }
    }
}
