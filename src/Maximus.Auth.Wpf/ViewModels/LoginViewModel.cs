using System;
using System.Threading.Tasks;
using System.Windows.Input;
using Maximus.Auth.Core.Models;
using Maximus.Auth.Infrastructure;
using Maximus.Auth.Wpf.Common;

namespace Maximus.Auth.Wpf.ViewModels;

public sealed class LoginViewModel : ViewModelBase
{
    private readonly IAuthenticationService _authService;
    private string _username = string.Empty;
    private string _password = string.Empty;
    private bool _isPasswordVisible;
    private bool _isLoading;
    private string _errorMessage = string.Empty;
    private string _warningMessage = string.Empty;
    private bool _hasError;
    private bool _hasWarning;
    private System.Windows.Threading.DispatcherTimer? _autoCloseTimer;
    private int _remainingSeconds;
    private int _autoCloseSeconds;

    public LoginViewModel(IAuthenticationService authService)
    {
        _authService = authService ?? throw new ArgumentNullException(nameof(authService));
        LoginCommand = new AsyncRelayCommand(ExecuteLoginAsync, () => !IsLoading && !string.IsNullOrWhiteSpace(Username));
        ClearCommand = new RelayCommand(ExecuteClear, () => !IsLoading);
        TogglePasswordVisibilityCommand = new RelayCommand(() => IsPasswordVisible = !IsPasswordVisible);
        CloseCommand = new RelayCommand(ExecuteClose);
    }

    public string Username
    {
        get => _username;
        set
        {
            if (SetProperty(ref _username, value))
            {
                ClearMessages();
                ResetAutoCloseTimer();
                ((AsyncRelayCommand)LoginCommand).RaiseCanExecuteChanged();
            }
        }
    }

    public string Password
    {
        get => _password;
        set
        {
            if (SetProperty(ref _password, value))
            {
                ClearMessages();
                ResetAutoCloseTimer();
                ((AsyncRelayCommand)LoginCommand).RaiseCanExecuteChanged();
            }
        }
    }

    public bool IsPasswordVisible
    {
        get => _isPasswordVisible;
        set => SetProperty(ref _isPasswordVisible, value);
    }

    public bool IsLoading
    {
        get => _isLoading;
        set
        {
            if (SetProperty(ref _isLoading, value))
            {
                ((AsyncRelayCommand)LoginCommand).RaiseCanExecuteChanged();
                ((RelayCommand)ClearCommand).RaiseCanExecuteChanged();
            }
        }
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            SetProperty(ref _errorMessage, value);
            HasError = !string.IsNullOrEmpty(value);
        }
    }

    public bool HasError
    {
        get => _hasError;
        private set => SetProperty(ref _hasError, value);
    }

    public string WarningMessage
    {
        get => _warningMessage;
        private set
        {
            SetProperty(ref _warningMessage, value);
            HasWarning = !string.IsNullOrEmpty(value);
        }
    }

    public bool HasWarning
    {
        get => _hasWarning;
        private set => SetProperty(ref _hasWarning, value);
    }

    public ICommand LoginCommand { get; }
    public ICommand ClearCommand { get; }
    public ICommand TogglePasswordVisibilityCommand { get; }
    public ICommand CloseCommand { get; }

    public event Action<AuthenticationResult>? LoginSuccess;
    public event Action<UserAccount, string>? PasswordChangeRequired;
    public event Action? RequestClose;

    public int AutoCloseSeconds
    {
        get => _autoCloseSeconds;
        set
        {
            if (SetProperty(ref _autoCloseSeconds, value))
            {
                if (value > 0)
                    StartAutoCloseTimer(value);
                else
                    StopAutoCloseTimer();
            }
        }
    }

    public int RemainingSeconds
    {
        get => _remainingSeconds;
        private set => SetProperty(ref _remainingSeconds, value);
    }

    public void ResetAutoCloseTimer()
    {
        if (_autoCloseSeconds > 0)
        {
            RemainingSeconds = _autoCloseSeconds;
        }
    }

    public void StopAutoCloseTimer()
    {
        if (_autoCloseTimer != null)
        {
            _autoCloseTimer.Stop();
            _autoCloseTimer.Tick -= AutoCloseTimer_Tick;
            _autoCloseTimer = null;
        }
    }

    private void StartAutoCloseTimer(int seconds)
    {
        StopAutoCloseTimer();
        RemainingSeconds = seconds;
        _autoCloseTimer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _autoCloseTimer.Tick += AutoCloseTimer_Tick;
        _autoCloseTimer.Start();
    }

    private void AutoCloseTimer_Tick(object? sender, EventArgs e)
    {
        if (RemainingSeconds > 1)
        {
            RemainingSeconds--;
        }
        else
        {
            StopAutoCloseTimer();
            RequestClose?.Invoke();
        }
    }

    private void ExecuteClose()
    {
        StopAutoCloseTimer();
        RequestClose?.Invoke();
    }

    private async Task ExecuteLoginAsync()
    {
        ClearMessages();
        IsLoading = true;
        try
        {
            var station = Environment.MachineName;
            var result = await _authService.AuthenticateAsync(Username, Password, station).ConfigureAwait(true);

            switch (result.StatusCode)
            {
                case 1: // Success
                    StopAutoCloseTimer();
                    Password = string.Empty;
                    if (result.ExpiryStatus?.ShouldWarn == true)
                    {
                        WarningMessage = !string.IsNullOrEmpty(result.ExpiryStatus.NotificationMessage)
                            ? result.ExpiryStatus.NotificationMessage
                            : $"Password expires in {result.ExpiryStatus.RemainingDays} day(s).";
                    }
                    LoginSuccess?.Invoke(result);
                    break;

                case 2: // Password change required
                    StopAutoCloseTimer();
                    Password = string.Empty;
                    PasswordChangeRequired?.Invoke(result.User!, result.Message);
                    break;

                case 3: // Blocked or locked
                    ErrorMessage = result.Message;
                    break;

                case 4: // Invalid credentials
                default:
                    ErrorMessage = string.IsNullOrEmpty(result.Message)
                        ? "Invalid username or password."
                        : result.Message;
                    break;
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Authentication error: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void ExecuteClear()
    {
        Username = string.Empty;
        Password = string.Empty;
        ClearMessages();
    }

    private void ClearMessages()
    {
        ErrorMessage = string.Empty;
        WarningMessage = string.Empty;
    }
}
