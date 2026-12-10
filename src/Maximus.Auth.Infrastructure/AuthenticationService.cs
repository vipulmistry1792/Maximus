using System;
using System.Threading;
using System.Threading.Tasks;
using Maximus.Auth.Core.Models;
using Maximus.Auth.Core.Services;

namespace Maximus.Auth.Infrastructure;

public interface IAuthenticationService
{
    Task<AuthenticationResult> AuthenticateAsync(string username, string password, string? station = null, CancellationToken ct = default);
    Task<PasswordValidationResult> ChangePasswordAsync(string username, string currentPassword, string newPassword, string confirmPassword, string? station = null, CancellationToken ct = default);
}

public sealed class AuthenticationService : IAuthenticationService
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (int Count, DateTimeOffset WindowStart)> _throttleWindow =
        new(StringComparer.OrdinalIgnoreCase);
    private const int ThrottleMaxFailuresPerMinute = 15;

    private readonly IAuthRepository _repository;
    private readonly IPasswordHasher _hasher;
    private readonly IPasswordPolicyValidator _policyValidator;
    private readonly IPasswordExpiryService _expiryService;
    private readonly IAccountLockoutService _lockoutService;

    public AuthenticationService(
        IAuthRepository repository,
        IPasswordHasher hasher,
        IPasswordPolicyValidator policyValidator,
        IPasswordExpiryService expiryService,
        IAccountLockoutService lockoutService)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));
        _policyValidator = policyValidator ?? throw new ArgumentNullException(nameof(policyValidator));
        _expiryService = expiryService ?? throw new ArgumentNullException(nameof(expiryService));
        _lockoutService = lockoutService ?? throw new ArgumentNullException(nameof(lockoutService));
    }

    public async Task<AuthenticationResult> AuthenticateAsync(string username, string password, string? station = null, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
        {
            return AuthenticationResult.InvalidCredentials("Username and password are required.");
        }

        var normalizedKey = username.Trim();
        var utcNow = DateTimeOffset.UtcNow;
        if (_throttleWindow.TryGetValue(normalizedKey, out var entry)
            && (utcNow - entry.WindowStart).TotalSeconds < 60
            && entry.Count >= ThrottleMaxFailuresPerMinute)
        {
            await _repository.LogAuditAsync(
                username: normalizedKey,
                action: "LoginThrottled",
                details: "Excessive authentication attempts within 60-second window.",
                result: "Blocked",
                screen: "Login",
                station: station,
                ct: ct).ConfigureAwait(false);
            return AuthenticationResult.AccountLocked("Too many authentication attempts. Please wait 60 seconds and try again.");
        }

        var now = DateTime.Now;
        var settings = await _repository.GetSecuritySettingsAsync(ct).ConfigureAwait(false);
        var user = await _repository.GetUserForAuthAsync(username, ct).ConfigureAwait(false);

        // Status 4: Unknown user
        if (user == null)
        {
            await _repository.RecordLoginFailureAsync(username, station, ct).ConfigureAwait(false);
            return AuthenticationResult.InvalidCredentials("Invalid username or password.");
        }

        // Status 4: Inactive or deleted user
        if (user.IsDeleted || user.Is_Active == 1)
        {
            await _repository.RecordLoginFailureAsync(username, station, ct).ConfigureAwait(false);
            return AuthenticationResult.InvalidCredentials("Invalid username or password.");
        }

        // Status 3: Account blocked or locked
        if (_lockoutService.IsLocked(user, now, out string lockoutReason))
        {
            await _repository.LogAuditAsync(
                username: username,
                action: "LoginRejectedLocked",
                details: "Login rejected because account is currently blocked/locked",
                result: "Blocked",
                screen: "Login",
                station: station,
                ct: ct).ConfigureAwait(false);

            return AuthenticationResult.AccountLocked(lockoutReason);
        }

        // Verify password
        bool passwordMatches = _hasher.VerifyPassword(password, user.PasswordHash, user.PasswordSalt);
        if (!passwordMatches)
        {
            _throttleWindow.AddOrUpdate(
                normalizedKey,
                _ => (1, utcNow),
                (_, prev) => (utcNow - prev.WindowStart).TotalSeconds >= 60 ? (1, utcNow) : (prev.Count + 1, prev.WindowStart));

            await _repository.RecordLoginFailureAsync(username, station, ct).ConfigureAwait(false);

            // Check if this failure caused lockout
            int newFailedCount = user.FailedLoginCount + 1;
            if (_lockoutService.ShouldTriggerLockout(newFailedCount, settings.FailedLoginAttempts))
            {
                return AuthenticationResult.AccountLocked(
                    $"Account locked due to {settings.FailedLoginAttempts} consecutive failed attempts. Try again in {settings.LockoutDurationMinutes} minutes.");
            }

            int attemptsLeft = Math.Max(0, settings.FailedLoginAttempts - newFailedCount);
            string warnMsg = attemptsLeft > 0
                ? $"Invalid username or password. {attemptsLeft} attempt{(attemptsLeft == 1 ? "" : "s")} remaining before lockout."
                : "Invalid username or password.";

            return AuthenticationResult.InvalidCredentials(warnMsg);
        }

        // Password valid! Check for transparent hash upgrade from legacy SHA-1
        if (_hasher.IsLegacyHash(user.PasswordHash, user.PasswordSalt))
        {
            try
            {
                string upgradedHash = _hasher.HashPassword(password, out string newSalt);
                await _repository.UpgradePasswordHashAsync(user.UserId, upgradedHash, newSalt, ct).ConfigureAwait(false);
                user.PasswordHash = upgradedHash;
                user.PasswordSalt = newSalt;
            }
            catch
            {
                // Non-critical: continue authentication even if migration write fails
            }
        }

        // Check password expiry status
        var expiryStatus = _expiryService.EvaluateExpiry(user.PasswordExpiryDate, settings.ExpiryNotificationDays, now);

        // Status 2: First-time login change required
        if (user.IsNew == 1 || user.IsNew == 3)
        {
            return AuthenticationResult.PasswordChangeRequired(user, "First login detected. You must change your password to continue.");
        }

        // Status 2: Expired password
        if (expiryStatus.IsExpired)
        {
            return AuthenticationResult.PasswordChangeRequired(user, expiryStatus.NotificationMessage);
        }

        // Record successful login
        await _repository.RecordLoginSuccessAsync(user.UserId, station, user.Username, ct).ConfigureAwait(false);

        // Status 1: Successful login
        return AuthenticationResult.Success(user, expiryStatus);
    }

    public async Task<PasswordValidationResult> ChangePasswordAsync(
        string username,
        string currentPassword,
        string newPassword,
        string confirmPassword,
        string? station = null,
        CancellationToken ct = default)
    {
        var settings = await _repository.GetSecuritySettingsAsync(ct).ConfigureAwait(false);
        var user = await _repository.GetUserForAuthAsync(username, ct).ConfigureAwait(false);

        if (user == null || user.IsDeleted || user.Is_Active == 1)
        {
            var res = new PasswordValidationResult();
            res.Errors.Add("User account not found or inactive.");
            return res;
        }

        // Verify current password
        if (!_hasher.VerifyPassword(currentPassword, user.PasswordHash, user.PasswordSalt))
        {
            var res = new PasswordValidationResult();
            res.Errors.Add("Current password entered is incorrect.");
            return res;
        }

        // Load password history for reuse check
        var history = await _repository.GetPasswordHistoryAsync(user.UserId, settings.PasswordHistoryCount, ct).ConfigureAwait(false);

        // Validate policy
        var validation = _policyValidator.Validate(newPassword, confirmPassword, currentPassword, settings, history, _hasher);
        if (!validation.IsValid)
        {
            return validation;
        }

        // Hash new password using modern PBKDF2
        string newHash = _hasher.HashPassword(newPassword, out string newSalt);

        // Update database
        await _repository.ChangePasswordAsync(username, newHash, newSalt, username, station, ct).ConfigureAwait(false);

        return validation;
    }
}

