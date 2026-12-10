using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Input;
using Maximus.Auth.Core.Models;
using Maximus.Auth.Core.Services;
using Maximus.Auth.Infrastructure;
using Maximus.Auth.Wpf.Common;

namespace Maximus.Auth.Wpf.ViewModels;

public sealed class ChangePasswordViewModel : ViewModelBase
{
    private readonly IAuthenticationService _authService;
    private readonly IAuthRepository _repository;
    private readonly IPasswordPolicyValidator _policyValidator;
    private readonly IPasswordHasher _hasher;

    private string _username = string.Empty;
    private string _currentPassword = string.Empty;
    private string _newPassword = string.Empty;
    private string _confirmPassword = string.Empty;
    private bool _requireCurrentPassword = true;
    private string _title = "CHANGE PASSWORD";
    private string _instruction = "Please choose a strong password adhering to security policy.";
    private string _errorMessage = string.Empty;
    private string _successMessage = string.Empty;
    private bool _hasError;
    private bool _hasSuccess;
    private bool _isLoading;

    private int _strengthScore;
    private string _strengthLabel = "None";
    private string _strengthColor = "#64748B";

    private SecuritySettings? _settings;
    private IReadOnlyList<PasswordHistoryRecord>? _history;

    // Policy checklist indicators
    private bool _ruleLengthValid;
    private bool _ruleUppercaseValid;
    private bool _ruleLowercaseValid;
    private bool _ruleNumericValid;
    private bool _ruleSymbolValid;
    private bool _ruleMatchValid;
    private bool _ruleDifferenceValid;

    public ChangePasswordViewModel(
        IAuthenticationService authService,
        IAuthRepository repository,
        IPasswordPolicyValidator policyValidator,
        IPasswordHasher hasher)
    {
        _authService = authService ?? throw new ArgumentNullException(nameof(authService));
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _policyValidator = policyValidator ?? throw new ArgumentNullException(nameof(policyValidator));
        _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));

        SaveCommand = new AsyncRelayCommand(ExecuteSaveAsync, CanExecuteSave);
        CancelCommand = new RelayCommand(() => RequestClose?.Invoke(false));
    }

    public async Task InitializeAsync(string username, bool requireCurrentPassword = true, string? customTitle = null, string? customInstruction = null)
    {
        Username = username;
        RequireCurrentPassword = requireCurrentPassword;
        if (!string.IsNullOrEmpty(customTitle)) Title = customTitle;
        if (!string.IsNullOrEmpty(customInstruction)) Instruction = customInstruction;

        _settings = await _repository.GetSecuritySettingsAsync().ConfigureAwait(true);
        var user = await _repository.GetUserForAuthAsync(username).ConfigureAwait(true);
        if (user != null && _settings.PasswordHistoryCount > 0)
        {
            _history = await _repository.GetPasswordHistoryAsync(user.UserId, _settings.PasswordHistoryCount).ConfigureAwait(true);
        }
        EvaluateRules();
    }

    public string Username
    {
        get => _username;
        set => SetProperty(ref _username, value);
    }

    public string CurrentPassword
    {
        get => _currentPassword;
        set
        {
            if (SetProperty(ref _currentPassword, value))
            {
                EvaluateRules();
            }
        }
    }

    public string NewPassword
    {
        get => _newPassword;
        set
        {
            if (SetProperty(ref _newPassword, value))
            {
                EvaluateRules();
            }
        }
    }

    public string ConfirmPassword
    {
        get => _confirmPassword;
        set
        {
            if (SetProperty(ref _confirmPassword, value))
            {
                EvaluateRules();
            }
        }
    }

    public bool RequireCurrentPassword
    {
        get => _requireCurrentPassword;
        set => SetProperty(ref _requireCurrentPassword, value);
    }

    public string Title
    {
        get => _title;
        set => SetProperty(ref _title, value);
    }

    public string Instruction
    {
        get => _instruction;
        set => SetProperty(ref _instruction, value);
    }

    public bool IsLoading
    {
        get => _isLoading;
        set
        {
            if (SetProperty(ref _isLoading, value))
            {
                ((AsyncRelayCommand)SaveCommand).RaiseCanExecuteChanged();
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

    public int StrengthScore
    {
        get => _strengthScore;
        private set => SetProperty(ref _strengthScore, value);
    }

    public string StrengthLabel
    {
        get => _strengthLabel;
        private set => SetProperty(ref _strengthLabel, value);
    }

    public string StrengthColor
    {
        get => _strengthColor;
        private set => SetProperty(ref _strengthColor, value);
    }

    // Rules
    public bool RuleLengthValid
    {
        get => _ruleLengthValid;
        private set => SetProperty(ref _ruleLengthValid, value);
    }

    public bool RuleUppercaseValid
    {
        get => _ruleUppercaseValid;
        private set => SetProperty(ref _ruleUppercaseValid, value);
    }

    public bool RuleLowercaseValid
    {
        get => _ruleLowercaseValid;
        private set => SetProperty(ref _ruleLowercaseValid, value);
    }

    public bool RuleNumericValid
    {
        get => _ruleNumericValid;
        private set => SetProperty(ref _ruleNumericValid, value);
    }

    public bool RuleSymbolValid
    {
        get => _ruleSymbolValid;
        private set => SetProperty(ref _ruleSymbolValid, value);
    }

    public bool RuleMatchValid
    {
        get => _ruleMatchValid;
        private set => SetProperty(ref _ruleMatchValid, value);
    }

    public bool RuleDifferenceValid
    {
        get => _ruleDifferenceValid;
        private set => SetProperty(ref _ruleDifferenceValid, value);
    }

    public ICommand SaveCommand { get; }
    public ICommand CancelCommand { get; }

    public event Action<bool>? RequestClose;
    public event Action? PasswordChangedSuccessfully;

    private void EvaluateRules()
    {
        ErrorMessage = string.Empty;
        var pwd = NewPassword ?? string.Empty;
        var s = _settings ?? SecuritySettings.Default();

        RuleLengthValid = pwd.Length >= s.MinPasswordLength && (s.MaxPasswordLength <= 0 || pwd.Length <= s.MaxPasswordLength);
        int minUpper = s.MinUppercaseChars > 0 ? s.MinUppercaseChars : (s.RequireUppercase ? 1 : 0);
        RuleUppercaseValid = minUpper <= 0 || pwd.Count(char.IsUpper) >= minUpper;
        int minLower = s.MinLowercaseChars > 0 ? s.MinLowercaseChars : (s.RequireLowercase ? 1 : 0);
        RuleLowercaseValid = minLower <= 0 || pwd.Count(char.IsLower) >= minLower;
        RuleNumericValid = s.MinNumericChars <= 0 || pwd.Count(char.IsDigit) >= s.MinNumericChars;
        RuleSymbolValid = s.MinSymbolChars <= 0 || pwd.Count(c => !char.IsLetterOrDigit(c)) >= s.MinSymbolChars;
        RuleMatchValid = !string.IsNullOrEmpty(pwd) && pwd == ConfirmPassword;
        RuleDifferenceValid = string.IsNullOrEmpty(CurrentPassword) || pwd != CurrentPassword;

        StrengthScore = _policyValidator.CalculateStrengthScore(pwd, out var label);
        StrengthLabel = label;
        StrengthColor = StrengthScore switch
        {
            >= 80 => "#10B981", // Green
            >= 50 => "#3B82F6", // Blue
            >= 30 => "#F59E0B", // Amber
            _ => "#EF4444"      // Red
        };

        ((AsyncRelayCommand)SaveCommand).RaiseCanExecuteChanged();
    }

    private bool CanExecuteSave()
    {
        if (IsLoading) return false;
        if (RequireCurrentPassword && string.IsNullOrEmpty(CurrentPassword)) return false;
        if (string.IsNullOrEmpty(NewPassword) || string.IsNullOrEmpty(ConfirmPassword)) return false;
        return RuleLengthValid && RuleUppercaseValid && RuleLowercaseValid &&
               RuleNumericValid && RuleSymbolValid && RuleMatchValid && RuleDifferenceValid;
    }

    private async Task ExecuteSaveAsync()
    {
        ErrorMessage = string.Empty;
        SuccessMessage = string.Empty;
        IsLoading = true;
        try
        {
            var station = Environment.MachineName;
            var result = await _authService.ChangePasswordAsync(
                Username,
                CurrentPassword,
                NewPassword,
                ConfirmPassword,
                station).ConfigureAwait(true);

            if (!result.IsValid)
            {
                ErrorMessage = string.Join(Environment.NewLine, result.Errors);
                return;
            }

            SuccessMessage = "Password changed successfully!";
            PasswordChangedSuccessfully?.Invoke();
            await Task.Delay(1000).ConfigureAwait(true);
            RequestClose?.Invoke(true);
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Error updating password: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }
}

