using System;
using System.Threading.Tasks;
using System.Windows.Input;
using Maximus.Auth.Core.Models;
using Maximus.Auth.Infrastructure;
using Maximus.Auth.Wpf.Common;

namespace Maximus.Auth.Wpf.ViewModels;

public sealed class SecuritySettingsViewModel : ViewModelBase
{
    private readonly ISecuritySettingsService _settingsService;
    private readonly string _currentOperator;

    private int _minPasswordLength = 8;
    private int _maxPasswordLength = 32;
    private bool _requireUppercase = true;
    private bool _requireLowercase = true;
    private int _minUppercaseChars = 1;
    private int _minLowercaseChars = 1;
    private int _minNumericChars = 1;
    private int _minSymbolChars = 1;
    private int _passwordExpiryDays = 90;
    private int _expiryNotificationDays = 10;
    private int _failedLoginAttempts = 3;
    private int _lockoutDurationMinutes = 15;
    private int _passwordHistoryCount = 5;
    private int _autoLogoutMinutes = 15;

    private bool _isLoading;
    private string _errorMessage = string.Empty;
    private string _successMessage = string.Empty;
    private bool _hasError;
    private bool _hasSuccess;

    public SecuritySettingsViewModel(ISecuritySettingsService settingsService, string currentOperator)
    {
        _settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));
        _currentOperator = string.IsNullOrWhiteSpace(currentOperator) ? Environment.UserName : currentOperator;

        SaveCommand = new AsyncRelayCommand(ExecuteSaveAsync, () => !IsLoading);
        ResetToDefaultsCommand = new RelayCommand(ExecuteResetToDefaults, () => !IsLoading);
        ReloadCommand = new AsyncRelayCommand(LoadSettingsAsync, () => !IsLoading);
    }

    public int MinPasswordLength
    {
        get => _minPasswordLength;
        set => SetProperty(ref _minPasswordLength, value);
    }

    public int MaxPasswordLength
    {
        get => _maxPasswordLength;
        set => SetProperty(ref _maxPasswordLength, value);
    }

    public bool RequireUppercase
    {
        get => _requireUppercase;
        set
        {
            if (SetProperty(ref _requireUppercase, value))
            {
                if (value && _minUppercaseChars <= 0)
                {
                    MinUppercaseChars = 1;
                }
                else if (!value && _minUppercaseChars > 0)
                {
                    MinUppercaseChars = 0;
                }
            }
        }
    }

    public bool RequireLowercase
    {
        get => _requireLowercase;
        set
        {
            if (SetProperty(ref _requireLowercase, value))
            {
                if (value && _minLowercaseChars <= 0)
                {
                    MinLowercaseChars = 1;
                }
                else if (!value && _minLowercaseChars > 0)
                {
                    MinLowercaseChars = 0;
                }
            }
        }
    }

    public int MinUppercaseChars
    {
        get => _minUppercaseChars;
        set
        {
            if (SetProperty(ref _minUppercaseChars, value))
            {
                _requireUppercase = value > 0;
                OnPropertyChanged(nameof(RequireUppercase));
            }
        }
    }

    public int MinLowercaseChars
    {
        get => _minLowercaseChars;
        set
        {
            if (SetProperty(ref _minLowercaseChars, value))
            {
                _requireLowercase = value > 0;
                OnPropertyChanged(nameof(RequireLowercase));
            }
        }
    }

    public bool RequireNumeric
    {
        get => _minNumericChars > 0;
        set
        {
            if (value && _minNumericChars <= 0) MinNumericChars = 1;
            else if (!value && _minNumericChars > 0) MinNumericChars = 0;
            OnPropertyChanged();
        }
    }

    public bool RequireSymbols
    {
        get => _minSymbolChars > 0;
        set
        {
            if (value && _minSymbolChars <= 0) MinSymbolChars = 1;
            else if (!value && _minSymbolChars > 0) MinSymbolChars = 0;
            OnPropertyChanged();
        }
    }

    public int MinNumericChars
    {
        get => _minNumericChars;
        set
        {
            if (SetProperty(ref _minNumericChars, value))
            {
                OnPropertyChanged(nameof(RequireNumeric));
            }
        }
    }

    public int MinSymbolChars
    {
        get => _minSymbolChars;
        set
        {
            if (SetProperty(ref _minSymbolChars, value))
            {
                OnPropertyChanged(nameof(RequireSymbols));
            }
        }
    }

    public int PasswordExpiryDays
    {
        get => _passwordExpiryDays;
        set => SetProperty(ref _passwordExpiryDays, value);
    }

    public int ExpiryNotificationDays
    {
        get => _expiryNotificationDays;
        set => SetProperty(ref _expiryNotificationDays, value);
    }

    public int FailedLoginAttempts
    {
        get => _failedLoginAttempts;
        set => SetProperty(ref _failedLoginAttempts, value);
    }

    public int LockoutDurationMinutes
    {
        get => _lockoutDurationMinutes;
        set => SetProperty(ref _lockoutDurationMinutes, value);
    }

    public int PasswordHistoryCount
    {
        get => _passwordHistoryCount;
        set => SetProperty(ref _passwordHistoryCount, value);
    }

    public int AutoLogoutMinutes
    {
        get => _autoLogoutMinutes;
        set => SetProperty(ref _autoLogoutMinutes, value);
    }

    public bool IsLoading
    {
        get => _isLoading;
        private set
        {
            if (SetProperty(ref _isLoading, value))
            {
                ((AsyncRelayCommand)SaveCommand).RaiseCanExecuteChanged();
                ((AsyncRelayCommand)ReloadCommand).RaiseCanExecuteChanged();
                ((RelayCommand)ResetToDefaultsCommand).RaiseCanExecuteChanged();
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

    public string SuccessMessage
    {
        get => _successMessage;
        private set
        {
            SetProperty(ref _successMessage, value);
            HasSuccess = !string.IsNullOrEmpty(value);
        }
    }

    public bool HasSuccess
    {
        get => _hasSuccess;
        private set => SetProperty(ref _hasSuccess, value);
    }

    /// <summary>
    /// Event raised when security policy settings are saved to database and need write-back to WinCC tags.
    /// </summary>
    public event Action<SecuritySettings>? SecuritySettingsChanged;

    public ICommand SaveCommand { get; }
    public ICommand ResetToDefaultsCommand { get; }
    public ICommand ReloadCommand { get; }

    public async Task LoadSettingsAsync()
    {
        ClearAlerts();
        IsLoading = true;
        try
        {
            var s = await _settingsService.GetSettingsAsync().ConfigureAwait(false);
            MinPasswordLength = s.MinPasswordLength;
            MaxPasswordLength = s.MaxPasswordLength;
            _minUppercaseChars = s.MinUppercaseChars > 0 ? s.MinUppercaseChars : (s.RequireUppercase ? 1 : 0);
            _requireUppercase = s.RequireUppercase || _minUppercaseChars > 0;
            OnPropertyChanged(nameof(MinUppercaseChars));
            OnPropertyChanged(nameof(RequireUppercase));

            _minLowercaseChars = s.MinLowercaseChars > 0 ? s.MinLowercaseChars : (s.RequireLowercase ? 1 : 0);
            _requireLowercase = s.RequireLowercase || _minLowercaseChars > 0;
            OnPropertyChanged(nameof(MinLowercaseChars));
            OnPropertyChanged(nameof(RequireLowercase));

            MinNumericChars = s.MinNumericChars;
            MinSymbolChars = s.MinSymbolChars;
            OnPropertyChanged(nameof(RequireNumeric));
            OnPropertyChanged(nameof(RequireSymbols));
            PasswordExpiryDays = s.PasswordExpiryDays;
            ExpiryNotificationDays = s.ExpiryNotificationDays;
            FailedLoginAttempts = s.FailedLoginAttempts;
            LockoutDurationMinutes = s.LockoutDurationMinutes;
            PasswordHistoryCount = s.PasswordHistoryCount;
            AutoLogoutMinutes = s.AutoLogoutMinutes;
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Failed to load security settings: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void ExecuteResetToDefaults()
    {
        var d = SecuritySettings.Default();
        MinPasswordLength = d.MinPasswordLength;
        MaxPasswordLength = d.MaxPasswordLength;
        _minUppercaseChars = d.MinUppercaseChars > 0 ? d.MinUppercaseChars : (d.RequireUppercase ? 1 : 0);
        _requireUppercase = d.RequireUppercase || _minUppercaseChars > 0;
        OnPropertyChanged(nameof(MinUppercaseChars));
        OnPropertyChanged(nameof(RequireUppercase));

        _minLowercaseChars = d.MinLowercaseChars > 0 ? d.MinLowercaseChars : (d.RequireLowercase ? 1 : 0);
        _requireLowercase = d.RequireLowercase || _minLowercaseChars > 0;
        OnPropertyChanged(nameof(MinLowercaseChars));
        OnPropertyChanged(nameof(RequireLowercase));

        MinNumericChars = d.MinNumericChars;
        MinSymbolChars = d.MinSymbolChars;
        OnPropertyChanged(nameof(RequireNumeric));
        OnPropertyChanged(nameof(RequireSymbols));

        PasswordExpiryDays = d.PasswordExpiryDays;
        ExpiryNotificationDays = d.ExpiryNotificationDays;
        FailedLoginAttempts = d.FailedLoginAttempts;
        LockoutDurationMinutes = d.LockoutDurationMinutes;
        PasswordHistoryCount = d.PasswordHistoryCount;
        AutoLogoutMinutes = d.AutoLogoutMinutes;
        SuccessMessage = "Reset to standard industrial default settings (not saved yet).";
    }

    private async Task ExecuteSaveAsync()
    {
        ClearAlerts();
        IsLoading = true;
        try
        {
            int upperCount = RequireUppercase ? Math.Max(1, MinUppercaseChars) : 0;
            int lowerCount = RequireLowercase ? Math.Max(1, MinLowercaseChars) : 0;
            int numCount = RequireNumeric ? Math.Max(1, MinNumericChars) : 0;
            int symCount = RequireSymbols ? Math.Max(1, MinSymbolChars) : 0;

            var s = new SecuritySettings
            {
                MinPasswordLength = MinPasswordLength,
                MaxPasswordLength = MaxPasswordLength,
                RequireUppercase = RequireUppercase,
                RequireLowercase = RequireLowercase,
                MinUppercaseChars = upperCount,
                MinLowercaseChars = lowerCount,
                MinNumericChars = numCount,
                MinSymbolChars = symCount,
                PasswordExpiryDays = PasswordExpiryDays,
                ExpiryNotificationDays = ExpiryNotificationDays,
                FailedLoginAttempts = FailedLoginAttempts,
                LockoutDurationMinutes = LockoutDurationMinutes,
                PasswordHistoryCount = PasswordHistoryCount,
                AutoLogoutMinutes = AutoLogoutMinutes,
                LastUpdated = DateTime.Now
            };

            var station = Environment.MachineName;
            var result = await _settingsService.SaveSettingsAsync(s, _currentOperator, station).ConfigureAwait(false);

            if (!result.Success)
            {
                ErrorMessage = result.Message;
                System.Windows.MessageBox.Show(result.Message, "Error Saving Settings", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
                return;
            }

            SecuritySettingsChanged?.Invoke(s);
            SuccessMessage = "Security settings updated and saved successfully.";
            System.Windows.MessageBox.Show("Security policy settings have been updated and saved successfully.", "Security Policy Configuration", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Failed to save security settings: {ex.Message}";
            System.Windows.MessageBox.Show(ErrorMessage, "Error Saving Settings", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void ClearAlerts()
    {
        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;
    }
}

